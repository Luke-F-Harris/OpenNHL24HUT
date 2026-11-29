<#
  The network switches in the emulator's user\config.json, for run-game.ps1, start.ps1
  and stop.ps1. Dot-source this file. Windows PowerShell 5.1 compatible.
  (build-emulator.ps1 switches them off itself after a build.)
#>

function Read-HutEmulatorConfig([string]$Path) {
    Get-Content -Raw -LiteralPath $Path -Encoding UTF8 | ConvertFrom-Json
}

# True when the settings would start the emulator with its network on. An old-style key
# under General overrides the Network section.
function Test-HutNetworkOn($Config) {
    return [bool]($Config.Network.connected_to_network -or $Config.General.connected_to_network)
}

# -On: network on, with the loopback guard (hut_local_mode), shadNet and UPnP off.
# Without it: network off; the guard setting is left as it is.
function Set-HutEmulatorNetwork([string]$Path, [switch]$On) {
    $config = Read-HutEmulatorConfig $Path
    if (-not $config.Network) {
        $config | Add-Member -NotePropertyName Network -NotePropertyValue ([pscustomobject]@{}) -Force
    }
    $values = [ordered]@{ connected_to_network = [bool]$On; shad_net_enabled = $false; enable_upnp = $false }
    foreach ($key in $values.Keys) {
        $config.Network | Add-Member -NotePropertyName $key -NotePropertyValue $values[$key] -Force
        if ($config.General -and $config.General.PSObject.Properties[$key]) { $config.General.$key = $values[$key] }
    }
    if ($On) { $config.Network | Add-Member -NotePropertyName hut_local_mode -NotePropertyValue $true -Force }
    # Written beside the file and moved over it; without a byte order mark, as the
    # emulator writes it.
    [IO.File]::WriteAllText("$Path.new", (ConvertTo-Json $config -Depth 20))
    Move-Item -LiteralPath "$Path.new" -Destination $Path -Force
}

# For start.ps1 and stop.ps1: a networked run that was cut short leaves the network on.
function Disable-HutLeftoverNetwork([string]$Path) {
    if ((Test-Path -LiteralPath $Path) -and (Test-HutNetworkOn (Read-HutEmulatorConfig $Path))) {
        Set-HutEmulatorNetwork $Path
        Write-Output 'the emulator network was still switched on; now off'
    }
}
