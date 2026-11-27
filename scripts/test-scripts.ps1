<#
.SYNOPSIS
  Runs the Pester 5 tests for the project's PowerShell scripts (tests\scripts\).

.DESCRIPTION
  Needs Pester 5.x (scripts\init.ps1 installs it). The Pester 3.4 that ships with
  Windows is not enough: its syntax differs. Exit code 0 when every test passes,
  otherwise the number of failed tests; 2 when Pester 5 is missing.
  Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1 -Path tests\scripts\check-repo.Tests.ps1
#>
[CmdletBinding()]
param(
    # Test file or folder. Defaults to tests\scripts in this repository.
    [string]$Path
)

$ErrorActionPreference = 'Stop'
if (-not $Path) { $Path = Join-Path (Split-Path -Parent $PSScriptRoot) 'tests\scripts' }

try {
    Import-Module Pester -MinimumVersion 5.0 -MaximumVersion 5.99.99
} catch {
    Write-Output 'test-scripts: ERROR  Pester 5.x not found; run scripts\init.ps1'
    exit 2
}

$config = New-PesterConfiguration
$config.Run.Path = $Path
$config.Run.Exit = $true
$config.Output.Verbosity = 'Detailed'
Invoke-Pester -Configuration $config
