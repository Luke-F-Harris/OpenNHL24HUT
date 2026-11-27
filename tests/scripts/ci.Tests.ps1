<#
  Pester 5 tests for the step runner behind scripts\ci.ps1 (scripts\lib\Steps.ps1)
  and for scripts\install-hooks.ps1.

  ci.ps1 itself is not started here: it runs these tests as one of its steps, so that
  would never end. Its real step list is checked by running it (T-003 verification).

  Run with: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1
#>

BeforeAll {
    $script:scripts = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'scripts'
    . (Join-Path $script:scripts 'lib\Steps.ps1')

    $script:pass = { cmd /c exit 0 }
    $script:fail = { cmd /c exit 3 }

    # Runs the steps and returns the exit code plus the printed lines.
    function Invoke-Captured([object[]]$steps) {
        $code = Invoke-Steps -Steps $steps -InformationVariable printed 6>$null
        return @{ Code = $code; Lines = @($printed | ForEach-Object { "$_" }) }
    }
}

Describe 'Invoke-Steps' {
    It 'prints one PASS line per step, in order, and returns 0' {
        $r = Invoke-Captured @(@{ Name = 'one'; Command = $pass }, @{ Name = 'two'; Command = $pass })
        $r.Code | Should -Be 0
        $r.Lines | Should -Be @('PASS  one', 'PASS  two')
    }

    It 'stops at the first failing step and returns non-zero' {
        $script:ran = @()
        $r = Invoke-Captured @(
            @{ Name = 'one'; Command = { $script:ran += 'one'; cmd /c exit 0 } },
            @{ Name = 'two'; Command = { $script:ran += 'two'; cmd /c exit 3 } },
            @{ Name = 'three'; Command = { $script:ran += 'three'; cmd /c exit 0 } })
        $r.Code | Should -Not -Be 0
        $script:ran | Should -Be @('one', 'two')
        $r.Lines | Should -Be @('PASS  one', 'FAIL  two  (exit code 3)')
    }

    It 'treats a step that throws as failed' {
        $r = Invoke-Captured @(@{ Name = 'boom'; Command = { throw 'broken' } }, @{ Name = 'after'; Command = $pass })
        $r.Code | Should -Not -Be 0
        $r.Lines | Should -Be @('FAIL  boom  (broken)')
    }

    It 'is not fooled by an exit code left over from before the step' {
        cmd /c exit 7
        $r = Invoke-Captured @(@{ Name = 'quiet'; Command = { $null = 1 + 1 } })
        $r.Code | Should -Be 0
    }
}

Describe 'install-hooks.ps1' {
    BeforeAll {
        $script:work = Join-Path ([IO.Path]::GetTempPath()) ('hut-hooks-' + [Guid]::NewGuid().ToString('N'))
        $script:repo = Join-Path $work 'repo'
        New-Item -ItemType Directory -Force $repo | Out-Null
        git -C $repo init -q -b main

        function Invoke-Install([string]$root) {
            $out = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $script:scripts 'install-hooks.ps1') -Root $root
            return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
        }
    }

    AfterAll {
        if (Test-Path $script:work) { Remove-Item -Recurse -Force $script:work }
    }

    It 'installs a pre-push hook that runs ci.ps1, and can be repeated' {
        (Invoke-Install $repo).Code | Should -Be 0
        (Invoke-Install $repo).Code | Should -Be 0
        $hook = Join-Path $repo '.git\hooks\pre-push'
        $hook | Should -Exist
        $text = [IO.File]::ReadAllText($hook)
        $text | Should -Match 'scripts/ci\.ps1'
        $text.StartsWith('#!/bin/sh') | Should -BeTrue
        # Git runs hooks with a Unix shell: Windows line endings would break it.
        $text.Contains("`r") | Should -BeFalse
    }

    It 'exits 2 for a folder that is not a repository' {
        (Invoke-Install $work).Code | Should -Be 2
    }
}
