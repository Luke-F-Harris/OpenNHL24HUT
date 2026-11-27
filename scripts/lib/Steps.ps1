<#
  Step runner shared by scripts that run several checks in a row (ci.ps1).
  Dot-source this file, then call Invoke-Steps. Windows PowerShell 5.1 compatible.
#>

# Runs each step in order and stops at the first one that fails. A step is a
# hashtable with Name (text) and Command (script block); it fails when its last
# program ends with a non-zero exit code or when it throws. Prints "PASS  <name>" or
# "FAIL  <name>  (<reason>)" and returns 0 when every step passed, otherwise 1.
function Invoke-Steps {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][object[]]$Steps
    )
    foreach ($step in $Steps) {
        # Cleared first, so a step that runs no program is not judged by an older code.
        $global:LASTEXITCODE = 0
        $problem = $null
        try { & $step.Command | Out-Host } catch { $problem = $_.Exception.Message }
        if (-not $problem -and $LASTEXITCODE -ne 0) { $problem = "exit code $LASTEXITCODE" }
        if ($problem) {
            Write-Host "FAIL  $($step.Name)  ($problem)"
            return 1
        }
        Write-Host "PASS  $($step.Name)"
    }
    return 0
}
