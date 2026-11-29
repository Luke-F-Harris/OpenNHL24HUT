<#
.SYNOPSIS
  Runs the installed game in our emulator build (.local\emu) and waits until it closes.
  The game folder is only read (REQ-100).

.DESCRIPTION
  Without -Network: offline. Refuses to start with the network or the local identity
  switched on.

  With -Network (design 3.2): refuses unless both firewall rules are in place (run
  scripts\start.ps1 first). Saves a listing of the game folder, switches the emulator's
  network on together with its loopback guard (hut_local_mode), shadNet and UPnP off,
  gives it the redirect list of config\hut.jsonc (addresses on this PC only), and launches
  only after reading those settings back. -Identity also switches on the local signed-in
  user (hut_local_identity) and fails the run if the log does not show the sign-in. After
  the game closes, also when it failed: switches network and identity off, keeps a copy of the emulator log in
  <Root>\logs\emulator, checks that the guard was on, runs scripts\net-report.ps1
  -AllowDenied (WARN lines are refused attempts, to be looked into) and compares the
  game folder.

  Exit codes: offline, the emulator's; with -Network, 0 when the game ended normally and
  every check passed, otherwise 1. 2: not started. Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\run-game.ps1 -Network
#>
[CmdletBinding()]
param(
    [string]$EmulatorDir,
    [string]$GameRoot = 'C:\Users\lukeh\Saved Games\NHL24-PC-v0.9.2b',
    # Launch with the emulator's network on.
    [switch]$Network,
    # With -Network: the game finds a user signed in.
    [switch]$Identity,
    # Project settings with the redirect list. Defaults to config\hut.jsonc.
    [string]$Config,
    # Local data folder. Defaults to .local in the repository.
    [string]$Root,
    # For tests: a stand-in for lib\Firewall.ps1.
    [string]$FirewallScript
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\EmulatorConfig.ps1')

function Invoke-Emulator {
    $run = Start-Process -FilePath $exe -WorkingDirectory $EmulatorDir -Wait -PassThru `
        -ArgumentList "-g `"$eboot`" -p nhl24.xml"
    return $run.ExitCode
}

function Invoke-Check([string]$Name, [string[]]$Arguments) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $Name) @Arguments | Out-Host
    return $LASTEXITCODE
}

try {
    if (-not $Root) { $Root = Join-Path (Split-Path -Parent $PSScriptRoot) '.local' }
    $Root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root)
    if (-not $EmulatorDir) { $EmulatorDir = Join-Path $Root 'emu' }
    $EmulatorDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($EmulatorDir)
    $exe = Join-Path $EmulatorDir 'nhl24.exe'
    # The emulator finds the 1.60 update in game-UPDATE, beside this folder.
    $eboot = Join-Path $GameRoot 'game\eboot.bin'
    foreach ($file in $exe, $eboot) { if (-not (Test-Path -LiteralPath $file)) { throw "not found: $file" } }
    $configPath = Join-Path $EmulatorDir 'user\config.json'
    $emulator = Read-HutEmulatorConfig $configPath

    if ($Identity -and -not $Network) { throw '-Identity needs -Network' }
    if (-not $Network) {
        if ((Test-HutNetworkOn $emulator) -or $emulator.Network.connected_to_network -ne $false -or
            $emulator.Network.shad_net_enabled -ne $false -or $emulator.Network.hut_local_identity) {
            throw 'networking is not switched off; run scripts\stop.ps1'
        }
    } else {
        if (-not $Config) { $Config = Join-Path (Split-Path -Parent $PSScriptRoot) 'config\hut.jsonc' }
        $redirects = @(Read-HutRedirects $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Config))
        if ($emulator.Network.shad_net_enabled -or $emulator.General.shad_net_enabled) {
            throw 'shadNet is switched on in the emulator settings; it must stay off'
        }
        if (Get-Process -Name 'nhl24' -ErrorAction SilentlyContinue | Where-Object { -not $_.Path -or $_.Path -eq $exe }) {
            throw 'the game is already running'
        }
        if (-not $FirewallScript) { $FirewallScript = Join-Path $PSScriptRoot 'lib\Firewall.ps1' }
        . (Join-Path $PSScriptRoot 'lib\FirewallSpec.ps1')
        . $FirewallScript
        $rules = @(Get-HutFirewallRules)
        if ((Get-HutDisabledFirewallProfiles) -or
            @(Get-HutRuleSpecs $exe | Where-Object { -not (Test-HutRule $rules $_) })) {
            throw 'the firewall block is not in place; run scripts\start.ps1 first'
        }
        $snapshot = @('-GameRoot', $GameRoot, '-SnapshotPath', (Join-Path $Root 'state\game-snapshot.json'))
        if ((Invoke-Check 'snapshot-game.ps1' (@('-Save') + $snapshot)) -ne 0) { throw 'the game folder could not be listed' }
    }
} catch {
    Write-Output "run-game: ERROR  $($_.Exception.Message)"
    exit 2
}

if (-not $Network) {
    try { $code = Invoke-Emulator } catch {
        Write-Output "run-game: ERROR  $($_.Exception.Message)"
        exit 2
    }
    Write-Output "run-game: the emulator ended with exit code $code"
    exit $code
}

$problems = @()
$launched = $false
$log = Join-Path $EmulatorDir 'user\log\shad_log.txt'
try {
    Set-HutEmulatorNetwork $configPath -On -Identity:$Identity -Redirects $redirects
    $now = Read-HutEmulatorConfig $configPath
    if ($now.Network.hut_local_mode -ne $true -or $now.Network.connected_to_network -ne $true -or
        $now.Network.shad_net_enabled -ne $false -or $now.Network.hut_local_identity -ne [bool]$Identity -or
        @($now.Network.hut_redirects | Where-Object { $_ }).Count -ne $redirects.Count) {
        throw 'the settings do not read back as asked for, with the guard on'
    }
    $who = if ($Identity) { ' and the local identity' } else { '' }
    Write-Output "run-game: network ON with the loopback guard$who; launching"
    $began = (Get-Date).ToUniversalTime()
    $launched = $true
    $code = Invoke-Emulator
    Write-Output "run-game: the emulator ended with exit code $code"
    if ($code -ne 0) { $problems += "the emulator ended with exit code $code" }
} catch {
    $problems += $_.Exception.Message
} finally {
    Set-HutEmulatorNetwork $configPath
    Write-Output 'run-game: network off again'
}

if ($launched) {
    if ((Test-Path -LiteralPath $log) -and (Get-Item -LiteralPath $log).LastWriteTimeUtc -ge $began.AddSeconds(-2)) {
        $folder = Join-Path $Root 'logs\emulator'
        New-Item -ItemType Directory -Force $folder | Out-Null
        $kept = Join-Path $folder ($began.ToString('yyyyMMdd-HHmmss-fff') + 'Z.log')
        Copy-Item -LiteralPath $log -Destination $kept
        # An emulator build without the guard ignores the setting and does not log this.
        if (-not (Select-String -LiteralPath $kept -SimpleMatch 'Network isHutLocalMode: true' -Quiet)) {
            $problems += 'the log does not show the loopback guard on'
        }
        if ($Identity -and -not (Select-String -LiteralPath $kept -Pattern '\[HutNp\] state .*state=SignedIn' -Quiet)) {
            $problems += 'the log does not show the local identity signed in'
        }
        if ((Invoke-Check 'net-report.ps1' @('-Log', $kept, '-Config', $configPath, '-AllowDenied')) -ne 0) {
            $problems += 'the network report did not pass'
        }
    } else {
        $problems += 'there is no log from this run, so nothing is known about its network use'
    }
    if ((Invoke-Check 'snapshot-game.ps1' (@('-Compare') + $snapshot)) -ne 0) {
        $problems += 'the game folder comparison did not pass'
    }
}

foreach ($problem in $problems) { Write-Output "run-game: FAILED  $problem" }
if ($problems) { exit 1 }
Write-Output 'run-game: OK  every check passed'
exit 0
