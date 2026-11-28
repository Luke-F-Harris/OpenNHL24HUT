<#
.SYNOPSIS
  Builds the pinned emulator into <repository>\.local\emu (REQ-142).

.DESCRIPTION
  1. Checks out the commit named in emulator\PIN in the emulator clone. Refuses a clone
     with uncommitted changes or another origin than the pinned repository.
  2. Builds Release with the emulator's own tools\build_nhlport.ps1 (CMake, Ninja,
     clang-cl, link-time optimisation). A first build takes a long time.
  3. Copies nhl24.exe, the Visual C++ runtime files and the nhl24.xml patch file into
     the destination, and creates its user\ folder from the emulator repository's clean
     template (release\user). An existing user\ folder is kept, saves included.
  4. Switches networking, shadNet and UPnP off in the user folder, on every run
     (AGENTS.md "Safety order for networking").
  Nothing is read from the installed game or its user folder (REQ-100).

  Exit codes: 0 built and installed, 1 failed. Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build-emulator.ps1
#>
[CmdletBinding()]
param(
    # The emulator clone (AGENTS.md "Paths": EMUSRC).
    [string]$SourceDir = 'C:\code\OpenNHL24HUT-emu',
    # Defaults to <repository>\.local\emu.
    [string]$Destination,
    [string]$PinPath,
    # Folder holding the Visual C++ runtime DLLs. Found through Visual Studio by default.
    [string]$RuntimeDir
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
if (-not $Destination) { $Destination = Join-Path $repository '.local\emu' }
if (-not $PinPath) { $PinPath = Join-Path $repository 'emulator\PIN' }

# git reports progress on stderr, which must not count as a failure; the exit code does.
function Invoke-SourceGit {
    $ErrorActionPreference = 'Continue'
    & git -C $SourceDir @args
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed (exit code $LASTEXITCODE)" }
}

function Find-RuntimeDir {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not (Test-Path $vswhere)) { throw 'Visual Studio is missing; run scripts\install-emu-tools.ps1' }
    $studio = & $vswhere -latest -products * -version '[17.0,18.0)' -property installationPath
    $found = Get-ChildItem "$studio\VC\Redist\MSVC\*\x64\Microsoft.VC143.CRT" -Directory |
        Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $found) { throw "no Visual C++ runtime folder under $studio" }
    $found.FullName
}

# Sets the network switches to false. The emulator also honours old-style keys under
# General, which override the Network section, so those are switched off where present.
function Disable-Networking([string]$path, [switch]$AddNetworkKeys) {
    $config = Get-Content -Raw -LiteralPath $path -Encoding UTF8 | ConvertFrom-Json
    if ($AddNetworkKeys -and -not $config.Network) {
        $config | Add-Member -NotePropertyName Network -NotePropertyValue ([pscustomobject]@{})
    }
    foreach ($key in 'connected_to_network', 'shad_net_enabled', 'enable_upnp') {
        if ($AddNetworkKeys) { $config.Network | Add-Member -NotePropertyName $key -NotePropertyValue $false -Force }
        foreach ($section in $config.Network, $config.General) {
            if ($section -and $section.PSObject.Properties[$key]) { $section.$key = $false }
        }
    }
    # Without a byte order mark, as the emulator writes it.
    [IO.File]::WriteAllText($path, (ConvertTo-Json $config -Depth 20))
}

try {
    $SourceDir = (Resolve-Path -LiteralPath $SourceDir).Path
    $Destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)

    $pin = @{}
    foreach ($line in Get-Content -LiteralPath $PinPath) {
        if ($line -match '^\s*(\w+)\s*=\s*(\S+)\s*$') { $pin[$Matches[1]] = $Matches[2] }
    }
    if ($pin.commit -notmatch '^[0-9a-f]{40}$') { throw "$PinPath has no full commit hash" }
    $origin = Invoke-SourceGit remote get-url origin
    if ($origin -ne $pin.repository) { throw "origin of $SourceDir is $origin, not $($pin.repository)" }
    if (Invoke-SourceGit status --porcelain --untracked-files=no) {
        throw "$SourceDir has uncommitted changes; commit or discard them first"
    }

    if ((Invoke-SourceGit rev-parse HEAD) -ne $pin.commit) {
        $ErrorActionPreference = 'Continue'
        git -C $SourceDir cat-file -e "$($pin.commit)^{commit}"
        $present = $LASTEXITCODE -eq 0
        $ErrorActionPreference = 'Stop'
        if (-not $present) { Invoke-SourceGit fetch -q origin }
        # Stay on the branch when it is at the pinned commit.
        $target = $pin.commit
        if ((git -C $SourceDir rev-parse --verify -q "refs/heads/$($pin.branch)") -eq $pin.commit) { $target = $pin.branch }
        Invoke-SourceGit -c advice.detachedHead=false checkout -q $target
    }
    Invoke-SourceGit submodule update --init --recursive --quiet
    Write-Host "build-emulator: building $($pin.commit)"

    # A separate process: the build script loads the Visual Studio environment into its own.
    # Run it from the clone: the emulator's CMake files ask git about the current folder.
    Push-Location -LiteralPath $SourceDir
    try {
        $build = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $SourceDir 'tools\build_nhlport.ps1'))
        # CMake's second configure writes another build plan than its first, so Ninja would
        # compile everything twice. A new build folder is configured once before compiling.
        if (-not (Test-Path (Join-Path $SourceDir 'build\CMakeCache.txt'))) {
            & powershell @build -Targets help
            if ($LASTEXITCODE -ne 0) { throw "configuring the emulator failed (exit code $LASTEXITCODE)" }
        }
        & powershell @build
        if ($LASTEXITCODE -ne 0) { throw "the emulator build failed (exit code $LASTEXITCODE)" }
    } finally {
        Pop-Location
    }

    if (-not $RuntimeDir) { $RuntimeDir = Find-RuntimeDir }
    # The files the emulator's own release package ships (tools\make_release.ps1).
    $files = @(Join-Path $SourceDir 'build\nhl24.exe') +
        @('msvcp140.dll', 'msvcp140_atomic_wait.dll', 'vcruntime140.dll', 'vcruntime140_1.dll' |
            ForEach-Object { Join-Path $RuntimeDir $_ })
    foreach ($file in $files) { if (-not (Test-Path -LiteralPath $file)) { throw "missing after the build: $file" } }

    $user = Join-Path $Destination 'user'
    New-Item -ItemType Directory -Force (Join-Path $user 'patches'), (Join-Path $user 'input_config') | Out-Null
    Copy-Item -LiteralPath $files -Destination $Destination -Force
    Copy-Item -LiteralPath (Join-Path $SourceDir 'game_patches\nhl24.xml') -Destination (Join-Path $user 'patches') -Force

    # Settings and key bindings: only where there are none yet.
    $template = Join-Path $SourceDir 'release\user'
    foreach ($relative in 'config.json', 'input_config\default.ini', 'input_config\global.ini') {
        $from = Join-Path $template $relative
        $to = Join-Path $user $relative
        if ((Test-Path -LiteralPath $from) -and -not (Test-Path -LiteralPath $to)) { Copy-Item -LiteralPath $from -Destination $to }
    }
    Disable-Networking (Join-Path $user 'config.json') -AddNetworkKeys
    # Per-game settings override config.json.
    Get-ChildItem (Join-Path $user 'custom_configs\*.json') -ErrorAction SilentlyContinue |
        ForEach-Object { Disable-Networking $_.FullName }
} catch {
    Write-Host "build-emulator: FAILED  $($_.Exception.Message)"
    exit 1
}

Write-Host "build-emulator: OK  $(Join-Path $Destination 'nhl24.exe')  (networking off)"
exit 0
