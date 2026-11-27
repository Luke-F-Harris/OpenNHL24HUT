<#
.SYNOPSIS
  Installs the project's git hooks: copies scripts\hooks\pre-push to .git\hooks so
  that every "git push" first runs scripts\ci.ps1.

.DESCRIPTION
  Safe to repeat: the installed copy is replaced each time. Changes nothing outside
  the repository's .git\hooks folder. Exit codes: 0 installed, 2 could not run.
  Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install-hooks.ps1
#>
[CmdletBinding()]
param(
    # Repository to install into. Defaults to the repository this script lives in.
    [string]$Root
)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }

$gitDir = Join-Path $Root '.git'
if (-not (Test-Path $gitDir -PathType Container)) {
    Write-Output "install-hooks: ERROR  $Root is not a git repository"
    exit 2
}

$hooks = Join-Path $gitDir 'hooks'
New-Item -ItemType Directory -Force $hooks | Out-Null
$target = Join-Path $hooks 'pre-push'
Copy-Item -Force (Join-Path $PSScriptRoot 'hooks\pre-push') $target
Write-Output "install-hooks: OK  ($target)"
exit 0
