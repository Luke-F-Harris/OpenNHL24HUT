using System.Buffers.Binary;
using System.Text;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// Answers the account request the game makes before it logs in (R-018), with the
/// layout read from the game's code (R-019). The one value sent is a local placeholder.
/// </summary>
public static class AccountHandlers
{
    public const string GetAuthForPs4Client = "/eadp.nexus.connect.grpc.v1.AuthService/GetAuthForPs4Client";

    public static Dictionary<string, GrpcHandler> Create(HutConfig config)
    {
        // GetAuthResponse holds only field 1, code: a StringValue, whose field 1 is the
        // text. A code that is not empty is all the code receiving it asks for (R-019).
        var code = Field(1, Field(1, Encoding.UTF8.GetBytes(config.AccountAuthCode)));
        var reply = new GrpcReply(Frame(code), "GetAuthResponse with the placeholder code");
        return new() { [GetAuthForPs4Client] = _ => reply };
    }

    // A protocol-buffer field holding bytes: its number and wire type 2, the length, the
    // bytes. Only field numbers below 16 fit the one-byte start.
    private static byte[] Field(int number, byte[] content)
    {
        var bytes = new List<byte> { (byte)((number << 3) | 2) };
        var length = (uint)content.Length;
        for (; length >= 0x80; length >>= 7)
        {
            bytes.Add((byte)(length | 0x80));
        }

        bytes.Add((byte)length);
        bytes.AddRange(content);
        return [.. bytes];
    }

    // A gRPC message: 0 for "not compressed", the length in four bytes, the message.
    private static byte[] Frame(byte[] message)
    {
        var frame = new byte[5 + message.Length];
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(1), (uint)message.Length);
        message.CopyTo(frame, 5);
        return frame;
    }
}
