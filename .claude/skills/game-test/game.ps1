<#
.SYNOPSIS
  Lets an agent test the running game: launch it, take screenshots, press buttons and
  close it. Used by the game-test skill. Windows PowerShell 5.1 compatible.

.DESCRIPTION
  -Action Launch      refuses if a game is already running or the firewall block is
                      missing (so it never raises a permission prompt), runs
                      scripts\start.ps1 and starts scripts\run-game.ps1 -Network -Identity
                      in a hidden window. Waits for the game window.
  -Action Screenshot  asks the emulator for a picture of the game and prints its path.
                      With -Overlays the picture also holds what the emulator draws over
                      the game, such as its on-screen keyboard.
  -Action Press       presses controller buttons, one after the other.
  -Action Status      says whether the test's game is running.
  -Action Close       closes the game window, waits for run-game.ps1's checks, stops the
                      server (firewall rules stay) and prints the run's output.

  Screenshot, Press and Close act only on a game that -Action Launch started, so a game
  the owner is playing is never touched. Keys are sent to the game window itself.

  Exit codes: 0 done, 1 failed.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Launch', 'Screenshot', 'Press', 'Status', 'Close')][string]$Action,
    # Press: button names from input_config\default.ini, for example "pad_right cross".
    [string]$Buttons,
    # Screenshot: a short name for the picture.
    [string]$Name = 'screen',
    # Screenshot: include what the emulator draws over the game (the on-screen keyboard),
    # with its own hotkey for that, left Alt + F12.
    [switch]$Overlays,
    # Press: how long each button is held, and the pause after it (milliseconds).
    [int]$HoldMs = 150,
    [int]$PauseMs = 800
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$root = Join-Path $repo '.local'
$scripts = Join-Path $repo 'scripts'
$emulator = Join-Path $root 'emu'
$program = Join-Path $emulator 'nhl24.exe'
$marker = Join-Path $root 'state\agent-test.json'

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class HutWindow {
    delegate bool EnumProc(IntPtr window, IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr state);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
    // The emulator's game window (SDL), not its console window.
    public static IntPtr Find(uint processId) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((window, state) => {
            uint owner;
            GetWindowThreadProcessId(window, out owner);
            if (owner != processId || !IsWindowVisible(window)) return true;
            var name = new StringBuilder(256);
            GetClassName(window, name, name.Capacity);
            if (!name.ToString().StartsWith("SDL")) return true;
            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }
}
'@

function Get-Games {
    @(Get-Process -Name 'nhl24' -ErrorAction SilentlyContinue | Where-Object { -not $_.Path -or $_.Path -eq $program })
}

function Read-Marker {
    if (Test-Path -LiteralPath $marker) { Get-Content -Raw -LiteralPath $marker | ConvertFrom-Json }
}

# The game this test started, or $null. Number and start time must both match.
function Get-TestGame($State) {
    if (-not $State -or -not $State.pid) { return }
    Get-Games | Where-Object { $_.Id -eq $State.pid -and $_.StartTime.ToUniversalTime().Ticks -eq $State.startTicks }
}

function Get-TestWindow {
    $game = Get-TestGame (Read-Marker)
    if (-not $game) { throw 'no game started by this test is running' }
    $window = [HutWindow]::Find($game.Id)
    if ($window -eq [IntPtr]::Zero) { throw 'the game window was not found' }
    return $window
}

# Virtual key codes for the key names used in the emulator's bindings.
function Get-KeyCode([string]$Key) {
    $named = @{ enter = 0x0D; backspace = 0x08; space = 0x20; lalt = 0x12; left = 0x25; up = 0x26; right = 0x27; down = 0x28; f12 = 0x7B }
    if ($named.ContainsKey($Key)) { return $named[$Key] }
    if ($Key -match '^[a-z0-9]$') { return [int][char]$Key.ToUpperInvariant() }
    throw "no key code for '$Key'"
}

# Button name -> key, from the keyboard section (the first binding of each button).
function Get-Bindings {
    $map = @{}
    foreach ($line in Get-Content -LiteralPath (Join-Path $emulator 'user\input_config\default.ini') -Encoding UTF8) {
        if ($line -match '^\s*(\w+)\s*=\s*(\w+)\s*$' -and -not $map.ContainsKey($Matches[1])) {
            $map[$Matches[1]] = $Matches[2]
        }
    }
    return $map
}

function Send-KeyDown([IntPtr]$Window, [string]$Key) {
    $code = Get-KeyCode $Key
    if (-not [HutWindow]::PostMessage($Window, 0x100, [IntPtr]$code, [IntPtr](Get-KeyData $code))) { throw 'the key could not be sent' }
}

function Send-KeyUp([IntPtr]$Window, [string]$Key) {
    $code = Get-KeyCode $Key
    # lParam of a key release has the top bit set; keep it a 32-bit value.
    $up = (Get-KeyData $code) -bor 0xC0000000L
    $signed = [BitConverter]::ToInt32([BitConverter]::GetBytes([long]$up), 0)
    [void][HutWindow]::PostMessage($Window, 0x101, [IntPtr]$code, [IntPtr]$signed)
}

# lParam of a key press: repeat count 1 and the key's scan code.
function Get-KeyData([int]$Code) {
    $data = [long]1 -bor ([long][HutWindow]::MapVirtualKey($Code, 0) -shl 16)
    # The arrow keys are "extended" keys; without this bit they read as the number pad.
    if ($Code -ge 0x25 -and $Code -le 0x28) { $data = $data -bor ([long]1 -shl 24) }
    return $data
}

function Send-Key([IntPtr]$Window, [string]$Key, [int]$Hold) {
    Send-KeyDown $Window $Key
    Start-Sleep -Milliseconds $Hold
    Send-KeyUp $Window $Key
}

function Invoke-Launch {
    $running = Get-Games
    if ($running) { throw "a game is already running (process $($running[0].Id)); it is left alone" }

    . (Join-Path $scripts 'lib\FirewallSpec.ps1')
    . (Join-Path $scripts 'lib\Firewall.ps1')
    $rules = @(Get-HutFirewallRules)
    if (@(Get-HutRuleSpecs $program | Where-Object { -not (Test-HutRule $rules $_) })) {
        throw 'the firewall block is not in place; run the game-test-setup skill first'
    }

    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $scripts 'start.ps1') | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'scripts\start.ps1 failed' }

    $folder = Join-Path $root ('agent-test\' + (Get-Date).ToUniversalTime().ToString('yyyyMMdd-HHmmss') + 'Z')
    New-Item -ItemType Directory -Force $folder, (Split-Path -Parent $marker) | Out-Null
    $output = Join-Path $folder 'run-game.txt'
    # A separate hidden PowerShell, so the game outlives this call and its output is kept.
    $command = "& powershell -NoProfile -ExecutionPolicy Bypass -File '$scripts\run-game.ps1' -Network -Identity " +
        "2>&1 | Out-File -LiteralPath '$output' -Encoding utf8; " +
        "Add-Content -LiteralPath '$output' -Value `"exit code `$LASTEXITCODE`" -Encoding utf8"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
    $runner = Start-Process powershell.exe -ArgumentList "-NoProfile -EncodedCommand $encoded" -WindowStyle Hidden -PassThru
    $state = @{ runner = $runner.Id; folder = $folder; pid = 0; startTicks = 0 }
    $state | ConvertTo-Json | Set-Content -LiteralPath $marker -Encoding utf8

    $deadline = (Get-Date).AddSeconds(90)
    while ((Get-Date) -lt $deadline -and -not $runner.HasExited) {
        $game = Get-Games | Select-Object -First 1
        if ($game -and [HutWindow]::Find($game.Id) -ne [IntPtr]::Zero) {
            $state.pid = $game.Id
            $state.startTicks = $game.StartTime.ToUniversalTime().Ticks
            $state | ConvertTo-Json | Set-Content -LiteralPath $marker -Encoding utf8
            Write-Output "game: running (process $($game.Id)); results in $folder"
            return
        }
        Start-Sleep -Milliseconds 500
    }
    if (Test-Path -LiteralPath $output) { Get-Content -LiteralPath $output }
    throw "no game window appeared; see $output, then run -Action Close"
}

function Invoke-Screenshot {
    $window = Get-TestWindow
    $shots = Join-Path $emulator 'user\screenshots'
    $began = Get-Date
    # The emulator names its two kinds of picture "..._game_..." and "..._hud_..." (with
    # overlays). F12 asks for the first, left Alt + F12 for the second.
    $filter = '*.png'
    if ($Overlays) {
        $filter = '*_hud_*.png'
        Send-KeyDown $window 'lalt'
        try {
            Start-Sleep -Milliseconds 100
            Send-Key $window 'f12' 100
        } finally {
            # Alt must not stay held: the next buttons would be read together with it.
            Send-KeyUp $window 'lalt'
        }
    } else {
        Send-Key $window 'f12' 100
    }
    $deadline = $began.AddSeconds(15)
    do {
        Start-Sleep -Milliseconds 700
        $new = Get-ChildItem -LiteralPath $shots -Filter $filter -ErrorAction SilentlyContinue |
            Where-Object { $_.LastWriteTime -ge $began -and $_.Length -gt 0 } |
            Sort-Object LastWriteTime | Select-Object -Last 1
    } while (-not $new -and (Get-Date) -lt $deadline)
    if (-not $new) { throw 'the emulator wrote no screenshot' }
    $safe = $Name -replace '[^\w\-]', '_'
    $copy = Join-Path (Read-Marker).folder ((Get-Date).ToString('HHmmss') + "-$safe.png")
    Copy-Item -LiteralPath $new.FullName -Destination $copy
    Write-Output "game: screenshot $copy"
}

function Invoke-Press {
    if (-not $Buttons) { throw 'Press needs -Buttons' }
    $bindings = Get-Bindings
    $wanted = @($Buttons -split '[ ,]+' | Where-Object { $_ })
    # All names are checked before the first press.
    foreach ($button in $wanted) {
        if (-not $bindings.ContainsKey($button)) { throw "unknown button '$button'; known: $(($bindings.Keys | Sort-Object) -join ', ')" }
    }
    foreach ($button in $wanted) {
        Send-Key (Get-TestWindow) $bindings[$button] $HoldMs
        Write-Output "game: pressed $button ($($bindings[$button]))"
        Start-Sleep -Milliseconds $PauseMs
    }
}

function Invoke-Close {
    $state = Read-Marker
    if (-not $state) { throw 'there is no test run to close' }
    $game = Get-TestGame $state
    if ($game) {
        $window = [HutWindow]::Find($game.Id)
        if ($window -ne [IntPtr]::Zero) { [void][HutWindow]::PostMessage($window, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) }
        if (-not $game.WaitForExit(45000)) {
            throw "the game did not close (process $($game.Id)); end that process only, then run -Action Close again"
        }
    } elseif (Get-Games) {
        # Never started here, or started again since: not ours to stop anything around.
        if (-not $state.pid) { throw 'a game is running that this test did not record; look before ending it' }
        throw 'another game is running; it is left alone'
    }
    # run-game.ps1 switches the network off and runs its checks after the game ends.
    $runner = Get-Process -Id $state.runner -ErrorAction SilentlyContinue
    if ($runner -and -not $runner.WaitForExit(120000)) { throw 'the checks after the game are still running' }
    $output = Join-Path $state.folder 'run-game.txt'
    if (Test-Path -LiteralPath $output) { Get-Content -LiteralPath $output | Out-Host }
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $scripts 'stop.ps1') -KeepFirewall | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'scripts\stop.ps1 -KeepFirewall failed' }
    Remove-Item -LiteralPath $marker
    Write-Output "game: closed; results in $($state.folder)"
}

try {
    switch ($Action) {
        'Launch' { Invoke-Launch }
        'Screenshot' { Invoke-Screenshot }
        'Press' { Invoke-Press }
        'Close' { Invoke-Close }
        'Status' {
            $game = Get-TestGame (Read-Marker)
            if ($game) { Write-Output "game: running (process $($game.Id))" }
            elseif (Get-Games) { Write-Output 'game: a game is running that this test did not start' }
            else { Write-Output 'game: not running' }
        }
    }
} catch {
    Write-Output "game: FAILED  $($_.Exception.Message)"
    exit 1
}
exit 0
