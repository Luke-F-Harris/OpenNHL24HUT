<#
  The network switches in the emulator's user\config.json, for run-game.ps1, start.ps1
  and stop.ps1, and the redirect list of the project settings. Dot-source this file.
  Windows PowerShell 5.1 compatible.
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

# The project settings (config\hut.jsonc) as an object.
function Read-HutProjectConfig([string]$Path) {
    $text = Get-Content -Raw -LiteralPath $Path -Encoding UTF8
    # ConvertFrom-Json takes no comments or trailing commas. Matching whole strings first
    # keeps what is inside them.
    $string = '("(?:\\.|[^"\\])*")'
    $text = [regex]::Replace($text, "$string|//[^\r\n]*|/\*[\s\S]*?\*/", '$1')
    $text = [regex]::Replace($text, "$string|,(?=\s*[\]}])", '$1')
    return ConvertFrom-Json $text
}

# The emulator.redirects list of config\hut.jsonc. Throws for an entry without a host, or
# with an address that is neither on this PC (127.x.x.x) nor empty.
function Read-HutRedirects([string]$Path) {
    foreach ($entry in @((Read-HutProjectConfig $Path).emulator.redirects | Where-Object { $_ })) {
        if (-not $entry.host) { throw "a redirect in $Path has no host" }
        if ($entry.address -ne '' -and $entry.address -notmatch '^127(\.\d{1,3}){3}$') {
            throw "the redirect for $($entry.host) in $Path does not point at this PC: '$($entry.address)'"
        }
        [pscustomobject]@{ host = [string]$entry.host; address = [string]$entry.address }
    }
}

# -On: network on, with the loopback guard (hut_local_mode), shadNet and UPnP off, and
# with -Redirects as the redirect table. -Identity: also the local signed-in user.
# Without -On: network and local identity off; guard and table are left as they are.
function Set-HutEmulatorNetwork([string]$Path, [switch]$On, [switch]$Identity, [object[]]$Redirects) {
    $config = Read-HutEmulatorConfig $Path
    if (-not $config.Network) {
        $config | Add-Member -NotePropertyName Network -NotePropertyValue ([pscustomobject]@{}) -Force
    }
    $values = [ordered]@{ connected_to_network = [bool]$On; shad_net_enabled = $false; enable_upnp = $false }
    foreach ($key in $values.Keys) {
        $config.Network | Add-Member -NotePropertyName $key -NotePropertyValue $values[$key] -Force
        if ($config.General -and $config.General.PSObject.Properties[$key]) { $config.General.$key = $values[$key] }
    }
    $config.Network | Add-Member -NotePropertyName hut_local_identity -NotePropertyValue ([bool]($On -and $Identity)) -Force
    if ($On) {
        $config.Network | Add-Member -NotePropertyName hut_local_mode -NotePropertyValue $true -Force
        $config.Network | Add-Member -NotePropertyName hut_redirects -NotePropertyValue @($Redirects | Where-Object { $_ }) -Force
    }
    # Written beside the file and moved over it; without a byte order mark, as the
    # emulator writes it.
    [IO.File]::WriteAllText("$Path.new", (ConvertTo-Json $config -Depth 20))
    Move-Item -LiteralPath "$Path.new" -Destination $Path -Force
}

# For start.ps1 and stop.ps1: a networked run that was cut short leaves the network on.
function Disable-HutLeftoverNetwork([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return }
    $config = Read-HutEmulatorConfig $Path
    if ((Test-HutNetworkOn $config) -or $config.Network.hut_local_identity) {
        Set-HutEmulatorNetwork $Path
        Write-Output 'the emulator network or local identity was still switched on; now off'
    }
}
