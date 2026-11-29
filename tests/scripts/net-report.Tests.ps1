<#
  Pester 5 tests for scripts\net-report.ps1. The log lines are written by hand in the
  emulator's format; no emulator, game or network is involved. The addresses are from
  the ranges reserved for documentation.

  Run with: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1 -Path tests\scripts\net-report.Tests.ps1
#>

BeforeAll {
    $script:report = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'scripts\net-report.ps1'
    $script:work = Join-Path ([IO.Path]::GetTempPath()) ('hut report ' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force $work | Out-Null
    $script:log = Join-Path $work 'shad_log.txt'
    $script:config = Join-Path $work 'config.json'
    [IO.File]::WriteAllText($config, '{ "Network": { "hut_local_mode": true, "hut_redirects": [
        { "host": "*.example.test", "address": "127.0.0.1" },
        { "host": "blocked.invalid", "address": "" },
        { "host": "lan.invalid", "address": "192.0.2.20" } ] } }')

    # One emulator log line around each [HutNet] text, among ordinary lines.
    function Invoke-Report([string[]]$net, [switch]$AllowDenied) {
        $lines = @('[Lib.Kernel] <Info> (shadPS4:Main) libs.cpp:113 InitHLELibs: Initializing HLE libraries')
        $lines += $net | ForEach-Object { "[Lib.Net] <Info> (Game:Main) libs.cpp:114 lambda: [HutNet] $_" }
        $lines += 'Skipped 1 duplicate messages..'
        Set-Content -LiteralPath $script:log -Value $lines -Encoding UTF8
        $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $script:report, '-Log', $script:log, '-Config', $script:config)
        if ($AllowDenied) { $arguments += '-AllowDenied' }
        $out = & powershell @arguments
        return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
    }

    $script:clean = @(
        'resolve host=Redirector.Example.Test. result=127.0.0.1'
        'connect addr=127.0.0.1 port=42230 proto=tcp action=ALLOW'
        'connect addr=127.0.0.1 port=42230 proto=tcp action=ALLOW'
        'connect addr=::1 port=9 proto=udp action=ALLOW'
        'connect addr=::ffff:127.0.0.1 port=9 proto=udp action=ALLOW'
        'resolve host=127.0.0.1 result=localhost'
        'resolve host=blocked.invalid result=FAIL'
    )
}

AfterAll {
    if (Test-Path $script:work) { Remove-Item -Recurse -Force $script:work }
}

Describe 'net-report.ps1' {
    It 'passes a log with only loopback destinations and listed names' {
        $r = Invoke-Report $clean
        $r.Code | Should -Be 0 -Because $r.Text
        $r.Text | Should -Match 'net-report: OK'
        $r.Text | Should -Not -MatchExactly '(?m)^(WARN|FAIL)\s'
    }

    It 'lists hosts, addresses, ports, actions and counts' {
        $r = Invoke-Report $clean
        $r.Text | Should -Match 'Redirector\.Example\.Test\.?\s+127\.0\.0\.1\s+42230\s+tcp\s+ALLOW\s+2'
        $r.Text | Should -Match 'blocked\.invalid\s+FAIL\s+1'
    }

    It 'fails on a denied public address and names it' {
        $r = Invoke-Report ($clean + 'connect addr=203.0.113.5 port=443 proto=tcp action=DENY')
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'FAIL\s+.*203\.0\.113\.5.*443'
    }

    It 'only warns about it with -AllowDenied' {
        $r = Invoke-Report ($clean + 'connect addr=203.0.113.5 port=443 proto=tcp action=DENY') -AllowDenied
        $r.Code | Should -Be 0 -Because $r.Text
        $r.Text | Should -Match 'WARN\s+.*203\.0\.113\.5'
        $r.Text | Should -Match '1 warning'
    }

    It 'fails on an unlisted name that did not resolve, and only warns with -AllowDenied' {
        $line = 'resolve host=telemetry.invalid result=FAIL'
        $r = Invoke-Report ($clean + $line)
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'FAIL\s+.*telemetry\.invalid'
        (Invoke-Report ($clean + $line) -AllowDenied).Code | Should -Be 0
    }

    It 'warns or fails for <line>' -ForEach @(
        @{ line = 'connect addr=? port=0 proto=udp action=DENY' }
        @{ line = 'connect addr=0.0.0.0 port=80 proto=tcp action=DENY' }
        @{ line = 'connect addr=127.0.0.1 port=80 proto=tcp action=DENY' }
        @{ line = 'resolve host=lan.invalid result=192.0.2.20' }
        @{ line = 'resolve host=203.0.113.5 result=203.0.113.5' }
        @{ line = 'resolve host=203.0.113.5 result=FAIL' }
    ) {
        (Invoke-Report ($clean + $line)).Code | Should -Be 1
        (Invoke-Report ($clean + $line) -AllowDenied).Code | Should -Be 0
    }

    # Something left this PC, or the report cannot tell: -AllowDenied changes nothing.
    It 'always fails for <line>' -ForEach @(
        @{ line = 'connect addr=203.0.113.5 port=443 proto=tcp action=ALLOW' }
        @{ line = 'connect addr=192.168.1.20 port=9 proto=udp action=ALLOW' }
        @{ line = 'resolve host=signin.invalid result=203.0.113.9' }
        @{ line = 'resolve host=203.0.113.5 result=host.invalid' }
        @{ line = 'connect addr=127.0.0.1 port=80' }
        @{ line = 'blocked path=something' }
    ) {
        $r = Invoke-Report ($clean + $line) -AllowDenied
        $r.Code | Should -Be 1 -Because $r.Text
    }

    # REQ-111 as amended: the game's router search, refused, is the one accepted attempt.
    It 'passes the refused router discovery packet and still shows it' {
        $line = 'connect addr=239.255.255.250 port=1900 proto=udp action=DENY'
        foreach ($allow in $false, $true) {
            $r = Invoke-Report ($clean + $line) -AllowDenied:$allow
            $r.Code | Should -Be 0 -Because $r.Text
            $r.Text | Should -MatchExactly '(?m)^KNOWN\s+.*239\.255\.255\.250 port 1900 \(udp\)'
            $r.Text | Should -Not -MatchExactly '(?m)^(WARN|FAIL)\s'
            $r.Text | Should -Match 'net-report: OK'
        }
    }

    It 'still fails for another attempt beside the accepted one: <line>' -ForEach @(
        @{ line = 'connect addr=239.255.255.250 port=1901 proto=udp action=DENY' }
        @{ line = 'connect addr=239.255.255.250 port=1900 proto=tcp action=DENY' }
        @{ line = 'connect addr=239.255.255.251 port=1900 proto=udp action=DENY' }
        @{ line = 'connect addr=203.0.113.5 port=1900 proto=udp action=DENY' }
    ) {
        $r = Invoke-Report ($clean + 'connect addr=239.255.255.250 port=1900 proto=udp action=DENY' + $line)
        $r.Code | Should -Be 1 -Because $r.Text
    }

    It 'always fails when the router discovery packet was allowed out' {
        $r = Invoke-Report ($clean + 'connect addr=239.255.255.250 port=1900 proto=udp action=ALLOW') -AllowDenied
        $r.Code | Should -Be 1 -Because $r.Text
    }

    It 'passes the names the project settings list as unreachable, through the emulator settings' {
        $repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
        . (Join-Path $repo 'scripts\lib\EmulatorConfig.ps1')
        $emulator = Join-Path $work 'emulator.json'
        Set-Content -LiteralPath $emulator '{}'
        Set-HutEmulatorNetwork $emulator -On -Redirects @(Read-HutRedirects (Join-Path $repo 'config\hut.jsonc'))
        $names = 'collector.errors.ea.com', 'gcs.ea.com', 'freeform-river.data.ea.com'
        Invoke-Report ($names | ForEach-Object { "resolve host=$_ result=FAIL" }) | Out-Null
        $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $report -Log $log -Config $emulator
        $LASTEXITCODE | Should -Be 0 -Because ($out -join "`n")
        $table = @(Read-HutRedirects (Join-Path $repo 'config\hut.jsonc'))
        foreach ($name in $names) { ($table | Where-Object { $_.host -eq $name }).address | Should -BeExactly '' }
    }

    It 'says "no data" with its own exit code for a log without [HutNet] lines' {
        $r = Invoke-Report @()
        $r.Code | Should -Be 3
        $r.Text | Should -Match 'no data'
    }

    It 'exits 2 when the log is missing' {
        & powershell -NoProfile -ExecutionPolicy Bypass -File $report -Log (Join-Path $work 'none.txt') -Config $config | Out-Null
        $LASTEXITCODE | Should -Be 2
    }

    It 'exits 2 when the settings cannot be read' {
        $bad = Join-Path $work 'bad.json'
        Set-Content -LiteralPath $bad 'not json'
        Invoke-Report $clean | Out-Null
        & powershell -NoProfile -ExecutionPolicy Bypass -File $report -Log $log -Config $bad | Out-Null
        $LASTEXITCODE | Should -Be 2
    }

    It 'treats every name as unlisted when there are no settings' {
        Invoke-Report 'resolve host=blocked.invalid result=FAIL' | Out-Null
        & powershell -NoProfile -ExecutionPolicy Bypass -File $report -Log $log -Config (Join-Path $work 'none.json') | Out-Null
        $LASTEXITCODE | Should -Be 1
    }
}
