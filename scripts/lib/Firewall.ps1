<#
  The real firewall, as start.ps1, stop.ps1 and status.ps1 use it. Their tests load a
  stand-in with the same three functions instead. Dot-source after FirewallSpec.ps1.
  Windows PowerShell 5.1 compatible.
#>

# The project's rules that exist now. Reading needs no administrator rights.
function Get-HutFirewallRules {
    foreach ($name in $HutRuleNames) {
        try {
            $rules = @(Get-NetFirewallRule -DisplayName $name -ErrorAction Stop)
        } catch {
            if ($_.CategoryInfo.Category -ne 'ObjectNotFound') { throw }
            continue
        }
        foreach ($rule in $rules) {
            [pscustomobject]@{
                Name            = $rule.DisplayName
                Direction       = "$($rule.Direction)"
                Action          = "$($rule.Action)"
                Enabled         = "$($rule.Enabled)" -eq 'True'
                Program         = ($rule | Get-NetFirewallApplicationFilter).Program
                RemoteAddresses = @(($rule | Get-NetFirewallAddressFilter).RemoteAddress)
            }
        }
    }
}

# A rule has no effect on a network whose firewall profile is switched off.
function Get-HutDisabledFirewallProfiles {
    Get-NetFirewallProfile -PolicyStore ActiveStore | Where-Object { "$($_.Enabled)" -ne 'True' } |
        ForEach-Object { $_.Name }
}

# Runs the elevated step: Windows asks for permission unless this window already has it.
function Set-HutFirewall([string]$Action, [string]$Program, [string]$Log) {
    $step = Join-Path $PSScriptRoot 'Set-FirewallRules.ps1'
    $arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$step`" -Action $Action -Log `"$Log`""
    if ($Program) { $arguments += " -Program `"$Program`"" }
    Remove-Item -LiteralPath $Log -ErrorAction SilentlyContinue
    try {
        $process = Start-Process powershell.exe -ArgumentList $arguments -Verb RunAs -WindowStyle Hidden -Wait -PassThru
    } catch {
        throw "administrator permission was not given ($($_.Exception.Message))"
    }
    if ($process.ExitCode -ne 0) {
        $detail = if (Test-Path -LiteralPath $Log) { Get-Content -Raw -LiteralPath $Log } else { 'no details' }
        throw "changing the firewall failed: $detail"
    }
}
