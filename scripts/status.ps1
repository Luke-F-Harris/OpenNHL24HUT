<#
.SYNOPSIS
  Reports whether the server is running and which system settings are applied.
  Changes nothing.

.DESCRIPTION
  Exit code 0 whether running or stopped; read the "server:" and "firewall:" lines.
  Exit code 1 if the firewall could not be read. Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\status.ps1
#>
[CmdletBinding()]
param(
    # Local data folder. Defaults to .local in the repository.
    [string]$Root,
    # For tests: a stand-in for lib\Firewall.ps1.
    [string]$FirewallScript
)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Join-Path (Split-Path -Parent $PSScriptRoot) '.local' }
if (-not $FirewallScript) { $FirewallScript = Join-Path $PSScriptRoot 'lib\Firewall.ps1' }
. (Join-Path $PSScriptRoot 'lib\Server.ps1')
. (Join-Path $PSScriptRoot 'lib\FirewallSpec.ps1')
. (Join-Path $PSScriptRoot 'lib\Applied.ps1')
. $FirewallScript

$running = Get-RunningServer $Root
if (-not $running) {
    Write-Output 'server: stopped'
} else {
    Write-Output "server: running (process $($running.State.pid), log $($running.State.log))"
    foreach ($listener in $running.State.listeners) {
        Write-Output "  $($listener.name)  $($listener.address):$($listener.port)"
    }
}

try {
    try {
        $changes = @(Read-Applied $Root)
    } catch {
        Write-Output "firewall: the record of changes is unreadable; scripts\stop.ps1 clears it"
        $changes = @()
    }
    $rules = @(Get-HutFirewallRules)
    $default = Join-Path $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root) 'emu\nhl24.exe'
    $program = @($changes | ForEach-Object { $_.program }) + $default | Select-Object -First 1
    foreach ($wanted in Get-HutRuleSpecs $program) {
        if (Test-HutRule $rules $wanted) {
            Write-Output "firewall: $($wanted.Name) applied ($($wanted.Direction.ToLower())) for $program"
        } elseif (@($rules | Where-Object { $_.Name -eq $wanted.Name })) {
            Write-Output "firewall: $($wanted.Name) present but WRONG; scripts\start.ps1 replaces it"
        } elseif (@($changes | Where-Object { $_.name -eq $wanted.Name })) {
            Write-Output "firewall: $($wanted.Name) recorded but not present"
        }
    }
    if (-not $rules -and -not $changes) { Write-Output 'firewall: nothing applied' }
} catch {
    Write-Output "firewall: could not be read ($($_.Exception.Message))"
    exit 1
}
exit 0
