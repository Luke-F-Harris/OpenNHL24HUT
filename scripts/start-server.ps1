<#
.SYNOPSIS
  Builds the server and starts it in the background. Changes no system setting.

.DESCRIPTION
  1. If the server is already running, says so and exits 0.
  2. Publishes src\Hut.Server (Release) into <Root>\server, so a running server never
     locks the files the normal build writes. If a listener uses TLS, makes the
     certificate it needs, unless it is there (scripts\make-certs.ps1).
  3. Starts it hidden, records its process number and start time in
     <Root>\state\server.json, and waits until it reports ready and every port
     accepts a connection (these check connections appear in the protocol log).
  Server output goes to <Root>\logs\server\<time>.log.

  Exit codes: 0 running, 1 could not start (nothing is left running or recorded).
  Stop it with scripts\stop-server.ps1. Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\start-server.ps1
#>
[CmdletBinding()]
param(
    # Configuration file. Defaults to config\hut.jsonc.
    [string]$Config,
    # Local data folder. Defaults to .local in the repository.
    [string]$Root,
    [int]$TimeoutSeconds = 30
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not $Config) { $Config = Join-Path $repo 'config\hut.jsonc' }
if (-not $Root) { $Root = Join-Path $repo '.local' }
$Config = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Config)
$Root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root)
. (Join-Path $PSScriptRoot 'lib\Server.ps1')
. (Join-Path $PSScriptRoot 'lib\EmulatorConfig.ps1')

$running = Get-RunningServer $Root
if ($running) {
    Write-Output "start-server: already running (process $($running.State.pid))"
    exit 0
}

$binaries = Join-Path $Root 'server'
Write-Output 'start-server: building...'
# No build servers: they would stay behind and hold this script's output open.
$build = & dotnet publish (Join-Path $repo 'src\Hut.Server\Hut.Server.csproj') -c Release -o $binaries --nologo --disable-build-servers
if ($LASTEXITCODE -ne 0) {
    $build | Write-Output
    Write-Output 'start-server: FAILED  the server did not build'
    exit 1
}

# A file that cannot be read here is left for the server to report.
$tls = $false
try { $tls = [bool]@((Read-HutProjectConfig $Config).server.listeners | Where-Object { $_.tls -eq $true }) } catch { }
if ($tls) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'make-certs.ps1') -Config $Config
    if ($LASTEXITCODE -ne 0) {
        Write-Output 'start-server: FAILED  there is no TLS certificate'
        exit 1
    }
}

$logFolder = Join-Path $Root 'logs\server'
New-Item -ItemType Directory -Force $logFolder, (Join-Path $Root 'state') | Out-Null
$log = Join-Path $logFolder ((Get-Date).ToUniversalTime().ToString('yyyyMMdd-HHmmss-fff') + 'Z.log')
$statePath = Get-ServerStatePath $Root

# No output redirection here: with it, the server would inherit this script's output
# handles and a caller that captures the output would wait until the server ends.
$process = Start-Process -FilePath (Join-Path $binaries 'Hut.Server.exe') -ArgumentList "`"$Config`" --log `"$log`"" `
    -WindowStyle Hidden -PassThru

$ready = $false
$listeners = @()
$tlsKey = $null
try {
    $state = [ordered]@{
        pid        = $process.Id
        startTicks = $process.StartTime.ToUniversalTime().Ticks
        config     = $Config
        log        = $log
        listeners  = @()
    }
    $state | ConvertTo-Json | Out-File -LiteralPath $statePath -Encoding utf8

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while (-not $ready -and -not $process.HasExited -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 200
        $ready = (Test-Path -LiteralPath $log) -and (@(Get-Content -LiteralPath $log) -contains 'Ready.')
    }

    if ($ready) {
        foreach ($line in Get-Content -LiteralPath $log) {
            if ($line -match '^TLS key: (\S+)$') { $tlsKey = $Matches[1] }
            if ($line -match '^Listening: (?<name>.+) on \[?(?<address>[^\]\s]+?)\]?:(?<port>\d+)( \(TLS\))?$') {
                $listeners += [ordered]@{ name = $Matches.name; address = $Matches.address; port = [int]$Matches.port }
            }
        }
        foreach ($listener in $listeners) {
            $address = [Net.IPAddress]::Parse($listener.address)
            $client = New-Object Net.Sockets.TcpClient($address.AddressFamily)
            try { $client.Connect($address, $listener.port) } finally { $client.Close() }
        }
        $state.listeners = $listeners
        if ($tlsKey) { $state.tlsKey = $tlsKey }
        $state | ConvertTo-Json -Depth 3 | Out-File -LiteralPath $statePath -Encoding utf8
    }
} catch {
    $ready = $false
    Write-Output "start-server: $($_.Exception.Message)"
}

if (-not $ready) {
    if (-not $process.HasExited) {
        $process.Kill()
        $process.WaitForExit(10000) | Out-Null
    }
    if (Test-Path -LiteralPath $log) {
        Get-Content -LiteralPath $log | Write-Output
        Get-Content -LiteralPath $log | Where-Object { $_ -match '^TLS key: (\S+)$' } |
            ForEach-Object { Remove-ServerTlsKey $Matches[1] }
    }
    Remove-Item -LiteralPath $statePath -ErrorAction SilentlyContinue
    Write-Output "start-server: FAILED  the server did not become ready (log: $log)"
    exit 1
}

foreach ($listener in $listeners) {
    Write-Output "start-server: listening  $($listener.name)  $($listener.address):$($listener.port)"
}
Write-Output "start-server: OK (process $($process.Id), log $log)"
exit 0
