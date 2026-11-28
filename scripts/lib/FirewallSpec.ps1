<#
  What the project's two firewall rules must look like (design 3.2, ADR-0004). Shared by
  start.ps1, stop.ps1, status.ps1 and the elevated step. Dot-source this file.
  Windows PowerShell 5.1 compatible.
#>

$HutRuleNames = 'OpenNHL24HUT-block', 'OpenNHL24HUT-block-in'

# Every IPv4 and IPv6 address except loopback (127.0.0.0/8 and ::1).
$HutRemoteAddresses = '0.0.0.0-126.255.255.255', '128.0.0.0-255.255.255.255',
    '::2-ffff:ffff:ffff:ffff:ffff:ffff:ffff:ffff'

function Get-HutRuleSpecs([string]$Program) {
    $directions = 'Outbound', 'Inbound'
    foreach ($i in 0, 1) {
        [pscustomobject]@{
            Name            = $HutRuleNames[$i]
            Direction       = $directions[$i]
            Action          = 'Block'
            Enabled         = $true
            Program         = $Program
            RemoteAddresses = $HutRemoteAddresses
        }
    }
}

# True when exactly one of $Rules has the wanted name and it is as wanted.
function Test-HutRule($Rules, $Wanted) {
    $found = @($Rules | Where-Object { $_.Name -eq $Wanted.Name })
    if ($found.Count -ne 1) { return $false }
    $rule = $found[0]
    return $rule.Direction -eq $Wanted.Direction -and $rule.Action -eq $Wanted.Action -and
        [bool]$rule.Enabled -and $rule.Program -eq $Wanted.Program -and
        (@($rule.RemoteAddresses | Sort-Object) -join ' ') -eq (@($Wanted.RemoteAddresses | Sort-Object) -join ' ')
}
