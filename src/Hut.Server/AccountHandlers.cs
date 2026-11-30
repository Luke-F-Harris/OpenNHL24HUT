using System.Buffers.Binary;
using System.Buffers.Text;
using System.Text;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// Answers the account calls the game makes before it logs in (R-018), with the layouts
/// read from the game's code (R-019, R-021). Every value sent is a local placeholder.
/// </summary>
public static class AccountHandlers
{
    public const string GetAuthForPs4Client = "/eadp.nexus.connect.grpc.v1.AuthService/GetAuthForPs4Client";
    public const string GrantTokenByAuthorizationCode =
        "/eadp.nexus.connect.grpc.v1.TokenService/GrantTokenByAuthorizationCode";

    public static Dictionary<string, GrpcHandler> Create(HutConfig config, TimeProvider? clock = null)
    {
        // GetAuthResponse holds only field 1, code: a StringValue, whose field 1 is the
        // text. A code that is not empty is all the code receiving it asks for (R-019).
        var code = Field(1, Text(config.AccountAuthCode));
        var reply = new GrpcReply(Frame(code), "GetAuthResponse with the placeholder code");
        var time = clock ?? TimeProvider.System;
        return new()
        {
            [GetAuthForPs4Client] = _ => reply,
            [GrantTokenByAuthorizationCode] = _ => TokenReply(config.AccountTokenLifetimeSeconds, time),
        };
    }

    // GrantTokenResponse (R-021): 1 accessToken, 2 tokenType, 3 expireIn, 4 refreshToken,
    // 5 refreshTokenExpireIn. Texts are StringValue, numbers Int64Value.
    private static GrpcReply TokenReply(int lifetime, TimeProvider clock)
    {
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var expires = Number(lifetime);
        byte[] message =
        [
            .. Field(1, Text(Token("access", now, lifetime))),
            .. Field(2, Text("Bearer")),
            .. Field(3, expires),
            .. Field(4, Text(Token("refresh", now, lifetime))),
            .. Field(5, expires),
        ];
        return new GrpcReply(Frame(message), "GrantTokenResponse with local placeholder tokens");
    }

    // A token in the shape the game reads (R-021 section 3): header, payload and a third
    // part, in Base64 for web addresses. The third part is not a signature: the game
    // checks none on a new token (R-021 section 4), and we hold no key it would accept.
    private static string Token(string use, long now, int lifetime)
    {
        static string Part(string text) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(text));
        var header = """{"alg":"RS256","kid":"HUTLOCAL-key","typ":"JWT"}""";
        var payload = $$"""{"iss":"HUTLOCAL-{{use}}","iat":{{now}},"exp":{{now + lifetime}}}""";
        return $"{Part(header)}.{Part(payload)}.{Part("HUTLOCAL-unsigned")}";
    }

    // A StringValue: field 1, the text.
    private static byte[] Text(string value) => Field(1, Encoding.UTF8.GetBytes(value));

    // An Int64Value: field 1 as a number (wire type 0).
    private static byte[] Number(long value) => [0x08, .. Varint((ulong)value)];

    // A number in groups of seven bits, lowest first; the top bit says that more follow.
    private static List<byte> Varint(ulong value)
    {
        var bytes = new List<byte>();
        for (; value >= 0x80; value >>= 7)
        {
            bytes.Add((byte)(value | 0x80));
        }

        bytes.Add((byte)value);
        return bytes;
    }

    // A protocol-buffer field holding bytes: its number and wire type 2, the length, the
    // bytes. Only field numbers below 16 fit the one-byte start.
    private static byte[] Field(int number, byte[] content) =>
        [(byte)((number << 3) | 2), .. Varint((ulong)content.Length), .. content];

    // A gRPC message: 0 for "not compressed", the length in four bytes, the message.
    private static byte[] Frame(byte[] message)
    {
        var frame = new byte[5 + message.Length];
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(1), (uint)message.Length);
        message.CopyTo(frame, 5);
        return frame;
    }
}
