using System.Buffers.Binary;
using System.Globalization;

namespace Hut.Extract.Archive;

/// <summary>
/// The 16-byte identifier of a chunk. In a bundle record and in a loose-file list it is
/// stored in reading order; in an index file's chunk table the bytes are stored reversed
/// (R-009), so <see cref="FromReversed"/> turns them around first and both kinds of
/// identifier compare equal.
/// </summary>
public readonly record struct ChunkId(ulong High, ulong Low)
{
    public const int Size = 16;

    public static ChunkId FromBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != Size)
        {
            throw new ArgumentException("a chunk identifier has 16 bytes", nameof(bytes));
        }

        return new ChunkId(
            BinaryPrimitives.ReadUInt64BigEndian(bytes),
            BinaryPrimitives.ReadUInt64BigEndian(bytes[8..]));
    }

    public static ChunkId FromReversed(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != Size)
        {
            throw new ArgumentException("a chunk identifier has 16 bytes", nameof(bytes));
        }

        Span<byte> turned = stackalloc byte[Size];
        bytes.CopyTo(turned);
        turned.Reverse();
        return FromBytes(turned);
    }

    public override string ToString() =>
        High.ToString("x16", CultureInfo.InvariantCulture) + Low.ToString("x16", CultureInfo.InvariantCulture);
}
