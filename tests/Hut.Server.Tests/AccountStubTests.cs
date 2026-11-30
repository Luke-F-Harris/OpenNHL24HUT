using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Hut.Core.Config;
using Hut.Core.Logging;

namespace Hut.Server.Tests;

public sealed class AccountStubTests : IDisposable
{
    private const string Method = "/eadp.nexus.connect.grpc.v1.AuthService/GetAuthForPs4Client";

    private readonly string _root = Directory.CreateTempSubdirectory("hut-account-").FullName;
    private readonly ProtocolLog _log;
    private readonly X509Certificate2 _authority;
    private readonly TlsCertificate _certificate;

    public AccountStubTests()
    {
        var path = Path.Combine(_root, "server.pfx");
        _authority = TlsListenerTests.WriteCertificate(path);
        _certificate = TlsCertificate.Load(path);
        _log = ProtocolLog.Create(_root);
    }

    public void Dispose()
    {
        _certificate.Dispose();
        _authority.Dispose();
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task The_account_request_is_answered_with_the_placeholder_code_only()
    {
        var (reply, body) = await ExchangeAsync("{}", Method);

        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        Assert.Equal("application/grpc", reply.Content.Headers.ContentType?.MediaType);
        Assert.Equal(["0"], reply.TrailingHeaders.GetValues("grpc-status"));
        // R-019: not compressed, four bytes of length, then GetAuthResponse with field 1,
        // "code", a StringValue whose field 1 is the text.
        var code = "HUTLOCAL-auth-code"u8.ToArray();
        byte[] expected = [0, 0, 0, 0, (byte)(code.Length + 4),
            0x0A, (byte)(code.Length + 2), 0x0A, (byte)code.Length, .. code];
        Assert.Equal(expected, body);
    }

    [Fact]
    public async Task A_configured_code_is_sent_also_when_its_lengths_need_two_bytes()
    {
        var code = "HUTLOCAL-" + new string('x', 191);

        var (reply, body) = await ExchangeAsync($$"""{ "account": { "auth_code": "{{code}}" } }""", Method);

        reply.Dispose();
        // 200 is C8 01 as a protocol-buffer number; the two wrappers add 3 bytes each.
        byte[] expected = [0, 0, 0, 0, 206, 0x0A, 0xCB, 0x01, 0x0A, 0xC8, 0x01, .. Encoding.ASCII.GetBytes(code)];
        Assert.Equal(expected, body);
    }

    [Fact]
    public async Task The_request_and_the_reply_are_in_the_protocol_log_as_handled()
    {
        var (reply, body) = await ExchangeAsync("{}", Method);

        reply.Dispose();
        var records = ProtocolLog.Read(_log.FilePath).Where(r => r.Raw.Length > 0).ToList();
        Assert.Equal([MessageDirection.In, MessageDirection.Out], records.Select(r => r.Direction));
        Assert.All(records, r => Assert.True(r.Handled));
        Assert.StartsWith($"gRPC request POST {Method}", records[0].Decoded);
        Assert.Equal(body, records[1].Raw);
        Assert.Equal("gRPC reply: GetAuthResponse with the placeholder code, status 0", records[1].Decoded);
    }

    [Theory]
    [InlineData("/eadp.nexus.connect.grpc.v1.AuthService/GetAuthForPs4ClientGuest")]
    [InlineData("/eadp.nexus.connect.grpc.v1.TokenService/GrantToken")]
    [InlineData("/")]
    public async Task Any_other_request_there_is_logged_as_unhandled(string method)
    {
        var (reply, body) = await ExchangeAsync("{}", method);

        Assert.Equal(["12"], reply.Headers.GetValues("grpc-status"));
        Assert.Empty(body);
        var request = ProtocolLog.Read(_log.FilePath).Single(r => r.Raw.Length > 0);
        Assert.False(request.Handled);
        Assert.StartsWith($"UNHANDLED gRPC request POST {method}", request.Decoded);
    }

    // One request to a listener set up from the given settings.
    private async Task<(HttpResponseMessage Reply, byte[] Body)> ExchangeAsync(string settings, string method)
    {
        var config = HutConfig.Parse(settings, _root);
        await using var listener = await GrpcListener.StartAsync(
            IPAddress.Loopback, 0, "account", _log, _certificate, AccountHandlers.Create(config));
        using var client = GrpcListenerTests.Client(listener, _authority);
        var reply = await GrpcListenerTests.SendAsync(client, listener, method, [0, 0, 0, 0, 0]);
        return (reply, await reply.Content.ReadAsByteArrayAsync());
    }
}
