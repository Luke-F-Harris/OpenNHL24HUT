using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Hut.Core.Logging;

namespace Hut.Server.Tests;

public sealed class GrpcListenerTests : IAsyncLifetime
{
    private const string Method = "/eadp.nexus.connect.grpc.v1.AuthService/GetAuthForPs4Client";

    // A gRPC message: not compressed, four bytes of length, then the message itself.
    private static readonly byte[] Message = [0, 0, 0, 0, 3, 0x0A, 0x01, 0x61];

    private readonly string _root = Directory.CreateTempSubdirectory("hut-grpc-").FullName;
    private ProtocolLog _log = null!;
    private X509Certificate2 _authority = null!;
    private TlsCertificate _certificate = null!;
    private GrpcListener _listener = null!;

    public async Task InitializeAsync()
    {
        var path = Path.Combine(_root, "server.pfx");
        _authority = TlsListenerTests.WriteCertificate(path);
        _log = ProtocolLog.Create(_root);
        _certificate = TlsCertificate.Load(path);
        _listener = await GrpcListener.StartAsync(IPAddress.Loopback, 0, "account", _log, _certificate);
    }

    public async Task DisposeAsync()
    {
        await _listener.DisposeAsync();
        _certificate.Dispose();
        _authority.Dispose();
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task A_request_without_a_handler_is_answered_as_not_implemented()
    {
        using var client = Client();

        using var reply = await SendAsync(client, Message);

        Assert.Equal(HttpVersion.Version20, reply.Version);
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        Assert.Equal("application/grpc", reply.Content.Headers.ContentType?.MediaType);
        // A reply without a message carries the gRPC status among its headers; 12 is
        // "unimplemented".
        Assert.Equal(["12"], reply.Headers.GetValues("grpc-status"));
        Assert.Empty(await reply.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task The_connection_the_request_and_the_reply_are_in_the_protocol_log()
    {
        using (var client = Client())
        {
            using var reply = await SendAsync(client, Message);
        }

        var records = await WaitForClosedAsync(1);
        Assert.Equal("connection opened", records[0].Decoded);
        Assert.Equal("TLS handshake complete (Tls13, h2)", records[1].Decoded);
        var request = records[2];
        Assert.Equal(MessageDirection.In, request.Direction);
        Assert.False(request.Handled);
        Assert.Equal(Message, request.Raw);
        Assert.StartsWith($"UNHANDLED gRPC request POST {Method}", request.Decoded);
        Assert.Contains("te: trailers", request.Decoded);
        Assert.Equal(MessageDirection.Out, records[3].Direction);
        Assert.Equal("gRPC reply: status 12 (unimplemented)", records[3].Decoded);
        Assert.Equal("connection closed", records[^1].Decoded);
        Assert.All(records, r => Assert.Equal("account", r.Transport));
        Assert.Single(records.Select(r => r.Connection).Distinct());
    }

    [Fact]
    public async Task A_long_request_is_logged_only_in_part()
    {
        using var client = Client();

        using var reply = await SendAsync(client, new byte[RawListener.MaxLoggedBytes + 100]);

        var record = ProtocolLog.Read(_log.FilePath).Single(r => r.Raw.Length > 0);
        Assert.Equal(RawListener.MaxLoggedBytes, record.Raw.Length);
        Assert.Contains($"{RawListener.MaxLoggedBytes + 100} bytes", record.Decoded);
    }

    [Fact]
    public async Task A_client_that_does_not_speak_TLS_is_recorded_and_the_listener_carries_on()
    {
        using (var plain = new TcpClient())
        {
            await plain.ConnectAsync(_listener.LocalEndPoint);
            var stream = plain.GetStream();
            await stream.WriteAsync("hello\r\n\r\n"u8.ToArray());
            plain.Client.Shutdown(SocketShutdown.Send);
            await stream.CopyToAsync(Stream.Null);
        }

        var records = await WaitForClosedAsync(1);
        Assert.Equal(
            ["connection opened", "connection closed: TLS handshake failed"], records.Select(r => r.Decoded));
        using var client = Client();
        using var reply = await SendAsync(client, Message);
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
    }

    [Fact]
    public async Task Stopping_ends_an_open_connection_and_records_it()
    {
        using var client = Client();
        using var reply = await SendAsync(client, Message);

        // The client keeps its connection for a next request.
        await _listener.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(20));

        await WaitForClosedAsync(1);
    }

    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("192.168.1.10")]
    [InlineData("::")]
    public async Task An_address_other_than_loopback_is_refused(string address) =>
        await Assert.ThrowsAsync<ArgumentException>(
            () => GrpcListener.StartAsync(IPAddress.Parse(address), 0, "account", _log, _certificate));

    [Fact]
    public async Task The_listener_is_on_loopback_and_its_port_is_not_shared()
    {
        Assert.Equal(IPAddress.Loopback, _listener.LocalEndPoint.Address);
        Assert.NotEqual(0, _listener.LocalEndPoint.Port);

        await Assert.ThrowsAnyAsync<IOException>(() => GrpcListener.StartAsync(
            IPAddress.Loopback, _listener.LocalEndPoint.Port, "account", _log, _certificate));
    }

    private HttpClient Client() => Client(_listener, _authority);

    private Task<HttpResponseMessage> SendAsync(HttpClient client, byte[] body) =>
        SendAsync(client, _listener, Method, body);

    // A client that trusts only the test authority and speaks only HTTP/2.
    internal static HttpClient Client(GrpcListener listener, X509Certificate2 authority)
    {
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck,
        };
        policy.CustomTrustStore.Add(authority);
        var handler = new SocketsHttpHandler
        {
            SslOptions = new SslClientAuthenticationOptions
            {
                CertificateChainPolicy = policy,
            },
            // The test certificate's name is not one that resolves: connect to the listener.
            ConnectCallback = async (_, cancel) =>
            {
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
                await socket.ConnectAsync(listener.LocalEndPoint, cancel);
                return new NetworkStream(socket, ownsSocket: true);
            },
        };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
    }

    internal static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, GrpcListener listener, string method, byte[] body)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"https://{TlsListenerTests.Host}:{listener.LocalEndPoint.Port}{method}")
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
            Content = new ByteArrayContent(body),
        };
        // As the game sends them (R-019).
        request.Headers.TE.Add(new TransferCodingWithQualityHeaderValue("trailers"));
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        return await client.SendAsync(request);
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
