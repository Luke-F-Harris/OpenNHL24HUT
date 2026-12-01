namespace Hut.Extract.Archive;

/// <summary>
/// One loose file named in the list. Many files can share a chunk. The chunk holds a run of
/// blocks of 256 KiB unpacked; this file's blocks are the stretch <see cref="PackedStart"/> to
/// <see cref="PackedEnd"/> of the chunk's stored bytes (an end of 0 means the whole chunk),
/// and the file begins <see cref="InnerOffset"/> bytes into the unpacked blocks of that stretch.
/// </summary>
public sealed record LooseFile(string Name, long PackedStart, long PackedEnd, long InnerOffset, long Size, ChunkId Chunk);

/// <summary>
/// The list of loose files (R-009): the one chunk the asset <c>globals/chunkfilecollector</c>
/// points at. After a 16-byte header it holds a count (word at 12), the position of a table
/// (u64 at 16) and a table of 56-byte rows, all little-endian: name position, packed start,
/// packed end, position inside the unpacked blocks, size, then the 16-byte chunk identifier.
/// </summary>
public static class LooseFileList
{
    public const string CollectorAssetName = "globals/chunkfilecollector";

    private const int RowSize = 56;
    private const int BlockSize = 0x40000;

    /// <exception cref="ArchiveFormatException">The list is cut off or a row points outside it.</exception>
    public static IReadOnlyList<LooseFile> Parse(byte[] list)
    {
        var bytes = new ArchiveBytes(list, "loose-file list");
        var count = bytes.LittleU32(12);
        var tableAt = bytes.LittleU64(16);
        if (count > list.Length / RowSize)
        {
            throw new ArchiveFormatException($"loose-file list claims {count} files in {list.Length} bytes");
        }

        var files = new List<LooseFile>((int)count);
        for (var i = 0L; i < count; i++)
        {
            try
            {
                var row = checked((long)tableAt + (RowSize * i));
                files.Add(new LooseFile(
                    bytes.CString(checked((long)bytes.LittleU64(row))),
                    checked((long)bytes.LittleU64(row + 8)),
                    checked((long)bytes.LittleU64(row + 16)),
                    checked((long)bytes.LittleU64(row + 24)) % BlockSize,
                    checked((long)bytes.LittleU64(row + 32)),
                    ChunkId.FromBytes(bytes.Slice(row + 40, ChunkId.Size))));
            }
            catch (OverflowException e)
            {
                throw new ArchiveFormatException("a row of the loose-file list holds a number out of range", e);
            }
        }

        return files;
    }

    /// <summary>
    /// The collector asset does not name its list; the list's chunk identifier appears inside it
    /// as 16 bytes. This finds the one identifier in the unpacked collector that is a known chunk.
    /// </summary>
    /// <exception cref="ArchiveFormatException">None, or more than one, known identifier is inside.</exception>
    public static ChunkId FindListChunk(ReadOnlySpan<byte> collector, ChunkTable chunks)
    {
        ChunkId? found = null;
        for (var at = 0; at + ChunkId.Size <= collector.Length; at++)
        {
            var id = ChunkId.FromBytes(collector.Slice(at, ChunkId.Size));
            if (!chunks.Contains(id))
            {
                continue;
            }

            if (found is { } other && other != id)
            {
                throw new ArchiveFormatException("the chunk file collector names more than one known chunk");
            }

            found = id;
        }

        return found ?? throw new ArchiveFormatException("the chunk file collector names no known chunk");
    }

    /// <summary>
    /// The loose-file list of the game: the collector asset (the update layer's when both layers
    /// have one), the chunk it names, and that chunk parsed. Both are packed, so a
    /// <paramref name="decompressor"/> is needed for compressed blocks.
    /// </summary>
    /// <exception cref="ArchiveFormatException">Anything is missing or wrong, or a block needs an unpacker and there is none.</exception>
    public static IReadOnlyList<LooseFile> Load(ArchiveIndex index, ChunkTable chunks, IBlockDecompressor? decompressor)
    {
        Asset? collector = null;
        foreach (var result in index.ReadBundles(["globals.toc"]))
        {
            foreach (var asset in result.Bundle?.Assets ?? [])
            {
                if (asset.Kind == AssetKind.Ebx && asset.Name == CollectorAssetName)
                {
                    collector = asset;
                }
            }
        }

        if (collector is not { } found)
        {
            throw new ArchiveFormatException($"the asset '{CollectorAssetName}' is not in the archive");
        }

        var packed = index.Source.Read(found.Entry.Location, found.Entry.Offset, found.Entry.Size);
        var id = FindListChunk(BlockRun.Unpack(packed, decompressor), chunks);
        chunks.TryGet(id, out var entry);
        var list = BlockRun.Unpack(index.Source.Read(entry.Location, entry.Offset, entry.Size), decompressor);
        return Parse(list);
    }
}
