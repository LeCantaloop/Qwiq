#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Runs a station of the Qwiq software factory.
.DESCRIPTION
    Check   Validates the checked-in plugin settings and the target framework policy. Needs no agent CLI.
    Assess  Runs the GitHub Copilot modernization agent in assessment-only mode. Uses Copilot credits.
    Gate    Runs Check, builds the solution, and runs the net10.0 unit tests.
    See docs/factory.md for the full flow.
.PARAMETER Stage
    Station to run. Defaults to Check.
.PARAMETER Configuration
    Build configuration for Gate. Defaults to Release.
.EXAMPLE
    ./scripts/Invoke-Factory.ps1 -Stage Gate
#>
[CmdletBinding()]
param(
    [ValidateSet("Check", "Assess", "Gate")]
    [string]$Stage = "Check",

    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

$toolkit = "project-toolkit@ai-agents"
$modernization = "github-copilot-modernization@github-copilot-modernization"

$marketplaceRepos = @{
    "ai-agents"                    = "rjmurillo/ai-agents"
    "github-copilot-modernization" = "microsoft/github-copilot-modernization"
}

# Claude Code cannot load the modernization marketplace, so only Copilot declares it.
$requiredPlugins = [ordered]@{
    ".claude/settings.json"         = @($toolkit)
    ".github/copilot/settings.json" = @($toolkit, $modernization)
}

$shippedFrameworks = @("net472", "net48", "net481", "net10.0")

# The net472 build of these projects uses the TFS SOAP client, which has no modern .NET build. The net10.0 build uses REST.
$soapProjects = @("Qwiq.Client.Soap", "Qwiq.Identity.Soap")
$soapFrameworks = @("net472", "net10.0")

function Get-TargetFramework([string]$ProjectPath) {
    $xml = [xml](Get-Content -Raw -LiteralPath $ProjectPath)
    $nodes = $xml.SelectNodes("//*[local-name()='TargetFramework' or local-name()='TargetFrameworks']")
    return @($nodes | ForEach-Object { $_.InnerText -split ";" } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
}

function Invoke-Native([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command $($Arguments[0]) failed with exit code $LASTEXITCODE" }
}

function Get-GitState {
    $head = & git -C $root rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw "git rev-parse failed with exit code $LASTEXITCODE" }
    $changes = @(& git -C $root status --porcelain --untracked-files=all)
    if ($LASTEXITCODE -ne 0) { throw "git status failed with exit code $LASTEXITCODE" }
    return [pscustomobject]@{ Head = $head; Changes = $changes }
}

function Invoke-Check {
    $problems = @()

    foreach ($file in $requiredPlugins.Keys) {
        $path = Join-Path $root $file
        if (-not (Test-Path -LiteralPath $path)) { $problems += "${file}: file is missing"; continue }

        $settings = Get-Content -Raw -LiteralPath $path | ConvertFrom-Json -AsHashtable
        foreach ($plugin in $requiredPlugins[$file]) {
            $marketplace = ($plugin -split "@")[1]
            if (-not ($settings["enabledPlugins"] -and $settings["enabledPlugins"][$plugin] -eq $true)) {
                $problems += "${file}: $plugin is not enabled"
            }
            $source = $settings.extraKnownMarketplaces.$marketplace.source
            if ($source.source -cne "github" -or $source.repo -cne $marketplaceRepos[$marketplace]) {
                $problems += "${file}: marketplace $marketplace must use GitHub repository $($marketplaceRepos[$marketplace])"
            }
        }
    }

    # Qwiq.Mocks ships as a package but lives under test.
    $projects = @(Get-ChildItem -Path (Join-Path $root "src") -Filter "*.csproj" -Recurse) +
        @(Get-Item -LiteralPath (Join-Path $root "test/Qwiq.Mocks/Qwiq.Mocks.csproj"))
    foreach ($project in $projects) {
        $expected = if ($project.BaseName -in $soapProjects) { $soapFrameworks } else { $shippedFrameworks }
        $actual = Get-TargetFramework $project.FullName
        if (Compare-Object $expected $actual) {
            $problems += "$($project.Name): must target $($expected -join ';') (found: $($actual -join ';'))"
        }
    }

    if ($problems.Count -gt 0) {
        $problems | ForEach-Object { Write-Output "FAIL: $_" }
        throw "Factory check failed with $($problems.Count) problem(s)"
    }
    Write-Output "Factory check passed: plugin settings and $($projects.Count) shipped projects"
}

function Invoke-Assess {
    if (-not (Get-Command copilot -ErrorAction SilentlyContinue)) { throw "GitHub Copilot CLI is not on PATH" }

    $installed = (& copilot plugin list 2>&1) -join "`n"
    if ($installed -notmatch [regex]::Escape($modernization)) {
        throw "$modernization is not installed. Run 'copilot' in the repository root, trust the folder, wait for the install, then retry."
    }

    # The modernize agent's hooks read this variable. The plugin's VS Code extension sets it, but Copilot CLI does not,
    # and the guard hook then blocks the assessment.
    $copilotHome = if ($env:COPILOT_HOME) { $env:COPILOT_HOME } else { Join-Path $HOME ".copilot" }
    $pluginName, $marketplace = $modernization -split "@"
    $hookScripts = Join-Path $copilotHome "installed-plugins/$marketplace/$pluginName/com.github.copilot/hooks/scripts"
    if (-not (Test-Path -LiteralPath $hookScripts)) { throw "Plugin hook scripts not found: $hookScripts" }

    $prompt = @"
Assess this .NET repository for modernization. Stop after the assessment: do not plan, do not execute, do not commit.
Write output only under .github/modernize. Do not edit any other file.
When you call run-appcat, pass --run-dir as a path relative to the repository root, and run it from that root.
On Linux, .NET AppCAT writes an absolute report path under the current directory, and the report is then not found.
Pass the same report to verify-artifacts with --appcat-report.
Constraints for every recommendation:
- Keep every shipped target framework ($($shippedFrameworks -join ', ')) and the public API.
- $($soapProjects -join ' and ') target $($soapFrameworks -join ' and '). Only net472 can use the TFS SOAP client, so net10.0 uses REST.
"@
    # The agent runs tools without prompts. Start from a clean tree so that every change it makes is visible.
    $before = Get-GitState
    if ($before.Changes.Count -gt 0) { throw "Commit or set aside your changes before the assessment:`n$($before.Changes -join "`n")" }

    $started = Get-Date
    $previousHookScripts = $env:APPMOD_HOOK_SCRIPTS_DIR
    $env:APPMOD_HOOK_SCRIPTS_DIR = $hookScripts
    Push-Location $root
    try {
        Invoke-Native "copilot" @(
            "--agent=github-copilot-modernization:modernize", "--allow-all-tools", "--no-ask-user",
            "--deny-tool=shell(git push)", "--deny-tool=shell(git commit)", "-p", $prompt)
    }
    finally {
        Pop-Location
        $env:APPMOD_HOOK_SCRIPTS_DIR = $previousHookScripts
    }

    $after = Get-GitState
    if ($after.Head -ne $before.Head) { throw "The assessment moved HEAD from $($before.Head) to $($after.Head)" }
    if ($after.Changes.Count -gt 0) { throw "The assessment changed files outside .github/modernize:`n$($after.Changes -join "`n")" }

    # Copilot exits 0 even when the agent stops early. The plugin writes verification.json only after it checks the report.
    $reports = Join-Path $root ".github/modernize/assessment/reports"
    $verification = Get-ChildItem -Path $reports -Filter "verification.json" -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -ge $started } | Sort-Object LastWriteTime | Select-Object -Last 1
    if (-not $verification) { throw "The assessment produced no verified report. Read the Copilot output above." }

    $status = (Get-Content -Raw -LiteralPath $verification.FullName | ConvertFrom-Json).status
    if ($status -ne "success") { throw "The assessment verification status is '$status': $($verification.FullName)" }
    Write-Output "Factory assessment passed: $($verification.DirectoryName)"
}

function Invoke-Gate([string]$BuildConfiguration) {
    Invoke-Check
    Push-Location $root
    try {
        Invoke-Native "dotnet" @("build", "Qwiq.sln", "-c", $BuildConfiguration)

        # Package.Tests needs the .nupkg files that only the Windows build creates.
        $tests = @(Get-ChildItem -Path "test" -Filter "*Tests.csproj" -Recurse | Where-Object {
                $_.BaseName -notmatch "Benchmark|Package\.Tests" -and "net10.0" -in (Get-TargetFramework $_.FullName)
            })
        if ($tests.Count -eq 0) { throw "No net10.0 test projects found" }

        # Same filter as TEST_FILTER in .github/workflows/main.yml.
        $filter = "TestCategory!=localOnly&TestCategory!=Benchmark&TestCategory!=SOAP&TestCategory!=REST&TestCategory!=IntegrationTests"
        foreach ($test in $tests) {
            Invoke-Native "dotnet" @(
                "test", $test.FullName, "-c", $BuildConfiguration, "--no-build", "--framework", "net10.0", "--filter", $filter)
        }
    }
    finally { Pop-Location }
    Write-Output "Factory gate passed: build and $($tests.Count) net10.0 test projects"
}

switch ($Stage) {
    "Check" { Invoke-Check }
    "Assess" { Invoke-Assess }
    "Gate" { Invoke-Gate $Configuration }
}
