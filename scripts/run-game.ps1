<#
.SYNOPSIS
  Runs the installed game in our emulator build (.local\emu) and waits until it closes.
  The game folder is only read (REQ-100). Refuses to start with networking switched on
  (AGENTS.md "Safety order for networking"). Exit codes: the emulator's, or 2.
#>
[CmdletBinding()]
param(
    [string]$EmulatorDir,
    [string]$GameRoot = 'C:\Users\lukeh\Saved Games\NHL24-PC-v0.9.2b'
)
$ErrorActionPreference = 'Stop'
try {
    if (-not $EmulatorDir) { $EmulatorDir = Join-Path (Split-Path -Parent $PSScriptRoot) '.local\emu' }
    $exe = Join-Path $EmulatorDir 'nhl24.exe'
    # The emulator finds the 1.60 update in game-UPDATE, beside this folder.
    $eboot = Join-Path $GameRoot 'game\eboot.bin'
    foreach ($file in $exe, $eboot) { if (-not (Test-Path -LiteralPath $file)) { throw "not found: $file" } }
    $config = Get-Content -Raw -LiteralPath (Join-Path $EmulatorDir 'user\config.json') | ConvertFrom-Json
    if ($config.Network.connected_to_network -ne $false -or $config.Network.shad_net_enabled -ne $false) {
        throw 'networking is not switched off; run scripts\build-emulator.ps1'
    }
    $run = Start-Process -FilePath $exe -WorkingDirectory $EmulatorDir -Wait -PassThru `
        -ArgumentList "-g `"$eboot`" -p nhl24.xml"
} catch {
    Write-Output "run-game: ERROR  $($_.Exception.Message)"
    exit 2
}
Write-Output "run-game: the emulator ended with exit code $($run.ExitCode)"
exit $run.ExitCode
