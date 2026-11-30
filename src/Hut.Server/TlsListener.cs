using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Hut.Core.Logging;

namespace Hut.Server;

/// <summary>A listener that speaks TLS and logs the decrypted bytes (R-005).</summary>
public static class TlsListener
{
    public static RawListener Start(
        IPAddress address,
        int port,
        string name,
        ProtocolLog log,
        TlsCertificate certificate,
        Responder? respond = null,
        bool http2 = false) =>
        RawListener.Start(
            address,
            port,
            name,
            log,
            (connection, cancel) => certificate.AuthenticateAsync(connection, http2, cancel),
            respond);
}

/// <summary>
/// The server certificate made by scripts\make-certs.ps1, ready for Windows TLS.
/// Windows needs the private key stored under the user's profile while it is in use. The
/// key gets one name per certificate file: a server that was ended outright leaves at
/// most that one key, which the next start replaces and scripts\stop-server.ps1 removes.
/// </summary>
public sealed class TlsCertificate : IDisposable
{
    private readonly X509Certificate2 _certificate;
    private readonly CngKey _key;

    private TlsCertificate(X509Certificate2 certificate, CngKey key, string keyName)
    {
        _certificate = certificate;
        _key = key;
        KeyName = keyName;
    }

    /// <summary>The name of the stored key.</summary>
    public string KeyName { get; }

    public static TlsCertificate Load(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The TLS listener needs Windows.");
        }

        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"No server certificate at {fullPath}; run scripts\\make-certs.ps1.");
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(fullPath.ToUpperInvariant()));
        var keyName = "OpenNHL24HUT-tls-" + Convert.ToHexString(hash, 0, 8);
        using var loaded = X509CertificateLoader.LoadPkcs12FromFile(
            fullPath, null, X509KeyStorageFlags.EphemeralKeySet | X509KeyStorageFlags.Exportable);
        using var source = loaded.GetRSAPrivateKey()
            ?? throw new CryptographicException($"{fullPath} holds no RSA private key.");
        // Windows hands out a loaded key only encrypted, so it takes a detour through a
        // second key object, which can give the plain form that storing it needs.
        using var copy = RSA.Create();
        var wrapping = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1);
        copy.ImportEncryptedPkcs8PrivateKey("in memory", source.ExportEncryptedPkcs8PrivateKey("in memory", wrapping), out _);
        using var plain = new RSACng();
        plain.ImportParameters(copy.ExportParameters(includePrivateParameters: true));
        var format = new CngKeyBlobFormat("RSAFULLPRIVATEBLOB");
        var creation = new CngKeyCreationParameters { KeyCreationOptions = CngKeyCreationOptions.OverwriteExistingKey };
        creation.Parameters.Add(new CngProperty(format.Format, plain.Key.Export(format), CngPropertyOptions.None));
        var key = CngKey.Create(CngAlgorithm.Rsa, keyName, creation);
        using var stored = new RSACng(key);
        using var publicPart = X509CertificateLoader.LoadCertificate(loaded.RawData);
        return new TlsCertificate(publicPart.CopyWithPrivateKey(stored), key, keyName);
    }

    /// <summary>The server side of the handshake, offering no protocol of its own.</summary>
    public Task<(Stream Stream, string Note)> AuthenticateAsync(Stream connection, CancellationToken cancel) =>
        AuthenticateAsync(connection, http2: false, cancel);

    /// <summary>
    /// The server side of the handshake. Returns the decrypted stream and the version used.
    /// With http2 it also offers to speak HTTP/2 (ALPN "h2"), and the note says so when
    /// the client agrees.
    /// </summary>
    public async Task<(Stream Stream, string Note)> AuthenticateAsync(
        Stream connection, bool http2, CancellationToken cancel)
    {
        var tls = new SslStream(connection);
        try
        {
            // The versions the game offers (R-005, R-019). Windows picks the cipher suite.
            await tls.AuthenticateAsServerAsync(
                new SslServerAuthenticationOptions
                {
                    ServerCertificate = _certificate,
                    EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                    ApplicationProtocols = http2 ? [SslApplicationProtocol.Http2] : null,
                },
                cancel);
        }
        catch
        {
            await tls.DisposeAsync();
            throw;
        }

        var agreed = tls.NegotiatedApplicationProtocol;
        var protocol = agreed.Protocol.IsEmpty ? "" : $", {agreed}";
        return (tls, $"TLS handshake complete ({tls.SslProtocol}{protocol})");
    }

    public void Dispose()
    {
        _certificate.Dispose();
        if (OperatingSystem.IsWindows())
        {
            // Gone already if the same file was loaded twice and the other was disposed.
            if (CngKey.Exists(KeyName))
            {
                _key.Delete();
            }

            _key.Dispose();
        }
    }
}
