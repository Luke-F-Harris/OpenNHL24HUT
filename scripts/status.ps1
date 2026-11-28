<#
.SYNOPSIS
  Reports whether the server is running and on which ports. Changes nothing.

.DESCRIPTION
  Exit code 0 whether running or stopped; read the "server:" line. (Applied system
  settings are added here by T-024.) Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\status.ps1
#>
[CmdletBinding()]
param(
    # Local data folder. Defaults to .local in the repository.
    [string]$Root
)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Join-Path (Split-Path -Parent $PSScriptRoot) '.local' }
. (Join-Path $PSScriptRoot 'lib\Server.ps1')

$running = Get-RunningServer $Root
if (-not $running) {
    Write-Output 'server: stopped'
    exit 0
}

Write-Output "server: running (process $($running.State.pid), log $($running.State.log))"
foreach ($listener in $running.State.listeners) {
    Write-Output "  $($listener.name)  $($listener.address):$($listener.port)"
}
exit 0
