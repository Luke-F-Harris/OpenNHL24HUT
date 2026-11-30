using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Hut.Blaze;

/// <summary>What <see cref="FrameReader.TryRead"/> found.</summary>
public enum FrameStatus
{
    NeedMore,
    Ready,
    Invalid,
}

/// <summary>
/// Cuts the bytes of one connection into packets. Reads may end anywhere: append each
/// one, then call <see cref="TryRead"/> until it no longer returns
/// <see cref="FrameStatus.Ready"/>.
/// </summary>
public sealed class FrameReader
{
    private readonly int _maxPacketBytes;
    private readonly List<byte> _pending = [];

    /// <param name="maxPacketBytes">The largest packet accepted, header included.</param>
    public FrameReader(int maxPacketBytes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxPacketBytes, Frame.HeaderSize);
        _maxPacketBytes = maxPacketBytes;
    }

    /// <summary>
    /// Why the stream cannot be read, or null. Nothing marks where a packet starts, so
    /// after an error the connection has to be closed.
    /// </summary>
    public string? Error { get; private set; }

    /// <summary>
    /// The bytes received that no packet was made of: the start of one, or after an
    /// error what was refused. For logging.
    /// </summary>
    public byte[] Pending => [.. _pending];

    public void Append(ReadOnlySpan<byte> received)
    {
        if (Error is null)
        {
            _pending.AddRange(received);
        }
    }

    public FrameStatus TryRead(out Frame? frame)
    {
        frame = null;
        if (Error is not null)
        {
            return FrameStatus.Invalid;
        }

        // The two lengths come first, so an oversized packet is refused before it is kept.
        if (_pending.Count < 6)
        {
            return FrameStatus.NeedMore;
        }

        var start = CollectionsMarshal.AsSpan(_pending);
        var body = BinaryPrimitives.ReadUInt32BigEndian(start);
        int metadata = BinaryPrimitives.ReadUInt16BigEndian(start[4..]);
        var total = (long)Frame.HeaderSize + metadata + body;
        if (total > _maxPacketBytes)
        {
            Error = $"a packet of {total} bytes is announced; the limit is {_maxPacketBytes}";
            return FrameStatus.Invalid;
        }

        if (_pending.Count < total)
        {
            return FrameStatus.NeedMore;
        }

        // A copy: the frame must not change when more bytes arrive.
        var packet = start[..(int)total].ToArray();
        _pending.RemoveRange(0, packet.Length);
        var header = packet.AsSpan(0, Frame.HeaderSize);
        frame = new Frame(
            BinaryPrimitives.ReadUInt16BigEndian(header[6..]),
            BinaryPrimitives.ReadUInt16BigEndian(header[8..]),
            (header[10] << 16) | BinaryPrimitives.ReadUInt16BigEndian(header[11..]),
            (FrameKind)(header[13] >> 5),
            (byte)(header[13] & 31),
            packet.AsMemory(Frame.HeaderSize, metadata),
            packet.AsMemory(Frame.HeaderSize + metadata),
            BinaryPrimitives.ReadUInt16BigEndian(header[14..]));
        return FrameStatus.Ready;
    }
}
