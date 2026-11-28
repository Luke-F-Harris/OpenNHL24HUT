<#
  <Root>\state\applied.json: every system change start.ps1 makes, written before the
  change is made, so stop.ps1 can undo it even after a crash (REQ-141). Dot-source this
  file. Windows PowerShell 5.1 compatible.
#>

function Get-AppliedPath([string]$Root) {
    return Join-Path $Root 'state\applied.json'
}

# The recorded changes; none when there is no record. Throws when it cannot be read.
function Read-Applied([string]$Root) {
    $path = Get-AppliedPath $Root
    if (-not (Test-Path -LiteralPath $path)) { return }
    $record = Get-Content -Raw -LiteralPath $path | ConvertFrom-Json
    if ($null -eq $record.changes) { throw "$path holds no list of changes" }
    $record.changes
}

# Written beside the record and then moved over it, so a crash cannot leave half a file.
function Write-Applied([string]$Root, [object[]]$Changes) {
    $path = Get-AppliedPath $Root
    New-Item -ItemType Directory -Force (Split-Path -Parent $path) | Out-Null
    ConvertTo-Json -InputObject @{ changes = @($Changes) } -Depth 4 |
        Out-File -LiteralPath "$path.new" -Encoding utf8
    Move-Item -LiteralPath "$path.new" -Destination $path -Force
}
