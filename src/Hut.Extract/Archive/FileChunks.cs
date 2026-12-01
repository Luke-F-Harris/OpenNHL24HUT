namespace Hut.Extract.Archive;

/// <summary>Where one loose file's bytes are, found without unpacking anything (<see cref="Unpack"/> unpacks them).</summary>
/// <param name="File">The file's row in the loose-file list.</param>
/// <param name="Chunk">Where the chunk's stored bytes are (the update layer's, when it overrides).</param>
/// <param name="Stored">The stretch of the data file holding this file's blocks.</param>
/// <param name="Blocks">The headers of those blocks.</param>
public sealed record FileChunks(LooseFile File, ArchiveEntry Chunk, ArchiveEntry Stored, IReadOnlyList<BlockHeader> Blocks)
{
    /// <summary>How many blocks hold the file (what a file's "chunks" count).</summary>
    public int BlockCount => Blocks.Count;

    public long PackedBytes => Blocks.Sum(b => b.PackedSize);

    public long UnpackedBytes => Blocks.Sum(b => b.RawSize);

    /// <summary>Finds the file's blocks: its chunk, then the stored stretch, then the block headers.</summary>
    /// <exception cref="ArchiveFormatException">The chunk is unknown, the stretch lies outside it, or the blocks cannot hold the file.</exception>
    public static FileChunks Locate(IArchiveSource source, ChunkTable chunks, LooseFile file)
    {
        if (!chunks.TryGet(file.Chunk, out var chunk))
        {
            throw new ArchiveFormatException($"'{file.Name}' is in chunk {file.Chunk}, which the archive does not list");
        }

        ArchiveEntry stored;
        if (file.PackedEnd == 0)
        {
            stored = chunk;
        }
        else
        {
            if (file.PackedStart < 0 || file.PackedEnd <= file.PackedStart || file.PackedEnd > chunk.Size)
            {
                throw new ArchiveFormatException(
                    $"'{file.Name}': packed range {file.PackedStart}..{file.PackedEnd} is outside its chunk of {chunk.Size} bytes");
            }

            stored = new ArchiveEntry(chunk.Location, chunk.Offset + file.PackedStart, file.PackedEnd - file.PackedStart);
        }

        var blocks = BlockRun.Scan(source.Read(stored.Location, stored.Offset, stored.Size));
        var found = new FileChunks(file, chunk, stored, blocks);
        if (found.UnpackedBytes < file.InnerOffset + file.Size)
        {
            throw new ArchiveFormatException(
                $"'{file.Name}': its blocks unpack to {found.UnpackedBytes} bytes, fewer than it needs ({file.InnerOffset + file.Size})");
        }

        return found;
    }

    /// <summary>
    /// The file's own bytes: its blocks unpacked (stored blocks are copied, others go to
    /// <paramref name="decompressor"/>), then the stretch from the file's inner offset, as long as the
    /// file. This is what T-097 and T-098 read the databases from.
    /// </summary>
    /// <exception cref="ArchiveFormatException">A block needs an unpacker and there is none, or unpacks wrongly.</exception>
    public byte[] Unpack(IArchiveSource source, IBlockDecompressor? decompressor)
    {
        var run = BlockRun.Unpack(source.Read(Stored.Location, Stored.Offset, Stored.Size), decompressor);
        return run.AsSpan((int)File.InnerOffset, (int)File.Size).ToArray();
    }
}
