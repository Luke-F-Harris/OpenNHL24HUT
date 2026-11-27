<#
.SYNOPSIS
  One command to check tools, install what is missing, and run every automated check
  from a clean checkout. Needs no game files, no emulator and no admin rights.

.DESCRIPTION
  Steps, stopping at the first failure:
    1. Tools: git, the .NET 10 SDK (installed with winget if missing) and Pester 5.x
       (installed for the current user from the PowerShell Gallery if missing);
       -NoInstall turns the installs into failures.
    2. Harness files: AGENTS.md, progress.md, feature_list.json exist; the feature list parses.
    3. Checks: scripts\ci.ps1 if it exists (after T-003); otherwise the script tests
       (scripts\test-scripts.ps1), then restore, build and test Hut.sln if it exists
       (after T-002).

  Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\init.ps1
#>
[CmdletBinding()]
param(
    [switch]$NoInstall
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
Set-Location $repo

function Write-Step([string]$name, [string]$result, [string]$detail = '') {
    $line = '{0,-5} {1}' -f $result, $name
    if ($detail) { $line += "  ($detail)" }
    Write-Host $line
}

function Stop-Init([string]$name, [string]$detail) {
    Write-Step $name 'FAIL' $detail
    exit 1
}

function Invoke-Checked([string]$name, [scriptblock]$command) {
    & $command
    if ($LASTEXITCODE -ne 0) { Stop-Init $name "exit code $LASTEXITCODE" }
    Write-Step $name 'PASS'
}

# 1. Tools
if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    Stop-Init 'git' 'not found; install Git for Windows'
}
Write-Step 'git' 'PASS' ((git --version) -replace 'git version ', '')

function Test-DotNet10 {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { return $false }
    return [bool](dotnet --list-sdks | Where-Object { $_ -match '^10\.' })
}

if (-not (Test-DotNet10)) {
    if ($NoInstall) { Stop-Init '.NET 10 SDK' 'not found and -NoInstall given' }
    if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
        Stop-Init '.NET 10 SDK' 'not found and winget is unavailable; install the .NET 10 SDK by hand'
    }
    Write-Host 'Installing the .NET 10 SDK with winget...'
    winget install --id Microsoft.DotNet.SDK.10 --exact --accept-source-agreements --accept-package-agreements
    if (-not (Test-DotNet10)) {
        Stop-Init '.NET 10 SDK' 'installed, but not visible in this shell; open a new shell and run init.ps1 again'
    }
}
Write-Step '.NET 10 SDK' 'PASS' ((dotnet --list-sdks | Where-Object { $_ -match '^10\.' } | Select-Object -Last 1) -replace ' \[.*$', '')

# Pester 5.x for the script tests. Windows ships 3.4, whose syntax differs; GitHub's
# runners have 5.x. Version 6 is excluded until the tests are moved to it on purpose.
function Get-Pester5 {
    Get-Module -ListAvailable Pester |
        Where-Object { $_.Version.Major -eq 5 } |
        Sort-Object Version | Select-Object -Last 1
}

if (-not (Get-Pester5)) {
    if ($NoInstall) { Stop-Init 'Pester 5' 'not found and -NoInstall given' }
    Write-Host 'Installing Pester 5 for the current user...'
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    if (-not (Get-PackageProvider -ListAvailable -Name NuGet -ErrorAction SilentlyContinue)) {
        Install-PackageProvider -Name NuGet -MinimumVersion 2.8.5.201 -Scope CurrentUser -Force | Out-Null
    }
    Install-Module Pester -MinimumVersion 5.0 -MaximumVersion 5.99.99 -Scope CurrentUser -Force -SkipPublisherCheck
    if (-not (Get-Pester5)) { Stop-Init 'Pester 5' 'install did not make it available' }
}
Write-Step 'Pester 5' 'PASS' (Get-Pester5).Version.ToString()

# 2. Harness files
foreach ($file in 'AGENTS.md', 'progress.md', 'feature_list.json') {
    if (-not (Test-Path (Join-Path $repo $file))) { Stop-Init $file 'missing' }
}
try {
    $features = Get-Content -Raw (Join-Path $repo 'feature_list.json') | ConvertFrom-Json
} catch {
    Stop-Init 'feature_list.json' "does not parse: $($_.Exception.Message)"
}
$ids = @($features | ForEach-Object { $_.id })
if ($ids.Count -ne @($ids | Select-Object -Unique).Count) {
    Stop-Init 'feature_list.json' 'duplicate ids'
}
$passed = @($features | Where-Object { $_.passes -eq $true }).Count
Write-Step 'harness files' 'PASS' "$passed of $($ids.Count) tasks pass"

# 3. Checks
$ci = Join-Path $repo 'scripts\ci.ps1'
$sln = Join-Path $repo 'Hut.sln'
if (Test-Path $ci) {
    Invoke-Checked 'ci.ps1' { & powershell -NoProfile -ExecutionPolicy Bypass -File $ci }
} else {
    Invoke-Checked 'script tests' { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repo 'scripts\test-scripts.ps1') }
    if (Test-Path $sln) {
        Invoke-Checked 'dotnet restore' { dotnet restore $sln --nologo }
        Invoke-Checked 'dotnet build' { dotnet build $sln --no-restore --nologo -warnaserror }
        Invoke-Checked 'dotnet test' { dotnet test $sln --no-build --nologo }
    } else {
        Write-Step 'code checks' 'SKIP' 'no Hut.sln yet; T-002 creates it'
    }
}

Write-Host ''
Write-Host 'init: OK'
exit 0
