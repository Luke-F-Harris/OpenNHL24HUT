<#
  Pester 5 tests for scripts\build-emulator.ps1.

  A throwaway git repository stands in for the emulator source: its
  tools\build_nhlport.ps1 writes a text file as "nhl24.exe", so no compiler, emulator
  or game file is needed.

  Run with: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1
#>

BeforeAll {
    $script:buildScript = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'scripts\build-emulator.ps1'
    $script:url = 'https://example.invalid/emu.git'

    function Write-Text([string]$path, [string]$text) {
        New-Item -ItemType Directory -Force (Split-Path -Parent $path) | Out-Null
        [IO.File]::WriteAllText($path, $text)
    }

    function Invoke-Git {
        git -C $script:source -c core.autocrlf=false -c user.name=test -c user.email=test@example.invalid @args
    }

    function Invoke-Build {
        $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $script:buildScript -SourceDir $script:source `
            -Destination $script:emu -PinPath $script:pin -RuntimeDir $script:runtime
        return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
    }

    function Set-Pin([string]$repository, [string]$commit) {
        Write-Text $script:pin "# comment`nrepository=$repository`nbranch=hut-local`ncommit=$commit`n"
    }

    function Read-Json([string]$relative) {
        Get-Content -Raw -LiteralPath (Join-Path $script:emu $relative) | ConvertFrom-Json
    }
}

Describe 'build-emulator.ps1' {
    BeforeEach {
        $script:work = Join-Path ([IO.Path]::GetTempPath()) ('hut-build-emu-' + [Guid]::NewGuid().ToString('N'))
        $script:source = Join-Path $work 'source'
        $script:emu = Join-Path $work 'emu'
        $script:pin = Join-Path $work 'PIN'
        $script:runtime = Join-Path $work 'runtime'

        Write-Text (Join-Path $source '.gitignore') "build/`n"
        # The stand-in build copies version.txt, so the output shows which commit was built.
        Write-Text (Join-Path $source 'tools\build_nhlport.ps1') @'
param([string[]]$Targets = @())
$root = Join-Path $PSScriptRoot '..'
if (Test-Path (Join-Path $root 'fail.txt')) { Write-Host 'compile error'; exit 1 }
New-Item -ItemType Directory -Force (Join-Path $root 'build') | Out-Null
Add-Content (Join-Path $root 'build\calls.txt') "targets=$Targets"
Set-Content (Join-Path $root 'build\CMakeCache.txt') 'configured'
if ($Targets) { return }
Copy-Item -Force (Join-Path $root 'version.txt') (Join-Path $root 'build\nhl24.exe')
Set-Content (Join-Path $root 'build\ran-in.txt') (Get-Location).ProviderPath
'@
        Write-Text (Join-Path $source 'version.txt') 'pinned'
        Write-Text (Join-Path $source 'game_patches\nhl24.xml') '<Metadata/>'
        Write-Text (Join-Path $source 'release\user\config.json') `
            '{"General":{"install_dirs":[]},"GPU":{"fsr_enabled":true},"Network":{"connected_to_network":true,"enable_upnp":true}}'
        Write-Text (Join-Path $source 'release\user\input_config\default.ini') 'cross = cross'
        foreach ($dll in 'msvcp140.dll', 'msvcp140_atomic_wait.dll', 'vcruntime140.dll', 'vcruntime140_1.dll') {
            Write-Text (Join-Path $runtime $dll) $dll
        }
        git init -q -b hut-local $source
        Invoke-Git remote add origin $url
        Invoke-Git add -A
        Invoke-Git commit -q -m pinned
        $script:pinned = Invoke-Git rev-parse HEAD
        Write-Text (Join-Path $source 'version.txt') 'newer'
        Invoke-Git commit -q -a -m newer
        Set-Pin $url $pinned
    }

    AfterEach {
        if (Test-Path $script:work) { Remove-Item -Recurse -Force $script:work }
    }

    It 'builds the pinned commit and fills the emulator folder with networking off' {
        $r = Invoke-Build
        $r.Code | Should -Be 0 -Because $r.Text
        Get-Content (Join-Path $emu 'nhl24.exe') | Should -Be 'pinned'
        foreach ($file in 'vcruntime140.dll', 'msvcp140.dll', 'user\patches\nhl24.xml', 'user\input_config\default.ini') {
            Join-Path $emu $file | Should -Exist
        }
        $config = Read-Json 'user\config.json'
        $config.Network.connected_to_network | Should -BeFalse
        $config.Network.shad_net_enabled | Should -BeFalse
        $config.Network.enable_upnp | Should -BeFalse
        $config.GPU.fsr_enabled | Should -BeTrue
    }

    It 'runs the build from the emulator folder, wherever it is started from' {
        # The emulator's CMake files ask git about the current folder.
        $r = Invoke-Build
        $r.Code | Should -Be 0 -Because $r.Text
        $ranIn = Get-Content (Join-Path $source 'build\ran-in.txt')
        (Get-Item $ranIn).FullName | Should -Be (Get-Item $source).FullName
    }

    It 'configures a new build folder once more before the first compile, and only then' {
        # CMake's second configure writes another build plan, which would rebuild everything.
        (Invoke-Build).Code | Should -Be 0
        (Invoke-Build).Code | Should -Be 0
        Get-Content (Join-Path $source 'build\calls.txt') | Should -Be 'targets=help', 'targets=', 'targets='
    }

    It 'keeps saves and settings on a second run but switches networking off again' {
        (Invoke-Build).Code | Should -Be 0
        Write-Text (Join-Path $emu 'user\home\1000\save.dat') 'my save'
        Write-Text (Join-Path $emu 'user\config.json') `
            '{"General":{"shad_net_enabled":true},"GPU":{"fsr_enabled":false},"Network":{"connected_to_network":true}}'
        Write-Text (Join-Path $emu 'user\custom_configs\CUSA37933.json') `
            '{"Network":{"connected_to_network":true}}'
        $r = Invoke-Build
        $r.Code | Should -Be 0 -Because $r.Text
        Get-Content (Join-Path $emu 'user\home\1000\save.dat') | Should -Be 'my save'
        $config = Read-Json 'user\config.json'
        $config.GPU.fsr_enabled | Should -BeFalse
        $config.Network.connected_to_network | Should -BeFalse
        # An old-style key under General overrides the Network section in the emulator.
        $config.General.shad_net_enabled | Should -BeFalse
        (Read-Json 'user\custom_configs\CUSA37933.json').Network.connected_to_network | Should -BeFalse
    }

    It 'refuses source with uncommitted changes' {
        Write-Text (Join-Path $source 'version.txt') 'edited'
        $r = Invoke-Build
        $r.Code | Should -Be 1 -Because $r.Text
        $r.Text | Should -Match 'uncommitted'
        $emu | Should -Not -Exist
        Get-Content (Join-Path $source 'version.txt') | Should -Be 'edited'
    }

    It 'refuses source whose origin is not the pinned repository' {
        Set-Pin 'https://example.invalid/other.git' $pinned
        $r = Invoke-Build
        $r.Code | Should -Be 1 -Because $r.Text
        $r.Text | Should -Match 'origin'
        $emu | Should -Not -Exist
    }

    It 'refuses a pin without a full commit hash' {
        Set-Pin $url 'hut-local'
        $r = Invoke-Build
        $r.Code | Should -Be 1 -Because $r.Text
        $r.Text | Should -Match 'commit'
    }

    It 'copies nothing when the build fails, even if an older executable is there' {
        Write-Text (Join-Path $source 'fail.txt') 'x'
        Invoke-Git add fail.txt
        Invoke-Git commit -q -m broken
        Set-Pin $url (Invoke-Git rev-parse HEAD)
        Write-Text (Join-Path $source 'build\nhl24.exe') 'old'
        $r = Invoke-Build
        $r.Code | Should -Be 1 -Because $r.Text
        $emu | Should -Not -Exist
    }
}
