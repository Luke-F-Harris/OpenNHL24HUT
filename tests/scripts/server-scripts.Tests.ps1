<#
  Pester 5 tests for scripts\start-server.ps1, stop-server.ps1 and status.ps1.

  Everything happens in a temporary data folder (with a space in its name) and on a
  free loopback port, so a server you have running yourself is not touched.

  Run with: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1 -Path tests\scripts\server-scripts.Tests.ps1
#>

BeforeAll {
    $script:scripts = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'scripts'
    $script:work = Join-Path ([IO.Path]::GetTempPath()) ('hut server ' + [Guid]::NewGuid().ToString('N'))
    $script:root = Join-Path $work 'data'
    $script:state = Join-Path $root 'state\server.json'
    New-Item -ItemType Directory -Force (Join-Path $work 'config') | Out-Null

    function Get-FreePort {
        $l = New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback, 0)
        $l.Start()
        $port = $l.LocalEndpoint.Port
        $l.Stop()
        return $port
    }

    function Write-Config([string]$name, [string]$bind, [int]$port) {
        $path = Join-Path $script:work "config\$name.jsonc"
        $json = '{ "server": { "bind_address": "' + $bind + '", "listeners": [ { "name": "test", "port": ' + $port +
            ' } ] }, "paths": { "local_root": "data" } }'
        [IO.File]::WriteAllText($path, $json)
        return $path
    }

    function Invoke-Script([string]$name, [string]$config) {
        $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $script:scripts $name), '-Root', $script:root)
        if ($config) { $arguments += '-Config', $config }
        $out = & powershell @arguments
        return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
    }

    # Server processes started from this test's data folder.
    function Get-TestServer {
        @(Get-Process -Name 'Hut.Server' -ErrorAction SilentlyContinue |
            Where-Object { $_.Path -and $_.Path.StartsWith($script:root, [StringComparison]::OrdinalIgnoreCase) })
    }

    function Get-LogLines {
        @(Get-ChildItem (Join-Path $script:root 'logs\protocol') -Filter *.jsonl -ErrorAction SilentlyContinue |
            ForEach-Object { Get-Content -LiteralPath $_.FullName }).Count
    }

    $script:port = Get-FreePort
    $script:config = Write-Config 'good' '127.0.0.1' $port
}

AfterAll {
    Get-TestServer | Stop-Process -Force
    Get-TestServer | ForEach-Object { $_.WaitForExit(10000) | Out-Null }
    if (Test-Path $script:work) { Remove-Item -Recurse -Force $script:work }
}

Describe 'server scripts, in order' {
    It 'reports stopped before anything is started' {
        $r = Invoke-Script 'status.ps1'
        $r.Code | Should -Be 0
        $r.Text | Should -Match 'server: stopped'
    }

    It 'starts the server and reports it running with its port' {
        $r = Invoke-Script 'start-server.ps1' $config
        $r.Code | Should -Be 0 -Because $r.Text
        (Get-TestServer).Count | Should -Be 1
        (Get-Content -Raw $state | ConvertFrom-Json).pid | Should -Be (Get-TestServer)[0].Id
        $status = Invoke-Script 'status.ps1'
        $status.Text | Should -Match 'server: running'
        $status.Text | Should -Match "test\s+127\.0\.0\.1:$port"
    }

    It 'answers on the port and logs the connection' {
        $before = Get-LogLines
        $client = New-Object Net.Sockets.TcpClient
        $client.Connect('127.0.0.1', $port)
        $client.Close()
        $deadline = (Get-Date).AddSeconds(10)
        while ((Get-LogLines) -le $before -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 100 }
        Get-LogLines | Should -BeGreaterThan $before
    }

    It 'does not start a second process when started again' {
        $first = (Get-TestServer)[0].Id
        $r = Invoke-Script 'start-server.ps1' $config
        $r.Code | Should -Be 0 -Because $r.Text
        $r.Text | Should -Match 'already running'
        (Get-TestServer).Id | Should -Be $first
    }

    It 'stops the server and reports it stopped' {
        $r = Invoke-Script 'stop-server.ps1'
        $r.Code | Should -Be 0 -Because $r.Text
        (Get-TestServer).Count | Should -Be 0
        $state | Should -Not -Exist
        (Invoke-Script 'status.ps1').Text | Should -Match 'server: stopped'
    }

    It 'succeeds when stopping a server that is not running' {
        (Invoke-Script 'stop-server.ps1').Code | Should -Be 0
    }
}

Describe 'server scripts, failures' {
    It 'never stops another program that has taken over the recorded process number' {
        New-Item -ItemType Directory -Force (Split-Path $state) | Out-Null
        [IO.File]::WriteAllText($state, "{ `"pid`": $PID, `"startTicks`": 1 }")
        (Invoke-Script 'status.ps1').Text | Should -Match 'server: stopped'
        (Invoke-Script 'stop-server.ps1').Code | Should -Be 0
        Get-Process -Id $PID | Should -Not -BeNullOrEmpty
        $state | Should -Not -Exist
    }

    It 'recovers from an unreadable state file' {
        New-Item -ItemType Directory -Force (Split-Path $state) | Out-Null
        [IO.File]::WriteAllText($state, 'not json')
        (Invoke-Script 'stop-server.ps1').Code | Should -Be 0
        $state | Should -Not -Exist
    }

    It 'fails and leaves nothing behind for a non-loopback configuration' {
        $r = Invoke-Script 'start-server.ps1' (Write-Config 'open' '0.0.0.0' (Get-FreePort))
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'REQ-110'
        (Get-TestServer).Count | Should -Be 0
        $state | Should -Not -Exist
    }

    It 'fails and names the port when it is already in use' {
        $other = New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback, 0)
        $other.Start()
        try {
            $taken = $other.LocalEndpoint.Port
            $r = Invoke-Script 'start-server.ps1' (Write-Config 'taken' '127.0.0.1' $taken)
            $r.Code | Should -Be 1
            $r.Text | Should -Match "port $taken"
            (Get-TestServer).Count | Should -Be 0
            $state | Should -Not -Exist
        } finally {
            $other.Stop()
        }
    }
}
