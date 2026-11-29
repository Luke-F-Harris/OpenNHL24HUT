<#
  Shared by start-server.ps1, stop-server.ps1 and status.ps1: where the server's
  state is recorded and how to tell whether it is running. Dot-source this file.
  Windows PowerShell 5.1 compatible.
#>

function Get-ServerStatePath([string]$Root) {
    return Join-Path $Root 'state\server.json'
}

# Removes the key the server stored for its TLS certificate (its log names it). A server
# that stops by itself removes it; one that is ended outright cannot.
function Remove-ServerTlsKey([string]$Name) {
    if ($Name -notlike 'OpenNHL24HUT-tls-*') { return }
    if ([Security.Cryptography.CngKey]::Exists($Name)) { [Security.Cryptography.CngKey]::Open($Name).Delete() }
}

# Returns the recorded state and its live process, or $null when the server is not
# running. A process counts only if its number AND start time match the record, so a
# program that later gets the same number is never mistaken for the server.
function Get-RunningServer([string]$Root) {
    $path = Get-ServerStatePath $Root
    if (-not (Test-Path -LiteralPath $path)) { return $null }
    try {
        $state = Get-Content -Raw -LiteralPath $path | ConvertFrom-Json
        $process = Get-Process -Id $state.pid -ErrorAction Stop
        if ($process.StartTime.ToUniversalTime().Ticks -ne $state.startTicks) { return $null }
    } catch {
        return $null
    }
    return @{ State = $state; Process = $process }
}
