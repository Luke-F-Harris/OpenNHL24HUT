<#
.SYNOPSIS
  Shows whether anything in the installed game folder changed (REQ-100).

.DESCRIPTION
  -Save     writes the relative path, size and last write time of every file under the
            game folder to <repository>\.local\state\game-snapshot.json.
  -Compare  lists files ADDED, REMOVED or CHANGED (size or time) since then.
  Only the folder listing is read: no file under the game folder is opened, and nothing
  there is written. File contents are not checked, so a change that keeps both size and
  time is not seen. Empty folders are not recorded.

  Exit codes: 0 saved or unchanged, 1 differences found, 2 could not run.
  Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\snapshot-game.ps1 -Save

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\snapshot-game.ps1 -Compare
#>
[CmdletBinding()]
param(
    [switch]$Save,
    [switch]$Compare,
    # Folder to watch. Defaults to the installed game (AGENTS.md "Paths").
    [string]$GameRoot = 'C:\Users\lukeh\Saved Games\NHL24-PC-v0.9.2b',
    # Where the listing is kept.
    [string]$SnapshotPath
)

$ErrorActionPreference = 'Stop'

function Stop-Snapshot([string]$message) {
    Write-Output "snapshot-game: ERROR  $message"
    exit 2
}

if ($Save.IsPresent -eq $Compare.IsPresent) { Stop-Snapshot 'give exactly one of -Save and -Compare' }

try {
    if (-not $SnapshotPath) {
        $SnapshotPath = Join-Path (Split-Path -Parent $PSScriptRoot) '.local\state\game-snapshot.json'
    }
    $SnapshotPath = [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($SnapshotPath))

    if (-not (Test-Path -LiteralPath $GameRoot -PathType Container)) { Stop-Snapshot "game folder not found: $GameRoot" }
    $root = (Get-Item -LiteralPath $GameRoot -Force).FullName.TrimEnd('\')
    if ($SnapshotPath.StartsWith("$root\", [StringComparison]::OrdinalIgnoreCase)) {
        Stop-Snapshot 'the snapshot must not be stored inside the game folder'
    }

    # Any folder that cannot be listed stops the script: a partial listing proves nothing.
    $files = @(Get-ChildItem -LiteralPath $root -Recurse -File -Force | ForEach-Object {
            [pscustomobject]@{
                path       = $_.FullName.Substring($root.Length + 1)
                size       = $_.Length
                writeTicks = $_.LastWriteTimeUtc.Ticks
            }
        })

    if ($Save) {
        New-Item -ItemType Directory -Force (Split-Path -Parent $SnapshotPath) | Out-Null
        @{ root = $root; files = $files } | ConvertTo-Json -Depth 3 -Compress |
            Out-File -LiteralPath $SnapshotPath -Encoding utf8
        Write-Output "snapshot-game: saved $($files.Count) files to $SnapshotPath"
        exit 0
    }

    if (-not (Test-Path -LiteralPath $SnapshotPath)) { Stop-Snapshot 'no saved snapshot; run -Save first' }
    $saved = Get-Content -Raw -LiteralPath $SnapshotPath -Encoding UTF8 | ConvertFrom-Json
    if ($saved.root -ne $root) { Stop-Snapshot "the snapshot is of $($saved.root), not $root" }

    # PowerShell hashtables ignore letter case, as Windows file names do.
    $old = @{}
    foreach ($file in $saved.files) { $old[$file.path] = $file }

    $differences = New-Object System.Collections.Generic.List[string]
    foreach ($file in $files) {
        $before = $old[$file.path]
        if (-not $before) {
            $differences.Add("ADDED    $($file.path)")
        } elseif ($before.size -ne $file.size -or $before.writeTicks -ne $file.writeTicks) {
            $differences.Add("CHANGED  $($file.path)")
        }
        $old.Remove($file.path)
    }
    foreach ($path in ($old.Keys | Sort-Object)) { $differences.Add("REMOVED  $path") }
} catch {
    Stop-Snapshot $_.Exception.Message
}

if ($differences.Count -gt 0) {
    $differences | Write-Output
    Write-Output "snapshot-game: $($differences.Count) difference(s) in $root"
    exit 1
}

Write-Output "snapshot-game: unchanged ($($files.Count) files)"
exit 0
