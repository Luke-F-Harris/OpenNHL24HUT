<#
.SYNOPSIS
  Lists everywhere the game tried to connect in the last session, from the [HutNet] lines
  of the emulator log, and fails if anything was not this PC (REQ-111). Changes nothing.

.DESCRIPTION
  Prints each name lookup and each destination with a count. The counts can be low: the
  emulator logs a send once per destination and may skip repeated lines.

  A problem is a destination that is not loopback, a refused destination, or a name that
  is not in the emulator's redirect table (hut_redirects in its settings) and did not
  resolve. One refused destination is accepted and shown as KNOWN: the game's router
  search, UDP to 239.255.255.250 port 1900 (REQ-111, amended). -AllowDenied turns these into warnings, for exploration runs. Some problems
  stay failures even then, because something left this PC or the report cannot tell: an
  allowed destination that is not loopback, an unlisted name or a reverse lookup that got
  an outside answer, and a [HutNet] line the report does not understand.

  Exit codes: 0 nothing wrong (or only warnings), 1 problems, 2 the log or settings could
  not be read, 3 no data (no [HutNet] lines at all). Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\net-report.ps1
#>
[CmdletBinding()]
param(
    # The emulator log. Defaults to .local\emu\user\log\shad_log.txt in the repository.
    [string]$Log,
    # The emulator's settings, for the redirect table. Defaults to .local\emu\user\config.json.
    [string]$Config,
    [switch]$AllowDenied
)

$ErrorActionPreference = 'Stop'
$user = Join-Path (Split-Path -Parent $PSScriptRoot) '.local\emu\user'
if (-not $Log) { $Log = Join-Path $user 'log\shad_log.txt' }
if (-not $Config) { $Config = Join-Path $user 'config.json' }

# $null when the text is not an IP address written in full.
function Get-Address([string]$Text) {
    $parsed = $null
    if (($Text -match '^\d{1,3}(\.\d{1,3}){3}$' -or $Text.Contains(':')) -and
        [Net.IPAddress]::TryParse($Text, [ref]$parsed)) { return $parsed }
    return $null
}

# 127.0.0.0/8, ::1, or an IPv4 loopback address mapped into IPv6 (as the emulator decides).
function Test-Loopback([string]$Text) {
    $address = Get-Address $Text
    if (-not $address) { return $false }
    $bytes = $address.GetAddressBytes()
    if ($bytes.Length -eq 4) { return $bytes[0] -eq 127 }
    $head = ($bytes[0..9] | Measure-Object -Sum).Sum
    if ($head -ne 0) { return $false }
    if ($bytes[10] -eq 255 -and $bytes[11] -eq 255) { return $bytes[12] -eq 127 }
    return (($bytes[10..14] | Measure-Object -Sum).Sum -eq 0) -and $bytes[15] -eq 1
}

# As the emulator matches: case and a trailing dot ignored, a leading * is any beginning.
function Test-Listed([string]$Name, $Table) {
    $name = $Name -replace '\.$'
    foreach ($entry in $Table) {
        $pattern = "$($entry.host)" -replace '\.$'
        if ($pattern.StartsWith('*')) {
            if ($name.EndsWith($pattern.Substring(1), [StringComparison]::OrdinalIgnoreCase)) { return $true }
        } elseif ($pattern -and $name -eq $pattern) {
            return $true
        }
    }
    return $false
}

try {
    if (-not (Test-Path -LiteralPath $Log)) { throw "no log at $Log" }
    $found = @(Select-String -LiteralPath $Log -SimpleMatch '[HutNet] ' -Encoding UTF8)
    $table = @()
    if (Test-Path -LiteralPath $Config) {
        $table = @((Get-Content -Raw -LiteralPath $Config -Encoding UTF8 | ConvertFrom-Json).Network.hut_redirects |
            Where-Object { $_ })
    }
} catch {
    Write-Output "net-report: ERROR  $($_.Exception.Message)"
    exit 2
}

Write-Output "net-report: $Log"
if (-not $found) {
    Write-Output 'net-report: no data  the log has no [HutNet] lines, so nothing is known about this session'
    exit 3
}

$lookups = New-Object Collections.Generic.List[object]
$connections = New-Object Collections.Generic.List[object]
$failures = New-Object Collections.Generic.List[string]
$warnings = New-Object Collections.Generic.List[string]
$known = New-Object Collections.Generic.List[string]
function Add-Problem([string]$Text, [switch]$Always) {
    # Not "$list = if ...": that would copy the list instead of naming it.
    $list = $failures
    if ($AllowDenied -and -not $Always) { $list = $warnings }
    if (-not $list.Contains($Text)) { $list.Add($Text) }
}

foreach ($match in $found) {
    $text = $match.Line.Substring($match.Line.IndexOf('[HutNet] ') + 9).TrimEnd()
    if ($text -cmatch '^resolve host=(\S+) result=(\S+)$') {
        $name = $Matches[1]
        $result = $Matches[2]
        $lookups.Add([pscustomobject]@{ Host = $name; Result = $result })
        $answers = @($result -split ',')
        $allLoopback = -not @($answers | Where-Object { -not (Test-Loopback $_) })
        $plain = $name -replace '\.$'
        if (Get-Address $plain) {
            # An address looked up as it stands, or a reverse lookup (address to name).
            if (Test-Loopback $plain) { continue }
            if ($result -ceq 'FAIL' -or (Get-Address $answers[0])) {
                Add-Problem "lookup of $name ($result): not this PC"
            } else {
                Add-Problem "reverse lookup of $name answered $result, so a query left this PC" -Always
            }
        } elseif ($result -ceq 'FAIL') {
            if (-not (Test-Listed $name $table)) { Add-Problem "name $name is not in the redirect table and did not resolve" }
        } elseif (-not $allLoopback) {
            if (Test-Listed $name $table) {
                Add-Problem "name $name is redirected to $result, which is not this PC"
            } else {
                Add-Problem "name $name was looked up outside this PC and got $result" -Always
            }
        }
    } elseif ($text -cmatch '^connect addr=(\S+) port=(\d+) proto=(tcp|udp) action=(ALLOW|DENY)$') {
        $to = [pscustomobject]@{ Address = $Matches[1]; Port = $Matches[2]; Protocol = $Matches[3]; Action = $Matches[4] }
        $connections.Add($to)
        $where = "$($to.Address) port $($to.Port) ($($to.Protocol))"
        $local = Test-Loopback $to.Address
        if ($to.Action -ceq 'ALLOW') {
            if (-not $local) { Add-Problem "connection to $where was ALLOWED and is not this PC" -Always }
        } elseif ($to.Address -ceq '239.255.255.250' -and $to.Port -ceq '1900' -and $to.Protocol -ceq 'udp') {
            # The owner accepted exactly this refused attempt (2026-11-28). Not a setting,
            # so that no configuration can widen it.
            $note = "connection to $where was refused: the game's router search, accepted"
            if (-not $known.Contains($note)) { $known.Add($note) }
        } elseif ($local) {
            Add-Problem "connection to $where was refused although it is this PC"
        } else {
            Add-Problem "connection to $where was refused: not this PC"
        }
    } else {
        Add-Problem "a [HutNet] line was not understood: $text" -Always
    }
}

function Write-Table($Rows) { ($Rows | Format-Table -AutoSize | Out-String -Width 4096).TrimEnd() }

if ($lookups.Count) {
    Write-Output '', 'Name lookups:'
    Write-Table ($lookups | Group-Object Host, Result | ForEach-Object {
            [pscustomobject]@{ Host = $_.Group[0].Host; Result = $_.Group[0].Result; Count = $_.Count }
        })
}
if ($connections.Count) {
    Write-Output '', 'Destinations:'
    Write-Table ($connections | Group-Object Address, Port, Protocol, Action | ForEach-Object {
            $to = $_.Group[0]
            $names = $lookups | Where-Object { @($_.Result -split ',') -contains $to.Address } |
                ForEach-Object { $_.Host } | Sort-Object -Unique
            [pscustomobject]@{ Host = $names -join ','; Address = $to.Address; Port = $to.Port
                Protocol = $to.Protocol; Action = $to.Action; Count = $_.Count }
        })
}

Write-Output ''
foreach ($note in $known) { Write-Output "KNOWN $note" }
foreach ($warning in $warnings) { Write-Output "WARN  $warning" }
foreach ($failure in $failures) { Write-Output "FAIL  $failure" }
if ($failures.Count) {
    Write-Output "net-report: FAILED  $($failures.Count) problem(s)"
    exit 1
}
if ($warnings.Count) {
    Write-Output "net-report: OK with $($warnings.Count) warning(s)"
    exit 0
}
Write-Output 'net-report: OK  everything stayed on this PC'
exit 0
