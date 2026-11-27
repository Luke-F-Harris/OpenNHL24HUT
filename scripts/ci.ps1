<#
.SYNOPSIS
  The full set of automated checks. The same script runs locally, in the git pre-push
  hook and (after T-004) on GitHub Actions.

.DESCRIPTION
  Steps, in order, stopping at the first failure:
    1. restore       download the NuGet packages the solution needs
    2. format check  dotnet format --verify-no-changes (code style, .editorconfig)
    3. build         warnings are errors
    4. tests         the xUnit tests
    5. script tests  the Pester 5 tests for the PowerShell scripts (owner-approved
                     addition to the plan's step list, 2026-11-27)
    6. check-repo    no game files, oversized files or private keys in the repository
  Prints one PASS line per step. Exit code 0 when all pass, 1 otherwise.

  Needs git, the .NET 10 SDK and Pester 5.x (scripts\init.ps1 checks and installs
  them). Needs no game files, no emulator and no admin rights.
  Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\ci.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$scripts = $PSScriptRoot
$repo = Split-Path -Parent $scripts
$sln = Join-Path $repo 'Hut.sln'
Set-Location $repo
. (Join-Path $scripts 'lib\Steps.ps1')

function Invoke-Script([string]$name) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $scripts $name)
}

$steps = @(
    @{ Name = 'restore'; Command = { dotnet restore $sln --nologo } },
    @{ Name = 'format check'; Command = { dotnet format $sln --verify-no-changes --no-restore } },
    @{ Name = 'build'; Command = { dotnet build $sln --no-restore --nologo -warnaserror } },
    @{ Name = 'tests'; Command = { dotnet test $sln --no-build --nologo } },
    @{ Name = 'script tests'; Command = { Invoke-Script 'test-scripts.ps1' } },
    @{ Name = 'check-repo'; Command = { Invoke-Script 'check-repo.ps1' } }
)

$code = Invoke-Steps -Steps $steps
Write-Host ''
if ($code -eq 0) { Write-Host 'ci: OK' } else { Write-Host 'ci: FAILED' }
exit $code
