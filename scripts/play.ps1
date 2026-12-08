<#
.SYNOPSIS
  One step to play: gets the PC ready, runs the game and cleans up after it closes. The
  desktop shortcut runs this (scripts\create-shortcut.ps1).

.DESCRIPTION
  1. Refuses to run beside a game that is already running.
  2. scripts\start.ps1: backs up the saves, adds the firewall rules if they are missing
     (Windows asks for permission only then) and starts the server.
  3. scripts\run-game.ps1 -Network -Identity: the game, signed in and talking to the
     server on this PC only, until it is closed. Afterwards it switches the network off
     again and checks the network use and the game folder.
  4. scripts\stop.ps1 -KeepFirewall: stops the server, also when a step failed. The
     firewall rules stay; scripts\stop.ps1 without the switch removes them.
  After a failure the window stays open until Enter is pressed.

  Exit codes: 0 all went well, 1 something failed. Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\play.ps1
#>
[CmdletBinding()]
param(
    # Configuration file. Defaults to config\hut.jsonc.
    [string]$Config,
    # Local data folder. Defaults to .local in the repository.
    [string]$Root,
    # The installed game. Defaults to run-game.ps1's.
    [string]$GameRoot,
    # Do not wait for Enter after a failure.
    [switch]$NoPause,
    # For tests: a stand-in for lib\Firewall.ps1.
    [string]$FirewallScript
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not $Root) { $Root = Join-Path $repo '.local' }
$Root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root)
$emulator = Join-Path $Root 'emu'

# Each step runs in its own PowerShell, so its exit ends only that step. Its output goes
# to the window; the result is the exit code.
function Invoke-Step([string]$Name, [string[]]$Arguments) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $Name) @Arguments | Out-Host
    return $LASTEXITCODE
}

$failed = $false
try {
    $program = Join-Path $emulator 'nhl24.exe'
    $running = @(Get-Process -Name 'nhl24' -ErrorAction SilentlyContinue |
        Where-Object { -not $_.Path -or $_.Path -eq $program })
    if ($running) { throw "the game is already running (process $($running[0].Id))" }

    $common = @('-Root', $Root)
    if ($FirewallScript) { $common += '-FirewallScript', $FirewallScript }
    try {
        $start = $common
        if ($Config) { $start += '-Config', $Config }
        if ((Invoke-Step 'start.ps1' $start) -ne 0) { throw 'getting ready failed, so the game was not started' }

        $run = $common + @('-EmulatorDir', $emulator, '-Network', '-Identity')
        if ($Config) { $run += '-Config', $Config }
        if ($GameRoot) { $run += '-GameRoot', $GameRoot }
        $code = Invoke-Step 'run-game.ps1' $run
        if ($code -ne 0) { throw "the game ended with an error (exit code $code)" }
    } finally {
        if ((Invoke-Step 'stop.ps1' ($common + '-KeepFirewall')) -ne 0) {
            $failed = $true
            Write-Host 'play: cleaning up failed; run scripts\stop.ps1'
        }
    }
} catch {
    $failed = $true
    Write-Host "play: FAILED  $($_.Exception.Message)"
}

if ($failed) {
    if (-not $NoPause) { Read-Host 'Press Enter to close this window' | Out-Null }
    exit 1
}
Write-Host 'play: OK'
exit 0
