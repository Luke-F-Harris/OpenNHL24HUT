<#
.SYNOPSIS
  Stops the server started by scripts\start-server.ps1. Safe to run at any time.

.DESCRIPTION
  Ends the process recorded in <Root>\state\server.json, only if both its number and
  start time match the record, then removes the record and the server's stored TLS key.
  The process is ended outright;
  the logs are written to disk as they happen, but connections open at that moment get
  no "connection closed" line.

  Exit codes: 0 the server is not running (stopped now or already), 1 it would not stop.
  Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\stop-server.ps1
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
if ($running) {
    $process = $running.Process
    try { $process.Kill() } catch { if (-not $process.HasExited) { Write-Output "stop-server: $($_.Exception.Message)" } }
    if (-not $process.WaitForExit(10000)) {
        Write-Output "stop-server: FAILED  process $($process.Id) did not stop"
        exit 1
    }
    Write-Output "stop-server: stopped (process $($process.Id))"
} else {
    Write-Output 'stop-server: the server was not running'
}

$statePath = Get-ServerStatePath $Root
if (Test-Path -LiteralPath $statePath) {
    # Also when the server had already ended: its key may still be there.
    try { Remove-ServerTlsKey (Get-Content -Raw -LiteralPath $statePath | ConvertFrom-Json).tlsKey } catch {
        Write-Output "stop-server: the TLS key could not be removed ($($_.Exception.Message))"
    }
    Remove-Item -LiteralPath $statePath
}
exit 0
