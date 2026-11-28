<#
.SYNOPSIS
  The one step that needs administrator rights: adds or removes the project's two
  firewall rules. start.ps1 and stop.ps1 run it; it is not meant to be run by hand.

.DESCRIPTION
  Both actions first remove any rule with the project's two names, and nothing else.
  Add then creates the outbound and the inbound block rule for -Program. With -Log, an
  error is also written there, because the elevated window closes at once. Exit codes:
  0 done, 1 failed. Compatible with Windows PowerShell 5.1.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Add', 'Remove')][string]$Action,
    [string]$Program,
    [string]$Log
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'FirewallSpec.ps1')

try {
    if ($Action -eq 'Add' -and -not $Program) { throw 'Add needs -Program' }
    foreach ($name in $HutRuleNames) {
        if (Get-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue) {
            Remove-NetFirewallRule -DisplayName $name
        }
    }
    if ($Action -eq 'Add') {
        foreach ($rule in Get-HutRuleSpecs $Program) {
            New-NetFirewallRule -DisplayName $rule.Name -Direction $rule.Direction -Action Block -Enabled True `
                -Profile Any -Program $rule.Program -RemoteAddress $rule.RemoteAddresses `
                -Description 'OpenNHL24HUT: the emulator may only talk to this PC. Removed by scripts\stop.ps1.' |
                Out-Null
        }
    }
} catch {
    if ($Log) { $_.Exception.Message | Out-File -LiteralPath $Log -Encoding utf8 }
    Write-Error $_.Exception.Message -ErrorAction Continue
    exit 1
}
exit 0
