<#
.SYNOPSIS
  Puts the "OpenNHL24 HUT" shortcut on the desktop. Double-clicking it runs
  scripts\play.ps1. Safe to run again; delete the shortcut to remove it.

.DESCRIPTION
  The shortcut shows the emulator's icon. Run this again if the repository moves.
  Exit codes: 0 created, 1 failed. Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\create-shortcut.ps1
#>
[CmdletBinding()]
param(
    # Where to put the shortcut. Defaults to this user's desktop.
    [string]$Desktop
)

$ErrorActionPreference = 'Stop'
try {
    $repo = Split-Path -Parent $PSScriptRoot
    if (-not $Desktop) { $Desktop = [Environment]::GetFolderPath('Desktop') }
    $path = Join-Path (Resolve-Path -LiteralPath $Desktop).ProviderPath 'OpenNHL24 HUT.lnk'
    $link = (New-Object -ComObject WScript.Shell).CreateShortcut($path)
    $link.TargetPath = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $link.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $PSScriptRoot 'play.ps1')`""
    $link.WorkingDirectory = $repo
    $link.IconLocation = (Join-Path $repo '.local\emu\nhl24.exe') + ',0'
    $link.Description = 'Play NHL 24 with the local HUT server'
    $link.Save()
} catch {
    Write-Output "create-shortcut: FAILED  $($_.Exception.Message)"
    exit 1
}
Write-Output "create-shortcut: OK  $path"
exit 0
