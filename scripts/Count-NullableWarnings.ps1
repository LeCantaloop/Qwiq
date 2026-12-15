#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Counts CS8xxx nullable reference type warnings across all source projects.

.DESCRIPTION
    Restore the solution first. This script rebuilds each source project
    and groups CS8xxx warnings by diagnostic code.

.PARAMETER ReportPath
    Optional path to save the report. Defaults to artifacts/CS8xxx-baseline.md

.EXAMPLE
    ./scripts/Count-NullableWarnings.ps1
    Outputs warning counts to console and saves to artifacts/CS8xxx-baseline.md

.EXAMPLE
    ./scripts/Count-NullableWarnings.ps1 -ReportPath ./warnings-report.md
    Saves report to custom location
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$ReportPath = "artifacts/CS8xxx-baseline.md"
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot

Write-Host "================================================" -ForegroundColor Cyan
Write-Host "CS8xxx Nullable Warning Counter" -ForegroundColor Cyan
Write-Host "================================================" -ForegroundColor Cyan
Write-Host ""

# Find all source projects
$projects = Get-ChildItem -Path "$repoRoot/src" -Filter "*.csproj" -File -Recurse | Sort-Object FullName
if (-not $projects) {
    throw "No source projects found under $repoRoot/src."
}

$totalWarnings = 0
$results = @()

foreach ($project in $projects) {
    $projectName = $project.BaseName
    Write-Host "Analyzing $projectName..." -ForegroundColor Yellow
    
    # Build project with warnings enabled but not as errors
    # Recompile even on repeat runs. Omit the duplicate warning summary.
    Push-Location $repoRoot
    try {
        $buildOutput = dotnet msbuild $project.FullName `
            /t:Rebuild `
            /p:Configuration=Debug `
            /p:GeneratePackageOnBuild=false `
            /clp:NoSummary `
            /p:TreatWarningsAsErrors=false `
            /p:EnforceCodeStyleInBuild=false `
            /nologo `
            /v:quiet `
            2>&1 | Out-String
    } finally {
        Pop-Location
    }
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed for $projectName. No report written.`n$buildOutput"
    }

    # A rebuild can also emit warnings from referenced projects.
    $projectFile = [regex]::Escape($project.FullName)
    $cs8Warnings = [regex]::Matches($buildOutput, "(?i)\bCS8\d{3}(?=:.*?\[$projectFile(?:\]|::))")
    $warningCount = $cs8Warnings.Count
    
    # Group warnings by code
    $warningsByCode = $cs8Warnings | ForEach-Object { 
        if ($_ -match "CS8(\d{3})") {
            "CS8$($matches[1])"
        }
    } | Group-Object | Sort-Object Name
    
    $results += [PSCustomObject]@{
        Project = $projectName
        TotalWarnings = $warningCount
        WarningsByCode = $warningsByCode
        BuildOutput = $buildOutput
    }
    
    $totalWarnings += $warningCount
    
    if ($warningCount -eq 0) {
        Write-Host "  ✅ 0 warnings" -ForegroundColor Green
    } else {
        Write-Host "  ⚠️  $warningCount warnings" -ForegroundColor Red
        foreach ($group in $warningsByCode) {
            Write-Host "    - $($group.Name): $($group.Count)" -ForegroundColor Gray
        }
    }
    Write-Host ""
}

Write-Host "================================================" -ForegroundColor Cyan
Write-Host "Summary: $totalWarnings total CS8xxx warnings" -ForegroundColor Cyan
Write-Host "================================================" -ForegroundColor Cyan
Write-Host ""

# Generate markdown report
$report = @"
# CS8xxx Nullable Reference Type Warning Baseline

**Generated**: $(Get-Date -Format "yyyy-MM-dd HH:mm:ss")  
**Repository**: Qwiq  
**Branch**: $(git -C $repoRoot branch --show-current)<br>
**Commit**: $(git -C $repoRoot rev-parse --short HEAD)

---

## Executive Summary

Total CS8xxx warnings across all source projects: **$totalWarnings**

## Warning Breakdown by Project

| Project | Total Warnings | Status |
|---------|----------------|--------|
"@

foreach ($result in $results) {
    $status = if ($result.TotalWarnings -eq 0) { "✅ Clean" } else { "⚠️ Needs attention" }
    $report += "`n| $($result.Project) | $($result.TotalWarnings) | $status |"
}

$report += @"

---

## Detailed Warnings by Project

"@

foreach ($result in $results) {
    $report += @"

### $($result.Project)

**Total Warnings**: $($result.TotalWarnings)

"@
    
    if ($result.TotalWarnings -eq 0) {
        $report += "✅ No CS8xxx warnings detected.`n"
    } else {
        $report += "**Warnings by Code**:`n`n"
        $report += "| Code | Count | Description |`n"
        $report += "|------|-------|-------------|`n"
        
        foreach ($group in $result.WarningsByCode) {
            $description = switch ($group.Name) {
                "CS8600" { "Converting null literal or possible null value to non-nullable type" }
                "CS8601" { "Possible null reference assignment" }
                "CS8602" { "Dereference of a possibly null reference" }
                "CS8603" { "Possible null reference return" }
                "CS8604" { "Possible null argument for parameter" }
                "CS8605" { "Unboxing a possibly null value" }
                "CS8618" { "Non-nullable property must contain a non-null value when exiting constructor" }
                "CS8619" { "Nullability of reference types in value doesn't match target type" }
                "CS8620" { "Argument cannot be used for parameter due to nullability differences" }
                "CS8625" { "Cannot convert null literal to non-nullable reference type" }
                "CS8629" { "Nullable value type may be null" }
                "CS8764" { "Nullability of return type doesn't match overridden member" }
                "CS8765" { "Nullability of type of parameter doesn't match overridden member" }
                "CS8766" { "Nullability of reference types in return type doesn't match implicitly implemented member" }
                "CS8767" { "Nullability of reference types in type of parameter doesn't match implicitly implemented member" }
                "CS8769" { "Nullability of reference types in type of parameter doesn't match implemented member" }
                default { "Unknown warning" }
            }
            $report += "| $($group.Name) | $($group.Count) | $description |`n"
        }
    }
}

$report += @"

---

## Next Steps

Review each diagnostic in the build output. Correct the code or its nullability
annotations, then rerun this report to check the warning counts.

---

**End of Report**
"@

# Save report
$normalizedPath = $ReportPath.Replace('\', [System.IO.Path]::DirectorySeparatorChar)
$reportFullPath = [System.IO.Path]::GetFullPath($normalizedPath, $repoRoot)
$reportDir = [System.IO.Path]::GetDirectoryName($reportFullPath)
if (-not (Test-Path $reportDir)) {
    New-Item -Path $reportDir -ItemType Directory -Force | Out-Null
}

$report | Out-File -FilePath $reportFullPath -Encoding UTF8
Write-Host "Report saved to: $ReportPath" -ForegroundColor Green

# Return results object for scripting
return $results
