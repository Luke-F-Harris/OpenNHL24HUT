<#
  Pester 5 tests for scripts\snapshot-game.ps1. They use a temporary folder in place
  of the installed game.

  Run with: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1 -Path tests\scripts\snapshot-game.Tests.ps1
#>

BeforeAll {
    $script:tool = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'scripts\snapshot-game.ps1'

    function Invoke-Snapshot([string[]]$arguments, [string]$game = $script:game, [string]$snapshot = $script:snapshot) {
        $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $script:tool @arguments -GameRoot $game -SnapshotPath $snapshot
        return @{ Code = $LASTEXITCODE; Lines = @($out); Text = ($out -join "`n") }
    }

    # Every file and folder with size and time: shows whether anything was touched.
    # Times are asked per item: a folder listing can return a folder's time late.
    function Get-Listing([string]$root) {
        Get-ChildItem -LiteralPath $root -Recurse -Force | Sort-Object FullName |
            ForEach-Object { "$($_.FullName)|$($_.Length)|$([IO.File]::GetLastWriteTimeUtc($_.FullName).Ticks)" }
    }
}

Describe 'snapshot-game.ps1' {
    BeforeEach {
        $script:work = Join-Path ([IO.Path]::GetTempPath()) ('hut snap ' + [Guid]::NewGuid().ToString('N'))
        $script:game = Join-Path $work 'game'
        $script:snapshot = Join-Path $work 'state\game-snapshot.json'
        New-Item -ItemType Directory -Force (Join-Path $game 'sub [1]') | Out-Null
        [IO.File]::WriteAllText((Join-Path $game 'a.txt'), 'alpha')
        [IO.File]::WriteAllText((Join-Path $game 'sub [1]\b.txt'), 'beta')
        [IO.File]::WriteAllText((Join-Path $game 'hidden.txt'), 'gamma')
        (Get-Item -LiteralPath (Join-Path $game 'hidden.txt')).Attributes = 'Hidden'
    }

    AfterEach {
        if (Test-Path -LiteralPath $script:work) { Remove-Item -LiteralPath $script:work -Recurse -Force }
    }

    It 'saves path, size and time of every file, including hidden ones, and no content' {
        (Invoke-Snapshot '-Save').Code | Should -Be 0
        $saved = Get-Content -Raw -LiteralPath $snapshot
        $files = @(($saved | ConvertFrom-Json).files)
        ($files.path | Sort-Object) | Should -Be @('a.txt', 'hidden.txt', 'sub [1]\b.txt')
        ($files | Where-Object path -eq 'a.txt').size | Should -Be 5
        ($files[0].PSObject.Properties.Name | Sort-Object) | Should -Be @('path', 'size', 'writeTicks')
        $saved | Should -Not -Match 'alpha|beta|gamma'
    }

    It 'exits 0 when nothing changed, and never writes under the game folder' {
        $before = Get-Listing $game
        (Invoke-Snapshot '-Save').Code | Should -Be 0
        $r = Invoke-Snapshot '-Compare'
        $r.Code | Should -Be 0 -Because $r.Text
        $r.Text | Should -Match 'unchanged \(3 files\)'
        Get-Listing $game | Should -Be $before
    }

    It 'reports a touched file' {
        Invoke-Snapshot '-Save' | Out-Null
        (Get-Item -LiteralPath (Join-Path $game 'sub [1]\b.txt')).LastWriteTimeUtc = [DateTime]::UtcNow.AddMinutes(5)
        $r = Invoke-Snapshot '-Compare'
        $r.Code | Should -Be 1
        $r.Lines | Should -Contain 'CHANGED  sub [1]\b.txt'
        @($r.Lines -match '^(ADDED|REMOVED|CHANGED)').Count | Should -Be 1
    }

    It 'reports a size change even when the time is put back' {
        Invoke-Snapshot '-Save' | Out-Null
        $file = Get-Item -LiteralPath (Join-Path $game 'a.txt')
        $time = $file.LastWriteTimeUtc
        [IO.File]::AppendAllText($file.FullName, '!')
        [IO.File]::SetLastWriteTimeUtc($file.FullName, $time)
        $r = Invoke-Snapshot '-Compare'
        $r.Code | Should -Be 1
        $r.Lines | Should -Contain 'CHANGED  a.txt'
    }

    It 'reports an added file' {
        Invoke-Snapshot '-Save' | Out-Null
        [IO.File]::WriteAllText((Join-Path $game 'sub [1]\new.txt'), 'x')
        $r = Invoke-Snapshot '-Compare'
        $r.Code | Should -Be 1
        $r.Lines | Should -Contain 'ADDED    sub [1]\new.txt'
    }

    It 'reports a removed file' {
        Invoke-Snapshot '-Save' | Out-Null
        Remove-Item -LiteralPath (Join-Path $game 'a.txt')
        $r = Invoke-Snapshot '-Compare'
        $r.Code | Should -Be 1
        $r.Lines | Should -Contain 'REMOVED  a.txt'
    }

    It 'refuses to put the snapshot inside the game folder' {
        $before = Get-Listing $game
        $r = Invoke-Snapshot '-Save' -snapshot (Join-Path $game 'snapshot.json')
        $r.Code | Should -Be 2
        Get-Listing $game | Should -Be $before
    }

    It 'exits 2 without a saved snapshot' {
        (Invoke-Snapshot '-Compare').Code | Should -Be 2
    }

    It 'exits 2 for a missing game folder' {
        (Invoke-Snapshot '-Save' -game (Join-Path $work 'nowhere')).Code | Should -Be 2
    }

    It 'exits 2 when the snapshot was taken of another folder' {
        Invoke-Snapshot '-Save' | Out-Null
        $other = Join-Path $work 'other'
        New-Item -ItemType Directory $other | Out-Null
        (Invoke-Snapshot '-Compare' -game $other).Code | Should -Be 2
    }

    It 'exits 2 unless exactly one of -Save and -Compare is given' {
        (Invoke-Snapshot @()).Code | Should -Be 2
        (Invoke-Snapshot '-Save', '-Compare').Code | Should -Be 2
    }
}
