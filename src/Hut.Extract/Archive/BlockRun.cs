using System.Buffers.Binary;

namespace Hut.Extract.Archive;

/// <summary>The header of one packed block: its unpacked size, the compression code and the packed size.</summary>
public readonly record struct BlockHeader(long RawSize, int Code, long PackedSize);

/// <summary>What something outside this library does to compressed blocks. T-096 supplies the real
/// one (Oodle); tests supply a stand-in.</summary>
public interface IBlockDecompressor
{
    /// <summary>The unpacked bytes of one compressed block; <paramref name="rawSize"/> is how many to expect.</summary>
    byte[] Decompress(int code, byte[] packed, int rawSize);
}

/// <summary>
/// A run of packed blocks, each led by an 8-byte header (R-009): the unpacked size in the
/// low three bytes of a big-endian word, a compression code byte (0 means stored as is), then
/// two bytes of packed size, extended by the low four bits of the byte after the code.
/// Reading the headers only (<see cref="Scan"/>) needs no unpacking.
/// </summary>
public static class BlockRun
{
    public const int HeaderSize = 8;

    /// <summary>Walks the headers of a run and checks that the blocks end exactly at its end.</summary>
    /// <exception cref="ArchiveFormatException">A header is cut off or a block runs past the end.</exception>
    public static IReadOnlyList<BlockHeader> Scan(ReadOnlySpan<byte> run)
    {
        var blocks = new List<BlockHeader>();
        var at = 0;
        while (at < run.Length)
        {
            if (run.Length - at < HeaderSize)
            {
                throw new ArchiveFormatException($"a block header at {at} is cut off");
            }

            var raw = BinaryPrimitives.ReadUInt32BigEndian(run[at..]) & 0x00FFFFFFu;
            var code = run[at + 4];
            var packed = BinaryPrimitives.ReadUInt16BigEndian(run[(at + 6)..]) | ((long)(run[at + 5] & 0x0F) << 16);
            at += HeaderSize;
            if (packed > run.Length - at)
            {
                throw new ArchiveFormatException($"a block at {at - HeaderSize} runs past the end of its run");
            }

            blocks.Add(new BlockHeader(raw, code, packed));
            at += (int)packed;
        }

        return blocks;
    }

    /// <summary>Unpacks a whole run: stored blocks are copied, others go to <paramref name="decompressor"/>.</summary>
    /// <exception cref="ArchiveFormatException">A block needs an unpacker and none was given, or it unpacks to the wrong size.</exception>
    public static byte[] Unpack(byte[] run, IBlockDecompressor? decompressor)
    {
        using var output = new MemoryStream();
        var at = 0;
        foreach (var block in Scan(run))
        {
            at += HeaderSize;
            var packed = run.AsSpan(at, (int)block.PackedSize).ToArray();
            at += (int)block.PackedSize;
            if (block.Code == 0)
            {
                output.Write(packed);
                continue;
            }

            if (decompressor is null)
            {
                throw new ArchiveFormatException(
                    $"a block is compressed (code 0x{block.Code:x}) and no unpacker is available (unpacking is T-096)");
            }

            var data = decompressor.Decompress(block.Code, packed, (int)block.RawSize);
            if (data.Length != block.RawSize)
            {
                throw new ArchiveFormatException($"a block unpacked to {data.Length} bytes, expected {block.RawSize}");
            }

            output.Write(data);
        }

        return output.ToArray();
    }
}
