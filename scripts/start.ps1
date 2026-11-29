<#
.SYNOPSIS
  Gets the PC ready to play: backs up the saves, blocks the emulator from the network
  and starts the server. Undone by scripts\stop.ps1. Safe to run again.

.DESCRIPTION
  First switches the emulator's network off if a networked run left it on.
  1. Copies the emulator's saves and settings (user\home, config.json, users.json) to
     <Root>\backups\<time>. Stops here if that fails (REQ-101).
  2. Unless they are already in place: records two firewall rules in
     <Root>\state\applied.json, then adds them (outbound and inbound, every address but
     loopback, for the emulator executable only). Windows asks for administrator
     permission for this step alone.
  3. Starts the server (scripts\start-server.ps1).

  Exit codes: 0 ready, 1 failed (run scripts\stop.ps1 to undo anything applied).
  Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\start.ps1
#>
[CmdletBinding()]
param(
    # Configuration file. Defaults to config\hut.jsonc.
    [string]$Config,
    # Local data folder. Defaults to .local in the repository.
    [string]$Root,
    # The emulator folder. Defaults to <Root>\emu.
    [string]$EmulatorDir,
    # For tests: a stand-in for lib\Firewall.ps1.
    [string]$FirewallScript
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not $Config) { $Config = Join-Path $repo 'config\hut.jsonc' }
if (-not $Root) { $Root = Join-Path $repo '.local' }
$Root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root)
if (-not $EmulatorDir) { $EmulatorDir = Join-Path $Root 'emu' }
$EmulatorDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($EmulatorDir)
if (-not $FirewallScript) { $FirewallScript = Join-Path $PSScriptRoot 'lib\Firewall.ps1' }
. (Join-Path $PSScriptRoot 'lib\FirewallSpec.ps1')
. (Join-Path $PSScriptRoot 'lib\Applied.ps1')
. (Join-Path $PSScriptRoot 'lib\EmulatorConfig.ps1')
. $FirewallScript

try {
    Disable-HutLeftoverNetwork (Join-Path $EmulatorDir 'user\config.json') | ForEach-Object { Write-Output "start: $_" }
    $program = Join-Path $EmulatorDir 'nhl24.exe'
    if (-not (Test-Path -LiteralPath $program)) { throw "no emulator at $program; run scripts\build-emulator.ps1" }
    $off = @(Get-HutDisabledFirewallProfiles)
    if ($off) { throw "Windows Firewall is switched off for: $($off -join ', '). Switch it on and try again." }

    $backup = Join-Path $Root ('backups\' + (Get-Date).ToUniversalTime().ToString('yyyyMMdd-HHmmss-fff') + 'Z')
    New-Item -ItemType Directory -Force (Join-Path $backup 'user') | Out-Null
    foreach ($item in 'home', 'config.json', 'users.json') {
        $from = Join-Path $EmulatorDir "user\$item"
        if (Test-Path -LiteralPath $from) { Copy-Item -LiteralPath $from -Destination (Join-Path $backup 'user') -Recurse }
    }
    Write-Output "start: saves backed up to $backup"

    $wanted = @(Get-HutRuleSpecs $program)
    # Recorded first, also when the rules are already there, so stop.ps1 always knows.
    Write-Applied $Root @($wanted | ForEach-Object {
            @{ type = 'firewall-rule'; name = $_.Name; direction = $_.Direction; program = $program }
        })
    $rules = @(Get-HutFirewallRules)
    if (@($wanted | Where-Object { -not (Test-HutRule $rules $_) })) {
        Write-Output 'start: Windows will ask for permission to add the firewall rules; choose Yes'
        Set-HutFirewall -Action Add -Program $program -Log (Join-Path $Root 'state\firewall-error.txt')
        $rules = @(Get-HutFirewallRules)
        foreach ($rule in $wanted) {
            if (-not (Test-HutRule $rules $rule)) {
                $seen = $rules | Where-Object { $_.Name -eq $rule.Name } | ConvertTo-Json -Compress
                throw "the firewall rule $($rule.Name) is not as expected after adding it: $seen"
            }
        }
    }
    Write-Output "start: firewall blocks $program from everything but this PC"
} catch {
    Write-Output "start: FAILED  $($_.Exception.Message)"
    exit 1
}

& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'start-server.ps1') -Root $Root -Config $Config
if ($LASTEXITCODE -ne 0) {
    Write-Output 'start: FAILED  the server did not start; run scripts\stop.ps1'
    exit 1
}
Write-Output 'start: OK. Launch the game with scripts\run-game.ps1, and run scripts\stop.ps1 afterwards.'
exit 0
