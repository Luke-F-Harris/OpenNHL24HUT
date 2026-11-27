<#
.SYNOPSIS
  Tests for scripts\check-repo.ps1. Self-contained: needs only git and Windows
  PowerShell 5.1 (no Pester, so it behaves the same on every machine).

.DESCRIPTION
  Builds a throwaway git repository in the temp folder, stages or commits files that
  must be accepted or rejected, and runs check-repo.ps1 against it with -Root.
  Exits 0 when every case passes, 1 otherwise.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tests\scripts\check-repo.Tests.ps1
#>
$ErrorActionPreference = 'Stop'
$script = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'scripts\check-repo.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('hut-check-repo-' + [Guid]::NewGuid().ToString('N'))
$repo = Join-Path $work 'repo'
$failures = 0

function Invoke-Git { git -C $repo -c core.autocrlf=false -c user.name=test -c user.email=test@example.invalid @args | Out-Null }

function Invoke-Check([string]$root) {
    $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $script -Root $root
    return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
}

function Assert-Case([string]$name, [bool]$ok, [string]$detail) {
    if ($ok) { Write-Host "PASS  $name" }
    else { Write-Host "FAIL  $name  ($detail)"; $script:failures++ }
}

# Stages one file, checks the expected outcome, then unstages and deletes it.
function Test-Staged([string]$name, [string]$file, [byte[]]$bytes, [bool]$expectReject) {
    $path = Join-Path $repo $file
    New-Item -ItemType Directory -Force (Split-Path -Parent $path) | Out-Null
    [IO.File]::WriteAllBytes($path, $bytes)
    Invoke-Git add -f -- $file
    $r = Invoke-Check $repo
    if ($expectReject) {
        Assert-Case $name ($r.Code -eq 1 -and $r.Text.Contains($file)) "exit $($r.Code): $($r.Text)"
    } else {
        Assert-Case $name ($r.Code -eq 0) "exit $($r.Code): $($r.Text)"
    }
    Invoke-Git rm -q --cached -f -- $file
    Remove-Item -Force $path
}

$text = [Text.Encoding]::ASCII.GetBytes("hello`n")
# Built by concatenation so this test file does not itself contain a key header.
$keyHeader = '-----BEGIN ' + 'RSA PRIVATE KEY' + '-----'

try {
    New-Item -ItemType Directory -Force $repo | Out-Null
    git -C $repo init -q -b main
    [IO.File]::WriteAllBytes((Join-Path $repo 'readme.txt'), $text)
    Invoke-Git add readme.txt
    Invoke-Git commit -q -m base

    $r = Invoke-Check $repo
    Assert-Case 'clean repository is accepted' ($r.Code -eq 0) "exit $($r.Code): $($r.Text)"

    Test-Staged 'staged .prx is rejected and named' 'x.prx' $text $true
    Test-Staged 'extension match ignores case' 'sub/EBOOT.BIN' $text $true
    Test-Staged 'staged .pem is rejected' 'ca.pem' $text $true
    Test-Staged 'file over 1 MB is rejected' 'big.dat' (New-Object byte[] 1048577) $true
    Test-Staged 'file of exactly 1 MB is accepted' 'limit.dat' (New-Object byte[] 1048576) $false
    Test-Staged 'private-key content is rejected' 'notes.txt' ([Text.Encoding]::ASCII.GetBytes("a`n$keyHeader`nabc`n")) $true
    Test-Staged 'ordinary text is accepted' 'notes.md' $text $false

    # A committed (not only staged) violation is found as well.
    [IO.File]::WriteAllBytes((Join-Path $repo 'data.cas'), $text)
    Invoke-Git add -f data.cas
    Invoke-Git commit -q -m bad
    $r = Invoke-Check $repo
    Assert-Case 'committed .cas is rejected and named' ($r.Code -eq 1 -and $r.Text.Contains('data.cas')) "exit $($r.Code): $($r.Text)"

    # Without -Root, started by relative path as the docs show, the script checks the
    # repository it lives in (here: a copy placed in the throwaway repository).
    New-Item -ItemType Directory -Force (Join-Path $repo 'scripts') | Out-Null
    Copy-Item $script (Join-Path $repo 'scripts\check-repo.ps1')
    Push-Location $repo
    try {
        $out = & powershell -NoProfile -ExecutionPolicy Bypass -File scripts\check-repo.ps1
        $code = $LASTEXITCODE
    } finally { Pop-Location }
    Assert-Case 'default root is the script''s own repository' ($code -eq 1 -and ($out -join "`n").Contains('data.cas')) "exit $code`: $($out -join ' ')"

    $r = Invoke-Check $work
    Assert-Case 'folder that is not a repository gives exit 2' ($r.Code -eq 2) "exit $($r.Code): $($r.Text)"
} finally {
    if (Test-Path $work) { Remove-Item -Recurse -Force $work }
}

Write-Host ''
if ($failures -gt 0) { Write-Host "check-repo tests: $failures FAILED"; exit 1 }
Write-Host 'check-repo tests: OK'
exit 0
