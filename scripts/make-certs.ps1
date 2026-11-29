<#
.SYNOPSIS
  Makes the certificates for the server's TLS listeners: a local authority and a server
  certificate for the host names redirected to this PC. Adds nothing to Windows'
  certificate stores.

.DESCRIPTION
  Writes into the certs folder of the local data folder (paths.local_root, .local):
    ca.cer      the authority's certificate. Its private key is not kept.
    server.pfx  the server's certificate and private key, with no password.
  Both are local secrets, never committed (REQ-112). start-server.ps1 runs this script
  when a listener uses TLS. Existing files are kept; -Force replaces both, which is
  needed after a name is added to emulator.redirects. A name there is used if its
  address is not empty and it is a full name or starts with "*.".

  Exit codes: 0 the files are there, 1 they could not be made.
  Compatible with Windows PowerShell 5.1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\make-certs.ps1
#>
[CmdletBinding()]
param(
    # Configuration file. Defaults to config\hut.jsonc.
    [string]$Config,
    # Replace existing certificates.
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
if (-not $Config) { $Config = Join-Path (Split-Path -Parent $PSScriptRoot) 'config\hut.jsonc' }
$Config = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Config)
. (Join-Path $PSScriptRoot 'lib\EmulatorConfig.ps1')

try {
    # The same folder the server looks in: a relative local_root starts at the parent of
    # the settings file's folder.
    $local = (Read-HutProjectConfig $Config).paths.local_root
    if (-not $local) { $local = '.local' }
    if (-not [IO.Path]::IsPathRooted($local)) {
        $local = Join-Path (Split-Path -Parent (Split-Path -Parent $Config)) $local
    }
    $folder = Join-Path ([IO.Path]::GetFullPath($local)) 'certs'
    $caPath = Join-Path $folder 'ca.cer'
    $serverPath = Join-Path $folder 'server.pfx'

    $present = @($caPath, $serverPath | Where-Object { Test-Path -LiteralPath $_ })
    if (-not $Force -and $present.Count -eq 2) {
        Write-Output "make-certs: already there, kept ($folder)"
        exit 0
    }
    if (-not $Force -and $present.Count -eq 1) { throw "only $($present[0]) is there; -Force replaces both" }

    $names = @(Read-HutRedirects $Config | Where-Object { $_.address -and $_.host -match '^(\*\.)?[^*]+$' } |
            ForEach-Object { $_.host })
    if (-not $names) { throw "no name in emulator.redirects of $Config is redirected to this PC" }

    $crypto = 'System.Security.Cryptography.X509Certificates'
    $sha256 = [Security.Cryptography.HashAlgorithmName]::SHA256
    $padding = [Security.Cryptography.RSASignaturePadding]::Pkcs1
    $from = [DateTimeOffset]::UtcNow.AddDays(-1)

    # These keys exist in memory only, until the server's is written to server.pfx.
    $caKey = New-Object Security.Cryptography.RSACng(2048)
    $key = New-Object Security.Cryptography.RSACng(2048)

    $request = New-Object "$crypto.CertificateRequest"('CN=OpenNHL24HUT local authority', $caKey, $sha256, $padding)
    $request.CertificateExtensions.Add((New-Object "$crypto.X509BasicConstraintsExtension"($true, $false, 0, $true)))
    $request.CertificateExtensions.Add((New-Object "$crypto.X509KeyUsageExtension"('KeyCertSign', $true)))
    $authority = $request.CreateSelfSigned($from, $from.AddYears(10))

    $request = New-Object "$crypto.CertificateRequest"('CN=OpenNHL24HUT local server', $key, $sha256, $padding)
    $alternative = New-Object "$crypto.SubjectAlternativeNameBuilder"
    foreach ($name in $names) { $alternative.AddDnsName($name) }
    $request.CertificateExtensions.Add($alternative.Build())
    $use = New-Object Security.Cryptography.OidCollection
    $use.Add((New-Object Security.Cryptography.Oid('1.3.6.1.5.5.7.3.1'))) | Out-Null   # server authentication
    $request.CertificateExtensions.Add((New-Object "$crypto.X509EnhancedKeyUsageExtension"($use, $false)))
    $serial = New-Object byte[] 12
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($serial)
    $signed = $request.Create($authority, $from, $authority.NotAfter.AddDays(-1), $serial)
    $server = [Security.Cryptography.X509Certificates.RSACertificateExtensions]::CopyWithPrivateKey($signed, $key)

    New-Item -ItemType Directory -Force $folder | Out-Null
    [IO.File]::WriteAllBytes($serverPath, $server.Export('Pkcs12'))
    [IO.File]::WriteAllBytes($caPath, $authority.Export('Cert'))
    Write-Output "make-certs: OK  made $folder for $($names -join ', ')"
    exit 0
} catch {
    Write-Output "make-certs: FAILED  $($_.Exception.Message)"
    exit 1
}
