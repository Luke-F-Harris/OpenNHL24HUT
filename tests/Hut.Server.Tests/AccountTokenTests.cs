using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Hut.Core.Config;
using Hut.Core.Logging;

namespace Hut.Server.Tests;

/// <summary>The calls after the account request that R-021 lists as needed.</summary>
public sealed class AccountTokenTests : IDisposable
{
    private const string Method = "/eadp.nexus.connect.grpc.v1.TokenService/GrantTokenByAuthorizationCode";
    private const long Now = 1_800_000_000;

    private readonly string _root = Directory.CreateTempSubdirectory("hut-token-").FullName;
    private readonly ProtocolLog _log;
    private readonly X509Certificate2 _authority;
    private readonly TlsCertificate _certificate;

    public AccountTokenTests()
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

    [Theory]
    [InlineData("{}", 2_592_000)]
    [InlineData("""{ "account": { "token_lifetime_seconds": 7200 } }""", 7200)]
    public async Task The_token_request_is_answered_with_the_fields_of_R_021(string settings, long lifetime)
    {
        await using var listener = await StartAsync(settings);
        using var client = GrpcListenerTests.Client(listener, _authority);

        using var reply = await GrpcListenerTests.SendAsync(client, listener, Method, [0, 0, 0, 0, 0]);
        var body = await reply.Content.ReadAsByteArrayAsync();

        Assert.Equal(["0"], reply.TrailingHeaders.GetValues("grpc-status"));
        // Not compressed, then the length of the rest in four bytes.
        Assert.Equal(0, body[0]);
        Assert.Equal(body.Length - 5, (body[1] << 24) | (body[2] << 16) | (body[3] << 8) | body[4]);
        // accessToken, tokenType, expireIn, refreshToken, refreshTokenExpireIn.
        var fields = Fields(body[5..]);
        Assert.Equal([1, 2, 3, 4, 5], fields.Select(f => f.Number));
        Assert.Equal("Bearer", Text(fields[1].Content));
        Assert.Equal(lifetime, Number(fields[2].Content));
        Assert.Equal(lifetime, Number(fields[4].Content));
        AssertToken(Text(fields[0].Content), lifetime);
        AssertToken(Text(fields[3].Content), lifetime);
        var records = ProtocolLog.Read(_log.FilePath).Where(r => r.Raw.Length > 0).ToList();
        Assert.All(records, r => Assert.True(r.Handled));
        Assert.Equal(body, records[^1].Raw);
        Assert.Equal(
            "gRPC reply: GrantTokenResponse with local placeholder tokens, status 0", records[^1].Decoded);
    }

    private Task<GrpcListener> StartAsync(string settings)
    {
        var config = HutConfig.Parse(settings, _root);
        return GrpcListener.StartAsync(
            IPAddress.Loopback,
            0,
            "account",
            _log,
            _certificate,
            AccountHandlers.Create(config, new FixedClock()));
    }

    // R-021 section 3: what the game's parser asks of a token.
    private static void AssertToken(string token, long lifetime)
    {
        Assert.Matches("^[A-Za-z0-9_-]+\\.[A-Za-z0-9_-]+\\.[A-Za-z0-9_-]+$", token);
        var parts = token.Split('.');
        using var header = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[0]));
        using var payload = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
        Assert.NotEmpty(header.RootElement.GetProperty("alg").GetString()!);
        Assert.NotEmpty(header.RootElement.GetProperty("kid").GetString()!);
        Assert.Equal(Now, payload.RootElement.GetProperty("iat").GetInt64());
        Assert.Equal(Now + lifetime, payload.RootElement.GetProperty("exp").GetInt64());
        Assert.StartsWith("HUTLOCAL", payload.RootElement.GetProperty("iss").GetString());
        // Not a signature: a placeholder that says so (R-021: none is checked).
        Assert.Equal("HUTLOCAL-unsigned", Encoding.ASCII.GetString(Base64Url.DecodeFromChars(parts[2])));
    }

    // The fields of a message whose fields are all nested messages.
    private static List<(int Number, byte[] Content)> Fields(byte[] message)
    {
        var fields = new List<(int, byte[])>();
        var at = 0;
        while (at < message.Length)
        {
            var start = message[at++];
            Assert.Equal(2, start & 7);
            var length = (int)Varint(message, ref at);
            fields.Add((start >> 3, message[at..(at + length)]));
            at += length;
        }

        return fields;
    }

    // A StringValue: field 1, the text.
    private static string Text(byte[] wrapper)
    {
        var field = Assert.Single(Fields(wrapper));
        Assert.Equal(1, field.Number);
        return Encoding.UTF8.GetString(field.Content);
    }

    // An Int64Value: field 1, a number.
    private static long Number(byte[] wrapper)
    {
        Assert.Equal(0x08, wrapper[0]);
        var at = 1;
        var value = Varint(wrapper, ref at);
        Assert.Equal(wrapper.Length, at);
        return (long)value;
    }

    private static ulong Varint(byte[] bytes, ref int at)
    {
        ulong value = 0;
        for (var shift = 0; ; shift += 7)
        {
            var next = bytes[at++];
            value |= (ulong)(next & 0x7F) << shift;
            if (next < 0x80)
            {
                return value;
            }
        }
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Now);
    }
}
