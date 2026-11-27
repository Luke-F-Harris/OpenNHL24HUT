<#
.SYNOPSIS
  Repository content check (REQ-112): fails if anything tracked or staged looks like a
  game file, an oversized binary, or a private key.

.DESCRIPTION
  Looks at every file in the git index (committed files plus anything staged) and
  reports a violation when a file:
    - has a game or key file extension (the list in $blockedExtensions below),
    - is larger than 1 MB (1,048,576 bytes),
    - contains a private-key header line.
  Sizes and content are read from the index, so what is checked is what a commit
  would contain. Changes nothing.

  Exit codes: 0 clean, 1 at least one violation, 2 the check could not run.
  Compatible with Windows PowerShell 5.1. Needs git 2.38 or later.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\check-repo.ps1
#>
[CmdletBinding()]
param(
    # Repository to check. Defaults to the repository this script lives in.
    [string]$Root
)

$ErrorActionPreference = 'Stop'
# Resolved here, not as a parameter default: Windows PowerShell 5.1 leaves
# $PSScriptRoot empty inside the param block when started with -File.
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }

# Keep in step with the game and key file types in .gitignore.
$blockedExtensions = '.bin', '.prx', '.pkg', '.sfo', '.cas', '.cat', '.sb', '.toc', '.pfx', '.key', '.pem'
$maxBytes = 1MB
$keyPattern = '-----BEGIN ([A-Z0-9]+ )*PRIVATE KEY-----'

if (-not (Test-Path (Join-Path $Root '.git'))) {
    Write-Output "check-repo: ERROR  $Root is not a git repository"
    exit 2
}

$entries = @(git -C $Root -c core.quotePath=false ls-files --cached '--format=%(objectsize)%x09%(path)')
if ($LASTEXITCODE -ne 0) {
    Write-Output "check-repo: ERROR  git ls-files failed with exit code $LASTEXITCODE"
    exit 2
}

$violations = New-Object System.Collections.Generic.List[string]
foreach ($entry in $entries) {
    $size, $path = $entry -split "`t", 2
    $extension = [IO.Path]::GetExtension($path).ToLowerInvariant()
    if ($blockedExtensions -contains $extension) {
        $violations.Add("$path  (blocked file type $extension)")
    }
    if ([long]$size -gt $maxBytes) {
        $violations.Add("$path  ($size bytes, over the 1 MB limit)")
    }
}

# git grep exits 0 with matches, 1 with none, higher on error.
$keyFiles = @(git -C $Root -c core.quotePath=false grep --cached -l -E -e $keyPattern)
if ($LASTEXITCODE -gt 1) {
    Write-Output "check-repo: ERROR  git grep failed with exit code $LASTEXITCODE"
    exit 2
}
foreach ($path in $keyFiles) {
    $violations.Add("$path  (contains a private-key header)")
}

if ($violations.Count -gt 0) {
    foreach ($violation in $violations) { Write-Output "FAIL  $violation" }
    Write-Output "check-repo: $($violations.Count) violation(s)"
    exit 1
}

Write-Output "check-repo: OK ($($entries.Count) files)"
exit 0
