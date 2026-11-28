<#
.SYNOPSIS
  Installs the tools needed to build the emulator (REQ-142), skipping what is present.

.DESCRIPTION
  With winget:
    - Visual Studio 2022 Build Tools with the C++ workload and the Clang components
    - CMake (4.2.3 or newer, added to the system PATH)
    - Ninja (1.13.2 or newer)
  The minimum versions are those in the emulator's documents/building-windows.md.
  Downloads several GB. Windows asks for administrator permission (UAC) for Visual
  Studio and CMake; the script itself needs no admin rights. Ends by printing the
  version of cmake, ninja, and clang-cl (from the Visual Studio developer environment).

  Exit codes: 0 all tools present, 1 something is missing or an install failed.
  Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install-emu-tools.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$installer = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer'
$vsComponents = 'Microsoft.VisualStudio.Workload.VCTools',
    'Microsoft.VisualStudio.Component.VC.Llvm.Clang',
    'Microsoft.VisualStudio.Component.VC.Llvm.ClangToolset'

# A tool installed a moment ago is on the PATH stored in Windows, not yet in this shell.
function Update-Path {
    $env:Path = @([Environment]::GetEnvironmentVariable('Path', 'Machine'),
        [Environment]::GetEnvironmentVariable('Path', 'User'), $env:Path,
        # Microsoft's developer environment script calls vswhere.exe by name.
        $installer) -join ';'
}

# Folder of a Visual Studio 2022 install that has every needed component, or nothing.
function Find-VisualStudio([string[]]$requires) {
    $vswhere = Join-Path $installer 'vswhere.exe'
    if (-not (Test-Path $vswhere)) { return }
    $arguments = @('-latest', '-products', '*', '-version', '[17.0,18.0)', '-property', 'installationPath')
    if ($requires) { $arguments += @('-requires') + $requires }
    & $vswhere @arguments | Select-Object -First 1
}

function Get-ToolVersion([string]$name) {
    if (-not (Get-Command $name -ErrorAction SilentlyContinue)) { return }
    if ("$(& $name --version | Select-Object -First 1)" -match '(\d+\.\d+\.\d+)') { [version]$Matches[1] }
}

function Install-Package([string]$id, [string[]]$extra) {
    if (-not (Get-Command winget -ErrorAction SilentlyContinue)) { throw 'winget is not available' }
    Write-Host "Installing $id with winget (accept the Windows permission prompt if one appears)..."
    winget install --id $id --exact --source winget --accept-source-agreements --accept-package-agreements @extra |
        Out-Host
    # Success is judged afterwards by whether the tool is there.
    Write-Host "winget ended with exit code $LASTEXITCODE"
}

try {
    Update-Path

    if (Find-VisualStudio $vsComponents) {
        Write-Host 'present  Visual Studio 2022 C++ tools with Clang'
    } else {
        $add = @($vsComponents | ForEach-Object { "--add $_" }) -join ' '
        $existing = Find-VisualStudio
        if ($existing) {
            # winget does not add components to an install that is already there.
            Write-Host "Adding components to $existing (accept the Windows permission prompt)..."
            $run = Start-Process (Join-Path $installer 'setup.exe') -Verb RunAs -Wait -PassThru `
                -ArgumentList "modify --installPath `"$existing`" $add --includeRecommended --passive --norestart"
            Write-Host "Visual Studio Installer ended with exit code $($run.ExitCode)"
        } else {
            Install-Package 'Microsoft.VisualStudio.2022.BuildTools' @('--override',
                "--passive --wait --norestart $add --includeRecommended")
        }
        if (-not (Find-VisualStudio $vsComponents)) {
            throw 'Visual Studio C++ tools with Clang are still missing (a restart may be needed)'
        }
    }

    $tools = @(
        @{ Name = 'cmake'; Id = 'Kitware.CMake'; Minimum = [version]'4.2.3'; Extra = @('--custom', 'ADD_CMAKE_TO_PATH=System') },
        @{ Name = 'ninja'; Id = 'Ninja-build.Ninja'; Minimum = [version]'1.13.2'; Extra = @() }
    )
    foreach ($tool in $tools) {
        $found = Get-ToolVersion $tool.Name
        if ($found -and $found -ge $tool.Minimum) {
            Write-Host "present  $($tool.Name) $found"
            continue
        }
        Install-Package $tool.Id $tool.Extra
        Update-Path
        $found = Get-ToolVersion $tool.Name
        if (-not $found -or $found -lt $tool.Minimum) {
            throw "$($tool.Name) $($tool.Minimum) or newer is still not on the PATH"
        }
    }

    Write-Host ''
    foreach ($tool in $tools) {
        Write-Host "$($tool.Name): $(Get-ToolVersion $tool.Name)  ($((Get-Command $tool.Name).Source))"
    }
    $visualStudio = Find-VisualStudio $vsComponents
    $developer = Join-Path $visualStudio 'Common7\Tools\VsDevCmd.bat'
    Write-Host "Visual Studio developer environment: $developer"
    $clang = cmd /s /c "`"$developer`" -no_logo -arch=x64 -host_arch=x64 && clang-cl --version"
    if ($LASTEXITCODE -ne 0) { throw 'clang-cl does not run in the Visual Studio developer environment' }
    $clang | Out-Host
} catch {
    Write-Host "install-emu-tools: FAILED  $($_.Exception.Message)"
    exit 1
}

Write-Host 'install-emu-tools: OK'
exit 0
