using System.Buffers.Binary;

namespace Hut.Extract.Archive;

/// <summary>Bounds-checked number reading over a byte block; a short read is an
/// <see cref="ArchiveFormatException"/>, never an index error.</summary>
internal readonly struct ArchiveBytes(ReadOnlyMemory<byte> data, string what)
{
    public int Length => data.Length;

    public ReadOnlySpan<byte> Slice(long at, long count)
    {
        if (at < 0 || count < 0 || at + count > data.Length)
        {
            throw new ArchiveFormatException($"{what}: {count} bytes at {at} lie outside the {data.Length} bytes of the file");
        }

        return data.Span.Slice((int)at, (int)count);
    }

    public uint BigU32(long at) => BinaryPrimitives.ReadUInt32BigEndian(Slice(at, 4));

    public int BigI32(long at) => BinaryPrimitives.ReadInt32BigEndian(Slice(at, 4));

    public ulong BigU64(long at) => BinaryPrimitives.ReadUInt64BigEndian(Slice(at, 8));

    public uint LittleU32(long at) => BinaryPrimitives.ReadUInt32LittleEndian(Slice(at, 4));

    public ulong LittleU64(long at) => BinaryPrimitives.ReadUInt64LittleEndian(Slice(at, 8));

    /// <summary>The text from <paramref name="at"/> up to the next zero byte, one byte per character.</summary>
    public string CString(long at)
    {
        if (at < 0 || at >= data.Length)
        {
            throw new ArchiveFormatException($"{what}: text starts at {at}, outside the {data.Length} bytes of the file");
        }

        var span = data.Span[(int)at..];
        var end = span.IndexOf((byte)0);
        if (end < 0)
        {
            throw new ArchiveFormatException($"{what}: text at {at} has no end");
        }

        return System.Text.Encoding.Latin1.GetString(span[..end]);
    }
}
