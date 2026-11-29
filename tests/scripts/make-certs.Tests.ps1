<#
  Pester 5 tests for scripts\make-certs.ps1. Everything happens in a temporary folder
  (with a space in its name); nothing is added to a Windows certificate store.

  Run with: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-scripts.ps1 -Path tests\scripts\make-certs.Tests.ps1
#>

BeforeAll {
    $script:scripts = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'scripts'
    $script:work = Join-Path ([IO.Path]::GetTempPath()) ('hut certs ' + [Guid]::NewGuid().ToString('N'))
    $script:certs = Join-Path $work 'data\certs'
    New-Item -ItemType Directory -Force (Join-Path $work 'config') | Out-Null

    function Write-Config([string]$name, [string]$redirects) {
        $path = Join-Path $script:work "config\$name.jsonc"
        [IO.File]::WriteAllText($path, '{ // a comment' + "`n" + '"paths": { "local_root": "data" },' +
            ' "emulator": { "redirects": [ ' + $redirects + ' ] } }')
        return $path
    }
    function Invoke-MakeCerts([string[]]$Extra) {
        $out = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $script:scripts 'make-certs.ps1') `
            -Config $script:config @Extra
        return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
    }
    function Get-Hashes {
        @(Get-ChildItem $script:certs | Sort-Object Name | ForEach-Object { "$($_.Name) $((Get-FileHash $_.FullName).Hash)" })
    }
    function Get-StoreCount {
        @(Get-ChildItem Cert:\CurrentUser -Recurse | Where-Object { -not $_.PSIsContainer }).Count
    }

    $script:config = Write-Config 'good' ('{ "host": "one.invalid", "address": "127.0.0.1" },' +
        '{ "host": "*.two.invalid", "address": "127.0.0.2" }, { "host": "blocked.invalid", "address": "" }')
}

AfterAll {
    if (Test-Path $script:work) { Remove-Item -Recurse -Force $script:work }
}

Describe 'make-certs.ps1' {
    It 'makes an authority and a server certificate for the redirected names' {
        $before = Get-StoreCount
        $r = Invoke-MakeCerts
        $r.Code | Should -Be 0 -Because $r.Text
        (Get-ChildItem $certs).Name | Sort-Object | Should -Be @('ca.cer', 'server.pfx')
        $authority = New-Object Security.Cryptography.X509Certificates.X509Certificate2((Join-Path $certs 'ca.cer'))
        $server = New-Object Security.Cryptography.X509Certificates.X509Certificate2((Join-Path $certs 'server.pfx'), '',
            [Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet)
        $authority.HasPrivateKey | Should -BeFalse
        $server.HasPrivateKey | Should -BeTrue
        $server.Issuer | Should -Be $authority.Subject
        $names = ($server.Extensions | Where-Object { $_.Oid.Value -eq '2.5.29.17' }).Format($false)
        $names | Should -Match 'one\.invalid'
        $names | Should -Match '\*\.two\.invalid'
        $names | Should -Not -Match 'blocked'

        $chain = New-Object Security.Cryptography.X509Certificates.X509Chain
        $chain.ChainPolicy.RevocationMode = 'NoCheck'
        $chain.ChainPolicy.VerificationFlags = 'AllowUnknownCertificateAuthority'
        $chain.ChainPolicy.ExtraStore.Add($authority) | Out-Null
        $chain.Build($server) | Should -BeTrue
        $chain.ChainElements[$chain.ChainElements.Count - 1].Certificate.Thumbprint | Should -Be $authority.Thumbprint
        Get-StoreCount | Should -Be $before
    }

    It 'does not replace existing files when run again' {
        $before = Get-Hashes
        $r = Invoke-MakeCerts
        $r.Code | Should -Be 0 -Because $r.Text
        $r.Text | Should -Match 'already'
        Get-Hashes | Should -Be $before
    }

    It 'replaces both with -Force' {
        $before = Get-Hashes
        $r = Invoke-MakeCerts @('-Force')
        $r.Code | Should -Be 0 -Because $r.Text
        $after = Get-Hashes
        $after[0] | Should -Not -Be $before[0]
        $after[1] | Should -Not -Be $before[1]
    }

    It 'changes nothing when one of the two files is missing' {
        Remove-Item (Join-Path $certs 'ca.cer')
        $before = Get-Hashes
        $r = Invoke-MakeCerts
        $r.Code | Should -Be 1
        $r.Text | Should -Match '-Force'
        Get-Hashes | Should -Be $before
    }

    It 'fails when no name is redirected to this PC' {
        $script:config = Write-Config 'none' '{ "host": "blocked.invalid", "address": "" }'
        $r = Invoke-MakeCerts @('-Force')
        $r.Code | Should -Be 1
        $r.Text | Should -Match 'redirect'
    }
}
