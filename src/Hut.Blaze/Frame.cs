using System.Buffers.Binary;

namespace Hut.Blaze;

/// <summary>The message kind in the top three bits of header byte 13 (R-012 section 1).</summary>
public enum FrameKind : byte
{
    Request = 0,
    Reply = 1,
    Notification = 2,
    ErrorReply = 3,
    Ping = 4,
    PingReply = 5,
}

/// <summary>
/// One Blaze packet: a 16-byte header, then the metadata, then the body. All numbers
/// are big-endian. Neither block is interpreted here.
/// </summary>
/// <param name="MessageNumber">Pairs a reply with its request; 24 bits.</param>
/// <param name="Kind">May hold 6 or 7, which have no known meaning.</param>
/// <param name="UserIndex">The low five bits of header byte 13.</param>
/// <param name="Reserved">The last two header bytes. The game writes zero.</param>
public sealed record Frame(
    ushort Component,
    ushort Command,
    int MessageNumber,
    FrameKind Kind,
    byte UserIndex = 0,
    ReadOnlyMemory<byte> Metadata = default,
    ReadOnlyMemory<byte> Body = default,
    ushort Reserved = 0)
{
    public const int HeaderSize = 16;

    /// <summary>The packet as sent on the connection.</summary>
    /// <exception cref="InvalidOperationException">A value does not fit its header field.</exception>
    public byte[] ToBytes()
    {
        if (MessageNumber is < 0 or > 0xFFFFFF || (int)Kind > 7 || UserIndex > 31 || Metadata.Length > ushort.MaxValue)
        {
            throw new InvalidOperationException(
                $"Not a Blaze header: message number {MessageNumber}, kind {(int)Kind}, " +
                $"user index {UserIndex}, {Metadata.Length} bytes of metadata.");
        }

        var bytes = new byte[HeaderSize + Metadata.Length + Body.Length];
        var header = bytes.AsSpan(0, HeaderSize);
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)Body.Length);
        BinaryPrimitives.WriteUInt16BigEndian(header[4..], (ushort)Metadata.Length);
        BinaryPrimitives.WriteUInt16BigEndian(header[6..], Component);
        BinaryPrimitives.WriteUInt16BigEndian(header[8..], Command);
        header[10] = (byte)(MessageNumber >> 16);
        BinaryPrimitives.WriteUInt16BigEndian(header[11..], (ushort)MessageNumber);
        header[13] = (byte)(((int)Kind << 5) | UserIndex);
        BinaryPrimitives.WriteUInt16BigEndian(header[14..], Reserved);
        Metadata.Span.CopyTo(bytes.AsSpan(HeaderSize));
        Body.Span.CopyTo(bytes.AsSpan(HeaderSize + Metadata.Length));
        return bytes;
    }
}
