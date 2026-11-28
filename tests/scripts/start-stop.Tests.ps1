<#
  Pester 5 tests for scripts\start.ps1, stop.ps1 and the firewall part of status.ps1,
  and for the elevated step scripts\lib\Set-FirewallRules.ps1.

  No test changes the PC's firewall: the scripts get a stand-in that keeps its rules in
  a file, and the elevated step runs with the firewall cmdlets mocked. Data lives in a
  temporary folder (with a space in its name) and the server uses a free loopback port.

  Run with: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1 -Path tests\scripts\start-stop.Tests.ps1
#>

BeforeAll {
    $script:scripts = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'scripts'
    $script:work = Join-Path ([IO.Path]::GetTempPath()) ('hut start ' + [Guid]::NewGuid().ToString('N'))
    $script:root = Join-Path $work 'data'
    $script:emu = Join-Path $root 'emu'
    $script:exe = Join-Path $emu 'nhl24.exe'
    $script:applied = Join-Path $root 'state\applied.json'
    $script:backups = Join-Path $root 'backups'
    $script:rules = Join-Path $work 'fake-rules.json'
    $script:calls = Join-Path $work 'fake-calls.txt'
    $script:save = 'user\home\1000\savedata\CUSA37933\Profile0\DATA'

    New-Item -ItemType Directory -Force (Join-Path $work 'config'), (Split-Path (Join-Path $emu $save)) | Out-Null
    # A real program under the emulator's name, so a "game still running" can be staged.
    Copy-Item "$env:SystemRoot\System32\PING.EXE" $exe
    Set-Content -LiteralPath (Join-Path $emu $save) 'club'
    Set-Content -LiteralPath (Join-Path $emu 'user\config.json') '{}'
    New-Item -ItemType Directory (Join-Path $emu 'user\shader') | Out-Null
    Set-Content -LiteralPath (Join-Path $emu 'user\shader\big.cache') 'not a save'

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
function Get-HutDisabledFirewallProfiles { if ($env:HUT_FAKE_PROFILE_OFF) { 'Private' } }
function Set-HutFirewall([string]$Action, [string]$Program, [string]$Log) {
    Add-Content -LiteralPath $fakeCalls $Action
    if ($env:HUT_FAKE_DECLINE) { throw 'the Windows permission prompt was declined' }
    if ($Action -eq 'Add') {
        # Written before the rules, as a record must be.
        if (-not (Test-Path -LiteralPath $env:HUT_FAKE_RECORD)) { throw 'no record yet' }
        $new = @(Get-HutRuleSpecs $Program)
        ConvertTo-Json -InputObject $new -Depth 3 | Set-Content -LiteralPath $fakeRules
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
    $env:HUT_FAKE_RECORD = $applied

    function Invoke-Script([string]$name, [switch]$WithConfig) {
        $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $script:scripts $name),
            '-Root', $script:root, '-FirewallScript', $script:fake)
        if ($WithConfig) { $arguments += '-Config', $script:config }
        $out = & powershell @arguments
        return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
    }
    function Get-FakeRules {
        if (Test-Path $script:rules) { Get-Content -Raw $script:rules | ConvertFrom-Json | ForEach-Object { $_ } }
    }
    function Get-Calls { if (Test-Path $script:calls) { Get-Content $script:calls } }
    function Get-TestProcess([string]$name) {
        @(Get-Process -Name $name -ErrorAction SilentlyContinue |
            Where-Object { $_.Path -and $_.Path.StartsWith($script:root, [StringComparison]::OrdinalIgnoreCase) })
    }
    function Stop-TestProcess([string]$name) {
        Get-TestProcess $name | ForEach-Object { $_.Kill(); $_.WaitForExit(10000) | Out-Null }
    }
}

AfterAll {
    Stop-TestProcess 'Hut.Server'
    Stop-TestProcess 'nhl24'
    Remove-Item Env:HUT_FAKE_RECORD, Env:HUT_FAKE_DECLINE, Env:HUT_FAKE_PROFILE_OFF -ErrorAction SilentlyContinue
    if (Test-Path $script:work) { Remove-Item -Recurse -Force $script:work }
}

Describe 'start.ps1 and stop.ps1, in order' {
    It 'reports nothing applied before anything is started' {
        $r = Invoke-Script 'status.ps1'
        $r.Code | Should -Be 0
        $r.Text | Should -Match 'firewall: nothing applied'
    }

    It 'blocks the emulator both ways, backs up the saves and starts the server' {
        $r = Invoke-Script 'start.ps1' -WithConfig
        $r.Code | Should -Be 0 -Because $r.Text
        $made = @(Get-FakeRules)
        $made.Name | Should -Be 'OpenNHL24HUT-block', 'OpenNHL24HUT-block-in'
        $made.Direction | Should -Be 'Outbound', 'Inbound'
        $made | ForEach-Object { $_.Program | Should -Be $script:exe; $_.Action | Should -Be 'Block' }
        (Get-TestProcess 'Hut.Server').Count | Should -Be 1
        Test-Path $applied | Should -BeTrue

        $backup = @(Get-ChildItem $backups -Directory)
        $backup.Count | Should -Be 1
        $backup[0].Name | Should -Match '^\d{8}-\d{6}-\d{3}Z$'
        Get-Content (Join-Path $backup[0].FullName $save) | Should -Be 'club'
        Join-Path $backup[0].FullName 'user\config.json' | Should -Exist
        Join-Path $backup[0].FullName 'user\shader' | Should -Not -Exist
    }

    It 'is listed by status.ps1 as applied' {
        $r = Invoke-Script 'status.ps1'
        $r.Text | Should -Match 'firewall: OpenNHL24HUT-block applied \(outbound\)'
        $r.Text | Should -Match 'firewall: OpenNHL24HUT-block-in applied \(inbound\)'
    }

    It 'changes the firewall no further when started again, and takes a new backup' {
        $r = Invoke-Script 'start.ps1' -WithConfig
        $r.Code | Should -Be 0 -Because $r.Text
        @(Get-Calls) | Should -Be 'Add'
        @(Get-FakeRules).Count | Should -Be 2
        @(Get-ChildItem $backups -Directory).Count | Should -Be 2
    }

    It 'removes the rules and stops the server' {
        $r = Invoke-Script 'stop.ps1'
        $r.Code | Should -Be 0 -Because $r.Text
        @(Get-FakeRules).Count | Should -Be 0
        (Get-TestProcess 'Hut.Server').Count | Should -Be 0
        Test-Path $applied | Should -BeFalse
    }

    It 'succeeds when stopped again, without asking for permission' {
        $before = @(Get-Calls).Count
        (Invoke-Script 'stop.ps1').Code | Should -Be 0
        @(Get-Calls).Count | Should -Be $before
    }

    It 'still removes the rules after the server has died' {
        (Invoke-Script 'start.ps1' -WithConfig).Code | Should -Be 0
        Stop-TestProcess 'Hut.Server'
        $r = Invoke-Script 'stop.ps1'
        $r.Code | Should -Be 0 -Because $r.Text
        @(Get-FakeRules).Count | Should -Be 0
    }
}

Describe 'start.ps1 and stop.ps1, failures' {
    AfterEach {
        Remove-Item Env:HUT_FAKE_DECLINE, Env:HUT_FAKE_PROFILE_OFF -ErrorAction SilentlyContinue
        Stop-TestProcess 'nhl24'
        Invoke-Script 'stop.ps1' | Out-Null
    }

    It 'changes nothing when the saves cannot be backed up' {
        Remove-Item -Recurse -Force $backups
        Set-Content -LiteralPath $backups 'a file where the folder belongs'
        try {
            $before = @(Get-Calls).Count
            $r = Invoke-Script 'start.ps1' -WithConfig
            $r.Code | Should -Be 1
            $r.Text | Should -Match 'FAILED'
            @(Get-Calls).Count | Should -Be $before
            (Get-TestProcess 'Hut.Server').Count | Should -Be 0
        } finally {
            Remove-Item -LiteralPath $backups
        }
    }

    It 'does not start the server when the permission prompt is declined' {
        $env:HUT_FAKE_DECLINE = '1'
        $r = Invoke-Script 'start.ps1' -WithConfig
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'declined'
        (Get-TestProcess 'Hut.Server').Count | Should -Be 0
    }

    It 'refuses to start when a firewall profile is switched off' {
        $env:HUT_FAKE_PROFILE_OFF = '1'
        $r = Invoke-Script 'start.ps1' -WithConfig
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'Private'
        @(Get-FakeRules).Count | Should -Be 0
    }

    It 'replaces a rule that no longer matches' {
        (Invoke-Script 'start.ps1' -WithConfig).Code | Should -Be 0
        $changed = @(Get-FakeRules)
        $changed[1].Enabled = $false
        ConvertTo-Json -InputObject $changed -Depth 3 | Set-Content $rules
        $r = Invoke-Script 'status.ps1'
        $r.Text | Should -Match 'OpenNHL24HUT-block-in present but WRONG'
        (Invoke-Script 'start.ps1' -WithConfig).Code | Should -Be 0
        @(Get-FakeRules)[1].Enabled | Should -BeTrue
    }

    It 'keeps the rules while the game is still running' {
        (Invoke-Script 'start.ps1' -WithConfig).Code | Should -Be 0
        Start-Process -FilePath $exe -ArgumentList '-n', '60', '127.0.0.1' -WindowStyle Hidden
        $r = Invoke-Script 'stop.ps1'
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'close the game'
        @(Get-FakeRules).Count | Should -Be 2
        Test-Path $applied | Should -BeTrue
    }

    It 'keeps the record when the rules cannot be removed' {
        (Invoke-Script 'start.ps1' -WithConfig).Code | Should -Be 0
        $env:HUT_FAKE_DECLINE = '1'
        (Invoke-Script 'stop.ps1').Code | Should -Be 1
        Test-Path $applied | Should -BeTrue
        (Invoke-Script 'status.ps1').Text | Should -Match 'applied \(outbound\)'
    }

    It 'reports the rules as applied when there is no record' {
        (Invoke-Script 'start.ps1' -WithConfig).Code | Should -Be 0
        Remove-Item -LiteralPath $applied
        (Invoke-Script 'status.ps1').Text | Should -Match 'OpenNHL24HUT-block applied \(outbound\)'
    }

    It 'removes its rules even when the record is unreadable' {
        (Invoke-Script 'start.ps1' -WithConfig).Code | Should -Be 0
        Set-Content -LiteralPath $applied 'not json'
        $r = Invoke-Script 'stop.ps1'
        $r.Code | Should -Be 0 -Because $r.Text
        @(Get-FakeRules).Count | Should -Be 0
        Test-Path $applied | Should -BeFalse
    }
}

Describe 'Set-FirewallRules.ps1 (the elevated step)' {
    BeforeAll {
        $script:step = Join-Path $script:scripts 'lib\Set-FirewallRules.ps1'
    }
    BeforeEach {
        Mock New-NetFirewallRule { }
        Mock Remove-NetFirewallRule { }
        Mock Get-NetFirewallRule { [pscustomobject]@{ DisplayName = 'OpenNHL24HUT-block' } }
    }

    It 'replaces the two rules with block rules for every address but loopback' {
        & $step -Action Add -Program 'C:\some folder\nhl24.exe'
        Should -Invoke New-NetFirewallRule -Times 2 -Exactly
        foreach ($expected in @(@('OpenNHL24HUT-block', 'Outbound'), @('OpenNHL24HUT-block-in', 'Inbound'))) {
            Should -Invoke New-NetFirewallRule -Times 1 -Exactly -ParameterFilter {
                $DisplayName -eq $expected[0] -and $Direction -eq $expected[1] -and $Action -eq 'Block' -and
                $Program -eq 'C:\some folder\nhl24.exe' -and
                ($RemoteAddress -join ' ') -eq ('0.0.0.0-126.255.255.255 128.0.0.0-255.255.255.255 ' +
                    '::2-ffff:ffff:ffff:ffff:ffff:ffff:ffff:ffff')
            }
        }
        Should -Invoke Remove-NetFirewallRule
    }

    It 'only removes when asked to remove' {
        & $step -Action Remove
        Should -Invoke Remove-NetFirewallRule
        Should -Invoke New-NetFirewallRule -Times 0
    }
}
