<#
  Pester 5 tests for scripts\play.ps1, create-shortcut.ps1 and stop.ps1 -KeepFirewall.

  No game, no real emulator and no firewall change: a small stand-in program takes the
  emulator's place and a stand-in keeps the firewall rules in a file. Data lives in a
  temporary folder (with a space in its name) and the server uses a free loopback port.

  Run with: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1 -Path tests\scripts\play.Tests.ps1
#>

BeforeAll {
    $script:scripts = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'scripts'
    $script:work = Join-Path ([IO.Path]::GetTempPath()) ('hut play ' + [Guid]::NewGuid().ToString('N'))
    $script:root = Join-Path $work 'data'
    $script:emu = Join-Path $root 'emu'
    $script:exe = Join-Path $emu 'nhl24.exe'
    $script:game = Join-Path $work 'game folder'
    $script:rules = Join-Path $work 'fake-rules.json'
    $script:calls = Join-Path $work 'fake-calls.txt'
    $script:seen = Join-Path $work 'what the game saw.txt'
    New-Item -ItemType Directory -Force (Join-Path $work 'config'), (Join-Path $emu 'user'), (Join-Path $game 'game') | Out-Null
    Set-Content -LiteralPath (Join-Path $game 'game\eboot.bin') 'not a game'
    Set-Content -LiteralPath (Join-Path $emu 'user\config.json') '{ "Network": { "connected_to_network": false, "shad_net_enabled": false } }'

    # Stands in for the emulator: notes whether the server and the rules are there, then
    # ends with the exit code asked for.
    Add-Type -OutputAssembly $exe -OutputType WindowsApplication -TypeDefinition @'
using System;
using System.IO;
public static class FakeEmulator {
    public static int Main() {
        var servers = System.Diagnostics.Process.GetProcessesByName("Hut.Server").Length;
        var rules = File.Exists(Environment.GetEnvironmentVariable("HUT_FAKE_RULES"));
        var config = File.ReadAllText("user\\config.json").Replace(" ", "");
        var network = config.Contains("\"connected_to_network\":true");
        var identity = config.Contains("\"hut_local_identity\":true");
        Directory.CreateDirectory("user\\log");
        File.WriteAllLines("user\\log\\shad_log.txt", new[] {
            "[Config] <Info> (m) e:1 Run: Network isHutLocalMode: true",
            "[Lib.Net] <Warning> (m) e:1 LogSink: [HutNet] resolve host=signin.invalid result=FAIL",
            "[NpHandler] <Warning> (m) e:1 SignInLocalUser: [HutNp] state user_id=1000 state=SignedIn" });
        File.AppendAllText(Environment.GetEnvironmentVariable("HUT_FAKE_SEEN"),
            "server=" + (servers > 0) + " rules=" + rules + " network=" + network +
            " identity=" + identity + Environment.NewLine);
        var wait = Environment.GetEnvironmentVariable("HUT_FAKE_WAIT");
        if (wait != null) { System.Threading.Thread.Sleep(int.Parse(wait)); }
        var code = Environment.GetEnvironmentVariable("HUT_FAKE_EXIT");
        return code == null ? 0 : int.Parse(code);
    }
}
'@
    $env:HUT_FAKE_SEEN = $seen
    $env:HUT_FAKE_RULES = $rules

    $script:fake = Join-Path $work 'fake firewall.ps1'
    Set-Content -LiteralPath $fake -Value @"
`$fakeRules = '$rules'
`$fakeCalls = '$calls'
"@
    Add-Content -LiteralPath $fake -Value @'
function Get-HutFirewallRules {
    if (-not (Test-Path -LiteralPath $fakeRules)) { return }
    Get-Content -Raw -LiteralPath $fakeRules | ConvertFrom-Json | ForEach-Object { $_ }
}
function Get-HutDisabledFirewallProfiles { }
function Set-HutFirewall([string]$Action, [string]$Program, [string]$Log) {
    Add-Content -LiteralPath $fakeCalls $Action
    if ($env:HUT_FAKE_DECLINE) { throw 'the Windows permission prompt was declined' }
    if ($Action -eq 'Add') {
        ConvertTo-Json -InputObject @(Get-HutRuleSpecs $Program) -Depth 3 | Set-Content -LiteralPath $fakeRules
    } else {
        Remove-Item -LiteralPath $fakeRules -ErrorAction SilentlyContinue
    }
}
'@

    $l = New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback, 0)
    $l.Start()
    $port = $l.LocalEndpoint.Port
    $l.Stop()
    $script:config = Join-Path $work 'config\good.jsonc'
    [IO.File]::WriteAllText($config, '{ "server": { "bind_address": "127.0.0.1", "listeners": [ { "name": "test", "port": ' +
        $port + ' } ] }, "paths": { "local_root": "data" } }')

    function Invoke-Script([string]$name, [string[]]$more) {
        $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $script:scripts $name),
            '-Root', $script:root, '-FirewallScript', $script:fake) + @($more)
        $out = & powershell @arguments
        return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
    }
    function Invoke-Play {
        Invoke-Script 'play.ps1' @('-Config', $script:config, '-GameRoot', $script:game, '-NoPause')
    }
    function Get-Calls { if (Test-Path $script:calls) { Get-Content $script:calls } }
    function Get-Seen { if (Test-Path $script:seen) { Get-Content $script:seen } }
    function Get-TestProcess([string]$name) {
        @(Get-Process -Name $name -ErrorAction SilentlyContinue |
            Where-Object { $_.Path -and $_.Path.StartsWith($script:root, [StringComparison]::OrdinalIgnoreCase) })
    }
    function Stop-TestProcess([string]$name) {
        Get-TestProcess $name | ForEach-Object { $_.Kill(); $_.WaitForExit(10000) | Out-Null }
    }
}

AfterAll {
    Stop-TestProcess 'nhl24'
    Stop-TestProcess 'Hut.Server'
    Remove-Item Env:HUT_FAKE_SEEN, Env:HUT_FAKE_RULES, Env:HUT_FAKE_EXIT, Env:HUT_FAKE_WAIT, Env:HUT_FAKE_DECLINE -ErrorAction SilentlyContinue
    # Windows can hold a program for a moment after it has ended.
    foreach ($try in 1..20) {
        if (-not (Test-Path $script:work)) { break }
        try { Remove-Item -Recurse -Force $script:work -ErrorAction Stop } catch { Start-Sleep -Milliseconds 500 }
    }
}

Describe 'play.ps1' {
    BeforeEach { Remove-Item -LiteralPath $seen, $calls -ErrorAction SilentlyContinue }
    AfterEach {
        Remove-Item Env:HUT_FAKE_EXIT, Env:HUT_FAKE_WAIT, Env:HUT_FAKE_DECLINE -ErrorAction SilentlyContinue
        Stop-TestProcess 'nhl24'
        Invoke-Script 'stop.ps1' | Out-Null
    }

    It 'runs the game networked and signed in, with the server up and the block on, then stops the server and keeps the block' {
        $r = Invoke-Play
        $r.Code | Should -Be 0 -Because $r.Text
        @(Get-Seen) | Should -Be 'server=True rules=True network=True identity=True'
        $after = Get-Content -Raw -LiteralPath (Join-Path $emu 'user\config.json') | ConvertFrom-Json
        $after.Network.connected_to_network | Should -BeFalse
        $after.Network.hut_local_identity | Should -BeFalse
        (Get-TestProcess 'Hut.Server').Count | Should -Be 0
        Test-Path $rules | Should -BeTrue
        (Invoke-Script 'status.ps1').Text | Should -Match 'OpenNHL24HUT-block-in applied'
    }

    It 'asks for no permission the second time' {
        (Invoke-Play).Code | Should -Be 0
        (Invoke-Play).Code | Should -Be 0
        @(Get-Calls) | Should -Be 'Add'
        @(Get-Seen).Count | Should -Be 2
    }

    It 'leaves the rules removable with stop.ps1' {
        (Invoke-Play).Code | Should -Be 0
        (Invoke-Script 'stop.ps1').Code | Should -Be 0
        Test-Path $rules | Should -BeFalse
    }

    It 'still stops the server when the game ends with an error' {
        $env:HUT_FAKE_EXIT = '3'
        $r = Invoke-Play
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'exit code 3'
        (Get-TestProcess 'Hut.Server').Count | Should -Be 0
        Test-Path $rules | Should -BeTrue
    }

    It 'does not launch the game when starting fails' {
        $env:HUT_FAKE_DECLINE = '1'
        $r = Invoke-Play
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'declined'
        @(Get-Seen).Count | Should -Be 0
        (Get-TestProcess 'Hut.Server').Count | Should -Be 0
    }

    It 'does nothing beside a game that is already running' {
        $env:HUT_FAKE_WAIT = '60000'
        Start-Process -FilePath $exe -WindowStyle Hidden
        $r = Invoke-Play
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'already running'
        @(Get-Calls).Count | Should -Be 0
        (Get-TestProcess 'Hut.Server').Count | Should -Be 0
    }
}

Describe 'create-shortcut.ps1' {
    It 'puts a shortcut to play.ps1 in the given folder, and can be repeated' {
        $desktop = Join-Path $work 'desk top'
        New-Item -ItemType Directory -Force $desktop | Out-Null
        foreach ($run in 1, 2) {
            & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $scripts 'create-shortcut.ps1') -Desktop $desktop | Out-Null
            $LASTEXITCODE | Should -Be 0
        }
        $made = @(Get-ChildItem $desktop)
        $made.Name | Should -Be 'OpenNHL24 HUT.lnk'
        $link = (New-Object -ComObject WScript.Shell).CreateShortcut($made[0].FullName)
        $link.TargetPath | Should -Match 'powershell\.exe$'
        $link.Arguments | Should -Be "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $scripts 'play.ps1')`""
        $link.WorkingDirectory | Should -Be (Split-Path -Parent $scripts)
    }
}
