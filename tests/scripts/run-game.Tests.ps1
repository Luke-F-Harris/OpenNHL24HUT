<#
  Pester 5 tests for scripts\run-game.ps1, offline and with -Network, and for start.ps1 and
  stop.ps1 switching the emulator's network off again.

  No game, no real emulator, no network and no firewall change: a small stand-in program
  takes the emulator's place and writes a hand-made log, and a stand-in answers for the
  firewall. Everything is in a temporary folder.

  Run with: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1 -Path tests\scripts\run-game.Tests.ps1
#>

BeforeAll {
    $script:scripts = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'scripts'
    $script:work = Join-Path ([IO.Path]::GetTempPath()) ('hut run ' + [Guid]::NewGuid().ToString('N'))
    $script:root = Join-Path $work 'data'
    $script:emu = Join-Path $root 'emu'
    $script:exe = Join-Path $emu 'nhl24.exe'
    $script:config = Join-Path $emu 'user\config.json'
    $script:log = Join-Path $emu 'user\log\shad_log.txt'
    $script:game = Join-Path $work 'game folder'
    $script:seen = Join-Path $work 'config the game saw.json'
    $script:next = Join-Path $work 'next log.txt'
    $script:settings = Join-Path $work 'hut.jsonc'
    New-Item -ItemType Directory -Force (Split-Path $log), (Join-Path $game 'game') | Out-Null
    Set-Content -LiteralPath (Join-Path $game 'game\eboot.bin') 'not a game'

    # Stands in for the emulator: keeps a copy of the settings it was started with, writes
    # the prepared log and ends with the exit code asked for.
    Add-Type -OutputAssembly $exe -OutputType ConsoleApplication -TypeDefinition @'
using System;
using System.IO;
public static class FakeEmulator {
    public static int Main() {
        File.Copy("user\\config.json", Environment.GetEnvironmentVariable("HUT_FAKE_SEEN"), true);
        var next = Environment.GetEnvironmentVariable("HUT_FAKE_LOG");
        if (File.Exists(next)) { File.WriteAllText("user\\log\\shad_log.txt", File.ReadAllText(next)); }
        var touch = Environment.GetEnvironmentVariable("HUT_FAKE_TOUCH");
        if (touch != null) { File.WriteAllText(touch, "written by the game"); }
        var code = Environment.GetEnvironmentVariable("HUT_FAKE_EXIT");
        return code == null ? 0 : int.Parse(code);
    }
}
'@
    $env:HUT_FAKE_SEEN = $seen
    $env:HUT_FAKE_LOG = $next

    $script:fake = Join-Path $work 'fake firewall.ps1'
    Set-Content -LiteralPath $fake -Value @'
function Get-HutFirewallRules { if (-not $env:HUT_FAKE_NO_RULES) { Get-HutRuleSpecs $env:HUT_FAKE_PROGRAM } }
function Get-HutDisabledFirewallProfiles { }
function Set-HutFirewall { throw 'no test here may change the firewall' }
'@
    $env:HUT_FAKE_PROGRAM = $exe

    $script:goodLog = @(
        '[Config] <Info> (shadPS4:Main) emulator.cpp:481 Run: Network isHutLocalMode: true'
        '[Lib.Net] <Warning> (Game:Main) hut_log_sink.h:17 LogSink: [HutNet] resolve host=signin.invalid result=FAIL'
        '[Lib.Net] <Warning> (Game:Main) hut_log_sink.h:17 LogSink: [HutNet] connect addr=1.1.1.1 port=80 proto=tcp action=DENY'
    )

    $script:signedIn = "[NpHandler] <Warning> (m) np_handler.cpp:1 SignInLocalUser: [HutNp] state user_id=1000 state=SignedIn online_id='HUTPlayer' account_id=1000000001"

    # The project settings, with the things the emulator-side reader has to cope with.
    function Write-Settings([string]$redirects) {
        if (-not $PSBoundParameters.ContainsKey('redirects')) {
            $redirects = '{ "host": "redirector.invalid", "address": "127.0.0.1" }, // trailing note
                /* a block
                   note */
                { "host": "*.shadnet.invalid", "address": "" },'
        }
        [IO.File]::WriteAllText($script:settings, @"
// comment with a "quote"
{
  "paths": { "local_root": ".local//data, ]" },
  "emulator": { "redirects": [ $redirects ] },
}
"@)
    }

    function Write-Config([string]$json) {
        if (-not $json) {
            $json = '{ "General": { "volume_slider": 100 }, "Log": { "filter": "x" },
                "Network": { "connected_to_network": false, "shad_net_enabled": false, "enable_upnp": false } }'
        }
        [IO.File]::WriteAllText($script:config, $json)
    }
    function Read-Config([string]$path = $script:config) { Get-Content -Raw -LiteralPath $path | ConvertFrom-Json }
    function Invoke-Game([switch]$Network, [switch]$Identity) {
        $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $script:scripts 'run-game.ps1'),
            '-Root', $script:root, '-GameRoot', $script:game, '-FirewallScript', $script:fake,
            '-Config', $script:settings)
        if ($Network) { $arguments += '-Network' }
        if ($Identity) { $arguments += '-Identity' }
        $out = & powershell @arguments
        return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
    }
}

AfterAll {
    Remove-Item Env:HUT_FAKE_SEEN, Env:HUT_FAKE_LOG, Env:HUT_FAKE_PROGRAM -ErrorAction SilentlyContinue
    if (Test-Path $script:work) { Remove-Item -Recurse -Force $script:work }
}

Describe 'run-game.ps1' {
    BeforeEach {
        Write-Config
        Write-Settings
        Set-Content -LiteralPath $next -Value $goodLog -Encoding UTF8
        Remove-Item -LiteralPath $seen, $log -ErrorAction SilentlyContinue
    }
    AfterEach {
        Remove-Item Env:HUT_FAKE_EXIT, Env:HUT_FAKE_TOUCH, Env:HUT_FAKE_NO_RULES -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath (Join-Path $game 'new file') -ErrorAction SilentlyContinue
    }

    It 'launches offline without touching the settings or reporting' {
        $before = Get-Content -Raw $config
        $r = Invoke-Game
        $r.Code | Should -Be 0 -Because $r.Text
        Get-Content -Raw $config | Should -Be $before
        $r.Text | Should -Not -Match 'net-report'
    }

    It 'refuses an offline launch while networking is switched on' {
        Write-Config '{ "Network": { "connected_to_network": true, "shad_net_enabled": false } }'
        (Invoke-Game).Code | Should -Be 2
        Test-Path $seen | Should -BeFalse
    }

    It 'launches with the network and the guard on, then switches the network off' {
        $r = Invoke-Game -Network
        $r.Code | Should -Be 0 -Because $r.Text
        $during = (Read-Config $seen).Network
        $during.connected_to_network | Should -BeTrue
        $during.hut_local_mode | Should -BeTrue
        $during.shad_net_enabled | Should -BeFalse
        $during.enable_upnp | Should -BeFalse
        $after = Read-Config
        $after.Network.connected_to_network | Should -BeFalse
        $after.Network.hut_local_mode | Should -BeTrue
        $after.General.volume_slider | Should -Be 100
        $after.Log.filter | Should -Be 'x'
    }

    It 'keeps a copy of the log, shows the report and checks the game folder' {
        $r = Invoke-Game -Network
        $r.Text | Should -Match 'WARN\s+.*1\.1\.1\.1'
        $r.Text | Should -Match 'net-report: OK with 2 warning'
        $r.Text | Should -Match 'snapshot-game: unchanged'
        $copy = @(Get-ChildItem (Join-Path $root 'logs\emulator'))
        $copy.Count | Should -BeGreaterThan 0
        @(Get-Content $copy[-1].FullName).Count | Should -Be 3
    }

    It 'does not launch with the network on without the firewall rules' {
        $env:HUT_FAKE_NO_RULES = '1'
        $r = Invoke-Game -Network
        $r.Code | Should -Be 2
        $r.Text | Should -Match 'start\.ps1'
        Test-Path $seen | Should -BeFalse
        (Read-Config).Network.connected_to_network | Should -BeFalse
    }

    It 'switches off an old-style network setting that would override the new one' {
        Write-Config '{ "General": { "connected_to_network": false, "shad_net_enabled": false }, "Network": {} }'
        (Invoke-Game -Network).Code | Should -Be 0
        (Read-Config $seen).General.connected_to_network | Should -BeTrue
        (Read-Config $seen).General.shad_net_enabled | Should -BeFalse
        (Read-Config).General.connected_to_network | Should -BeFalse
    }

    It 'refuses a networked launch with shadNet switched on in <section>' -ForEach @(
        @{ section = 'Network' }, @{ section = 'General' }
    ) {
        Write-Config "{ `"$section`": { `"connected_to_network`": false, `"shad_net_enabled`": true } }"
        $r = Invoke-Game -Network
        $r.Code | Should -Be 2
        $r.Text | Should -Match 'shadNet'
        Test-Path $seen | Should -BeFalse
    }

    It 'switches the network off and still reports when the game fails' {
        $env:HUT_FAKE_EXIT = '3'
        $r = Invoke-Game -Network
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'exit code 3'
        $r.Text | Should -Match 'net-report: OK'
        (Read-Config).Network.connected_to_network | Should -BeFalse
    }

    It 'fails when <case>' -ForEach @(
        @{ case = 'the log does not show the guard on'; expect = 'guard'
            lines = @('[Lib.Net] <Warning> (G) a:1 f: [HutNet] resolve host=localhost result=127.0.0.1') }
        @{ case = 'the log shows nothing about the network'; expect = 'no data'
            lines = @('[Config] <Info> (m) e:1 Run: Network isHutLocalMode: true') }
        @{ case = 'something was allowed out'; expect = 'ALLOWED'
            lines = @('[Config] <Info> (m) e:1 Run: Network isHutLocalMode: true'
                '[Lib.Net] <Warning> (G) a:1 f: [HutNet] connect addr=203.0.113.5 port=443 proto=tcp action=ALLOW') }
    ) {
        Set-Content -LiteralPath $next -Value $lines -Encoding UTF8
        $r = Invoke-Game -Network
        $r.Code | Should -Be 1
        $r.Text | Should -Match $expect
    }

    It 'does not judge a log left over from an earlier run' {
        Set-Content -LiteralPath $log -Value $goodLog -Encoding UTF8
        (Get-Item $log).LastWriteTimeUtc = (Get-Date).ToUniversalTime().AddHours(-1)
        Remove-Item -LiteralPath $next
        $r = Invoke-Game -Network
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'no log from this run'
    }

    It 'gives the emulator the redirect list of the project settings' {
        $r = Invoke-Game -Network
        $r.Code | Should -Be 0 -Because $r.Text
        $table = @((Read-Config $seen).Network.hut_redirects)
        $table.Count | Should -Be 2
        $table[0].host | Should -Be 'redirector.invalid'
        $table[0].address | Should -Be '127.0.0.1'
        $table[1].address | Should -Be ''
    }

    It 'writes a list of one redirect as a list' {
        Write-Settings '{ "host": "one.invalid", "address": "127.0.0.1" }'
        (Invoke-Game -Network).Code | Should -Be 0
        Get-Content -Raw $seen | Should -Match '"hut_redirects":\s*\['
    }

    It 'does not launch with <case> in the redirect list' -ForEach @(
        @{ case = 'an address off this PC'; entry = '{ "host": "a.invalid", "address": "203.0.113.5" }' }
        @{ case = 'a name as the address'; entry = '{ "host": "a.invalid", "address": "127.invalid" }' }
        @{ case = 'no host'; entry = '{ "address": "127.0.0.1" }' }
    ) {
        Write-Settings $entry
        $r = Invoke-Game -Network
        $r.Code | Should -Be 2
        $r.Text | Should -Match 'redirect'
        Test-Path $seen | Should -BeFalse
    }

    It 'leaves the local identity off without -Identity' {
        (Invoke-Game -Network).Code | Should -Be 0
        (Read-Config $seen).Network.hut_local_identity | Should -BeFalse
    }

    It 'launches with the local identity on and switches it off afterwards' {
        Set-Content -LiteralPath $next -Value ($goodLog + $signedIn) -Encoding UTF8
        $r = Invoke-Game -Network -Identity
        $r.Code | Should -Be 0 -Because $r.Text
        (Read-Config $seen).Network.hut_local_identity | Should -BeTrue
        (Read-Config).Network.hut_local_identity | Should -BeFalse
    }

    It 'fails when -Identity was asked for and the log shows no sign-in' {
        $r = Invoke-Game -Network -Identity
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'sign'
    }

    It 'refuses -Identity without -Network' {
        $r = Invoke-Game -Identity
        $r.Code | Should -Be 2
        $r.Text | Should -Match '-Network'
        Test-Path $seen | Should -BeFalse
    }

    It 'refuses an offline launch while the local identity is switched on' {
        Write-Config '{ "Network": { "connected_to_network": false, "shad_net_enabled": false, "hut_local_identity": true } }'
        (Invoke-Game).Code | Should -Be 2
        Test-Path $seen | Should -BeFalse
    }

    It 'fails when the game folder changed' {
        $env:HUT_FAKE_TOUCH = Join-Path $game 'new file'
        $r = Invoke-Game -Network
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'ADDED'
    }
}

Describe '<script> and a network left switched on' -ForEach @(
    @{ script = 'start.ps1' }, @{ script = 'stop.ps1' }
) {
    It 'switches it off' {
        Write-Config '{ "Network": { "connected_to_network": true, "shad_net_enabled": false, "hut_local_mode": true } }'
        # A profile switched off makes start.ps1 end right after its first duty.
        $failing = Join-Path $work 'profile off.ps1'
        Set-Content -LiteralPath $failing -Value @'
function Get-HutFirewallRules { }
function Get-HutDisabledFirewallProfiles { 'Private' }
function Set-HutFirewall { throw 'no test here may change the firewall' }
'@
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $scripts $script) -Root $root -FirewallScript $failing | Out-Null
        (Read-Config).Network.connected_to_network | Should -BeFalse
        (Read-Config).Network.hut_local_mode | Should -BeTrue
    }

    It 'switches off a local identity left on' {
        Write-Config '{ "Network": { "connected_to_network": false, "shad_net_enabled": false, "hut_local_identity": true } }'
        $failing = Join-Path $work 'profile off.ps1'
        Set-Content -LiteralPath $failing -Value @'
function Get-HutFirewallRules { }
function Get-HutDisabledFirewallProfiles { 'Private' }
function Set-HutFirewall { throw 'no test here may change the firewall' }
'@
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $scripts $script) -Root $root -FirewallScript $failing | Out-Null
        (Read-Config).Network.hut_local_identity | Should -BeFalse
    }
}
