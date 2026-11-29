<#
.SYNOPSIS
  Undoes scripts\start.ps1: stops the server and removes the firewall rules. Safe to
  run at any time, also after a crash.

.DESCRIPTION
  1. Stops the server (scripts\stop-server.ps1) and switches the emulator's network off if
     a networked run left it on.
  2. If anything is applied: refuses to remove the block while the game is still
     running; otherwise removes the project's firewall rules (Windows asks for
     administrator permission for this step alone), checks they are gone and deletes
     <Root>\state\applied.json. Rules with the project's names are removed even when
     the record is missing or unreadable.
  With -KeepFirewall only step 1 is done: the rules stay, for the desktop launcher
  (scripts\play.ps1, ADR-0004).

  Exit codes: 0 nothing is left running or applied, 1 something is (it says what).
  Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\stop.ps1
#>
[CmdletBinding()]
param(
    # Local data folder. Defaults to .local in the repository.
    [string]$Root,
    # Stop the server only and leave the firewall rules in place.
    [switch]$KeepFirewall,
    # For tests: a stand-in for lib\Firewall.ps1.
    [string]$FirewallScript
)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Join-Path (Split-Path -Parent $PSScriptRoot) '.local' }
$Root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root)
if (-not $FirewallScript) { $FirewallScript = Join-Path $PSScriptRoot 'lib\Firewall.ps1' }
. (Join-Path $PSScriptRoot 'lib\FirewallSpec.ps1')
. (Join-Path $PSScriptRoot 'lib\Applied.ps1')
. (Join-Path $PSScriptRoot 'lib\EmulatorConfig.ps1')
. $FirewallScript

& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'stop-server.ps1') -Root $Root
$serverStopped = $LASTEXITCODE -eq 0

# Also with -KeepFirewall: a networked run that was cut short leaves the network on.
try {
    Disable-HutLeftoverNetwork (Join-Path $Root 'emu\user\config.json') | ForEach-Object { Write-Output "stop: $_" }
} catch {
    Write-Output "stop: FAILED  the emulator settings could not be changed ($($_.Exception.Message))"
    exit 1
}

if ($KeepFirewall) {
    if (-not $serverStopped) {
        Write-Output 'stop: FAILED  the server is still running'
        exit 1
    }
    Write-Output 'stop: OK. The firewall rules stay; scripts\stop.ps1 removes them.'
    exit 0
}

try {
    try {
        $changes = @(Read-Applied $Root)
    } catch {
        Write-Output "stop: the record of changes is unreadable ($($_.Exception.Message))"
        $changes = @()
    }
    $unknown = @($changes | Where-Object { $_.type -ne 'firewall-rule' -or $HutRuleNames -notcontains $_.name })
    if ($unknown) { throw "$(Get-AppliedPath $Root) lists a change this script cannot undo" }

    if (@(Get-HutFirewallRules)) {
        # Removing the block under a running game would let it reach the network.
        $programs = @($changes | ForEach-Object { $_.program }) + (Join-Path $Root 'emu\nhl24.exe')
        $game = @(Get-Process -Name 'nhl24' -ErrorAction SilentlyContinue |
            Where-Object { -not $_.Path -or $programs -contains $_.Path })
        if ($game) { throw "close the game first (process $($game[0].Id)); the firewall rules stay until then" }

        Write-Output 'stop: Windows will ask for permission to remove the firewall rules; choose Yes'
        New-Item -ItemType Directory -Force (Join-Path $Root 'state') | Out-Null
        Set-HutFirewall -Action Remove -Log (Join-Path $Root 'state\firewall-error.txt')
        $left = @(Get-HutFirewallRules)
        if ($left) { throw "still present: $(($left | ForEach-Object { $_.Name }) -join ', ')" }
        Write-Output 'stop: firewall rules removed'
    } else {
        Write-Output 'stop: no firewall rules to remove'
    }
    Remove-Item -LiteralPath (Get-AppliedPath $Root) -ErrorAction SilentlyContinue
} catch {
    Write-Output "stop: FAILED  $($_.Exception.Message)"
    exit 1
}

if (-not $serverStopped) {
    Write-Output 'stop: FAILED  the server is still running'
    exit 1
}
Write-Output 'stop: OK'
exit 0
