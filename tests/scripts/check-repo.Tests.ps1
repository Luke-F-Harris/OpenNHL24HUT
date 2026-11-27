<#
  Pester 5 tests for scripts\check-repo.ps1.

  Builds a throwaway git repository in the temp folder, stages or commits files that
  must be accepted or rejected, and runs check-repo.ps1 against it with -Root.

  Run with: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1
#>

BeforeAll {
    $script:checkScript = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'scripts\check-repo.ps1'
    $script:work = Join-Path ([IO.Path]::GetTempPath()) ('hut-check-repo-' + [Guid]::NewGuid().ToString('N'))
    $script:repo = Join-Path $work 'repo'

    function Invoke-Git {
        git -C $script:repo -c core.autocrlf=false -c user.name=test -c user.email=test@example.invalid @args | Out-Null
    }

    function Invoke-Check([string]$root) {
        $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $script:checkScript -Root $root
        return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
    }

    # Stages one file, runs the check, then unstages and deletes the file.
    function Invoke-CheckWithStaged([string]$file, [byte[]]$bytes) {
        $path = Join-Path $script:repo $file
        New-Item -ItemType Directory -Force (Split-Path -Parent $path) | Out-Null
        [IO.File]::WriteAllBytes($path, $bytes)
        Invoke-Git add -f -- $file
        try { return Invoke-Check $script:repo }
        finally {
            Invoke-Git rm -q --cached -f -- $file
            Remove-Item -Force $path
        }
    }

    New-Item -ItemType Directory -Force $repo | Out-Null
    git -C $repo init -q -b main
    [IO.File]::WriteAllBytes((Join-Path $repo 'readme.txt'), [Text.Encoding]::ASCII.GetBytes("hello`n"))
    Invoke-Git add readme.txt
    Invoke-Git commit -q -m base
}

AfterAll {
    if (Test-Path $script:work) { Remove-Item -Recurse -Force $script:work }
}

Describe 'check-repo.ps1' {
    It 'accepts a clean repository' {
        $r = Invoke-Check $repo
        $r.Code | Should -Be 0 -Because $r.Text
    }

    It 'rejects and names <File> (<Why>)' -ForEach @(
        @{ File = 'x.prx'; Why = 'game file type'; Size = 6 }
        @{ File = 'sub/EBOOT.BIN'; Why = 'extension match ignores case'; Size = 6 }
        @{ File = 'ca.pem'; Why = 'key file type'; Size = 6 }
        @{ File = 'big.dat'; Why = 'one byte over 1 MB'; Size = 1048577 }
    ) {
        $r = Invoke-CheckWithStaged $File (New-Object byte[] $Size)
        $r.Code | Should -Be 1 -Because $r.Text
        $r.Text | Should -Match ([regex]::Escape($File))
    }

    It 'accepts <File> (<Why>)' -ForEach @(
        @{ File = 'limit.dat'; Why = 'exactly 1 MB'; Size = 1048576 }
        @{ File = 'notes.md'; Why = 'ordinary small file'; Size = 6 }
    ) {
        $r = Invoke-CheckWithStaged $File (New-Object byte[] $Size)
        $r.Code | Should -Be 0 -Because $r.Text
    }

    It 'rejects private-key content in an otherwise ordinary file' {
        # Built by concatenation so this test file does not itself contain a key header.
        $keyHeader = '-----BEGIN ' + 'RSA PRIVATE KEY' + '-----'
        $r = Invoke-CheckWithStaged 'notes.txt' ([Text.Encoding]::ASCII.GetBytes("a`n$keyHeader`nabc`n"))
        $r.Code | Should -Be 1 -Because $r.Text
        $r.Text | Should -Match 'notes\.txt'
    }

    It 'exits 2 for a folder that is not a repository' {
        (Invoke-Check $work).Code | Should -Be 2
    }

    Context 'with a committed violation' {
        BeforeAll {
            [IO.File]::WriteAllBytes((Join-Path $repo 'data.cas'), [Text.Encoding]::ASCII.GetBytes("hello`n"))
            Invoke-Git add -f data.cas
            Invoke-Git commit -q -m bad
        }

        It 'rejects and names the committed file' {
            $r = Invoke-Check $repo
            $r.Code | Should -Be 1 -Because $r.Text
            $r.Text | Should -Match 'data\.cas'
        }

        It 'checks its own repository when started by relative path without -Root' {
            New-Item -ItemType Directory -Force (Join-Path $repo 'scripts') | Out-Null
            Copy-Item $checkScript (Join-Path $repo 'scripts\check-repo.ps1')
            Push-Location $repo
            try {
                $out = & powershell -NoProfile -ExecutionPolicy Bypass -File scripts\check-repo.ps1
                $code = $LASTEXITCODE
            } finally { Pop-Location }
            $code | Should -Be 1 -Because ($out -join ' ')
            ($out -join "`n") | Should -Match 'data\.cas'
        }
    }
}
