using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Hut.Core.Logging;

namespace Hut.Server.Tests;

public sealed class TlsListenerTests : IAsyncLifetime
{
    private const string Host = "redirector.invalid";

    private readonly string _root = Directory.CreateTempSubdirectory("hut-tls-").FullName;
    private X509Certificate2 _authority = null!;
    private ProtocolLog _log = null!;
    private TlsCertificate _certificate = null!;
    private RawListener _listener = null!;

    public Task InitializeAsync()
    {
        var path = Path.Combine(_root, "server.pfx");
        _authority = WriteCertificate(path);
        _log = ProtocolLog.Create(_root);
        _certificate = TlsCertificate.Load(path);
        _listener = TlsListener.Start(IPAddress.Loopback, 0, "redirector", _log, _certificate);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _listener.DisposeAsync();
        _certificate.Dispose();
        _authority.Dispose();
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Theory]
    [InlineData(SslProtocols.Tls12)]
    [InlineData(SslProtocols.Tls13)]
    public async Task A_client_completes_a_handshake_and_its_plaintext_is_logged(SslProtocols version)
    {
        var sent = "POST /redirector/getServerInstance HTTP/1.1\r\n\r\n"u8.ToArray();

        await SendAsync(sent, version);

        var records = await WaitForClosedAsync(1);
        Assert.Equal(
            ["connection opened", $"TLS handshake complete ({version})", null, "connection closed"],
            records.Select(r => r.Decoded));
        Assert.Equal(sent, records.SelectMany(r => r.Raw));
        Assert.All(records, r => Assert.Equal("redirector", r.Transport));
    }

    [Fact]
    public async Task Bytes_that_are_not_TLS_end_the_connection_and_the_listener_carries_on()
    {
        using (var plain = new TcpClient())
        {
            await plain.ConnectAsync(_listener.LocalEndPoint);
            await plain.GetStream().WriteAsync("GET / HTTP/1.1\r\n\r\n"u8.ToArray());
        }

        var failed = await WaitForClosedAsync(1);
        Assert.StartsWith("connection closed: TLS handshake failed", failed[^1].Decoded);
        Assert.All(failed, r => Assert.Empty(r.Raw));

        await SendAsync([42], SslProtocols.None);

        Assert.Equal([42], (await WaitForClosedAsync(2)).SelectMany(r => r.Raw));
    }

    [Fact]
    public async Task Stopping_closes_an_open_TLS_connection_and_logs_it()
    {
        using var client = new TcpClient();
        await client.ConnectAsync(_listener.LocalEndPoint);
        await using var tls = await AuthenticateAsync(client, SslProtocols.None);

        await _listener.DisposeAsync();

        Assert.Equal("connection closed: server stopping", ProtocolLog.Read(_log.FilePath).Last().Decoded);
    }

    [Fact]
    public void Disposing_the_certificate_removes_its_key_from_this_PC()
    {
        var path = Path.Combine(_root, "other", "server.pfx");
        using var authority = WriteCertificate(path);
        var certificate = TlsCertificate.Load(path);
        Assert.True(KeyExists(certificate.KeyName));

        certificate.Dispose();

        Assert.False(KeyExists(certificate.KeyName));
    }

    [Fact]
    public void Loading_again_reuses_the_same_key_name()
    {
        // A server that was ended outright leaves its key; the next start replaces it.
        using var again = TlsCertificate.Load(Path.Combine(_root, "server.pfx"));

        Assert.Equal(_certificate.KeyName, again.KeyName);
    }

    [Fact]
    public async Task A_listener_for_HTTP2_agrees_on_it_with_the_client()
    {
        // The game offers only "h2" on the account connection (R-019).
        await using var listener = TlsListener.Start(
            IPAddress.Loopback, 0, "account", _log, _certificate, http2: true);
        using (var client = new TcpClient())
        {
            await client.ConnectAsync(listener.LocalEndPoint);
            await using var tls = await AuthenticateAsync(
                client, _authority, SslProtocols.Tls13, SslApplicationProtocol.Http2);
            Assert.Equal(SslApplicationProtocol.Http2, tls.NegotiatedApplicationProtocol);
            await tls.ShutdownAsync();
            await tls.CopyToAsync(Stream.Null);
        }

        var records = await WaitForClosedAsync(1);
        Assert.Contains("TLS handshake complete (Tls13, h2)", records.Select(r => r.Decoded));
    }

    [Fact]
    public void A_missing_certificate_names_the_script_that_makes_it()
    {
        var path = Path.Combine(_root, "none.pfx");

        var error = Assert.Throws<FileNotFoundException>(() => TlsCertificate.Load(path));

        Assert.Contains("make-certs.ps1", error.Message);
    }

    private static bool KeyExists(string name) => OperatingSystem.IsWindows() && CngKey.Exists(name);

    // A local authority and a server certificate for Host, as scripts\make-certs.ps1 makes them.
    internal static X509Certificate2 WriteCertificate(string path)
    {
        var now = DateTimeOffset.UtcNow;
        using var caKey = RSA.Create(2048);
        var ca = new CertificateRequest("CN=test authority", caKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        ca.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var authority = ca.CreateSelfSigned(now.AddDays(-1), now.AddDays(2));
        using var key = RSA.Create(2048);
        var server = new CertificateRequest($"CN={Host}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(Host);
        server.CertificateExtensions.Add(names.Build());
        using var signed = server.Create(authority, now.AddDays(-1), now.AddDays(1), [1, 2, 3, 4]);
        using var withKey = signed.CopyWithPrivateKey(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, withKey.Export(X509ContentType.Pkcs12));
        return X509CertificateLoader.LoadCertificate(authority.RawData);
    }

    private Task<SslStream> AuthenticateAsync(TcpClient client, SslProtocols version) =>
        AuthenticateAsync(client, _authority, version);

    // A client that trusts only the test authority and checks the server's name.
    internal static async Task<SslStream> AuthenticateAsync(
        TcpClient client,
        X509Certificate2 authority,
        SslProtocols version = SslProtocols.None,
        SslApplicationProtocol? offered = null)
    {
        var tls = new SslStream(client.GetStream());
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck,
        };
        policy.CustomTrustStore.Add(authority);
        await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = Host,
            EnabledSslProtocols = version,
            CertificateChainPolicy = policy,
            ApplicationProtocols = offered is { } protocol ? [protocol] : null,
        });
        return tls;
    }

    private async Task SendAsync(byte[] bytes, SslProtocols version)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(_listener.LocalEndPoint);
        await using var tls = await AuthenticateAsync(client, version);
        await tls.WriteAsync(bytes);
        await tls.ShutdownAsync();
        // Read until the server closes: hanging up with its TLS 1.3 session tickets still
        // unread would reset the connection.
        await tls.CopyToAsync(Stream.Null);
    }

    private async Task<List<ProtocolRecord>> WaitForClosedAsync(int connections)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            var records = ProtocolLog.Read(_log.FilePath).ToList();
            if (records.Count(r => r.Decoded?.StartsWith("connection closed", StringComparison.Ordinal) == true)
                >= connections)
            {
                return records;
            }

            Assert.True(DateTime.UtcNow < deadline, $"Timed out with {records.Count} records in the log.");
            await Task.Delay(20);
        }
    }
}
