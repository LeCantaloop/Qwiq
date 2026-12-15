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
    ./build/scripts/Count-NullableWarnings.ps1
    Outputs warning counts to console and saves to artifacts/CS8xxx-baseline.md

.EXAMPLE
    ./build/scripts/Count-NullableWarnings.ps1 -ReportPath ./warnings-report.md
    Saves report to custom location
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$ReportPath = "artifacts/CS8xxx-baseline.md"
)

# Keep both entry points on the same report implementation.
& "$PSScriptRoot/../../scripts/Count-NullableWarnings.ps1" @PSBoundParameters
