namespace Hut.Extract.Archive;

/// <summary>The three kinds of entry in a bundle.</summary>
public enum AssetKind
{
    /// <summary>A data object, named (the "ebx" assets).</summary>
    Ebx,

    /// <summary>A resource, named and typed (the "res" assets).</summary>
    Res,

    /// <summary>A chunk: no name, only a position; its identifier is read in T-095.</summary>
    Chunk,
}

/// <summary>One asset of a bundle with where its stored bytes are.</summary>
/// <param name="Kind">Which table of the bundle record it came from.</param>
/// <param name="Name">The asset's path-like name; empty for chunks.</param>
/// <param name="OriginalSize">The size after unpacking as the record states it; 0 for chunks.</param>
/// <param name="ResourceType">The resource type number, only for <see cref="AssetKind.Res"/>.</param>
/// <param name="Entry">Location, offset and stored (packed) size.</param>
public readonly record struct Asset(AssetKind Kind, string Name, uint OriginalSize, uint? ResourceType, ArchiveEntry Entry);

/// <summary>
/// The record at the start of a bundle: the first block of its list, stored unpacked
/// (R-009). Little-endian. A header of eight words (word 1 the total, then the counts of
/// named data, resources and chunks, then the offset of the name text), then a 20-byte
/// row per asset, then name offset and size per named asset, then the type per resource.
/// The assets' own blocks follow the record in the block list in the same order: named
/// data, resources, chunks.
/// </summary>
public static class BundleRecord
{
    private const int HeaderWords = 8;
    private const int FirstRowAt = 36;
    private const int RowSize = 20;

    /// <param name="entries">The block list from <see cref="TocFile.ReadEntries"/>; the first
    /// is the record itself.</param>
    /// <param name="record">The bytes of the record, as read from that first entry.</param>
    public static IReadOnlyList<Asset> Parse(IReadOnlyList<ArchiveEntry> entries, byte[] record)
    {
        if (entries.Count == 0)
        {
            throw new ArchiveFormatException("a bundle has no block list");
        }

        var bytes = new ArchiveBytes(record, "bundle record");
        if (record.Length < 4 + (4 * HeaderWords))
        {
            throw new ArchiveFormatException("bundle record is shorter than its header");
        }

        var total = bytes.LittleU32(8);
        var ebx = bytes.LittleU32(12);
        var res = bytes.LittleU32(16);
        var chunk = bytes.LittleU32(20);
        var strings = bytes.LittleU32(24);
        if (total != entries.Count - 1 || total != (ulong)ebx + res + chunk)
        {
            throw new ArchiveFormatException(
                $"bundle record counts disagree: total {total}, {ebx} + {res} + {chunk}, {entries.Count - 1} blocks");
        }

        var assets = new List<Asset>((int)total);
        var namedAt = FirstRowAt + ((long)RowSize * total);
        var typesAt = namedAt + (8L * (ebx + res));
        for (var i = 0L; i < ebx + res; i++)
        {
            var nameAt = bytes.LittleU32(namedAt + (8 * i));
            var size = bytes.LittleU32(namedAt + (8 * i) + 4);
            var name = bytes.CString(4L + strings + nameAt);
            var isRes = i >= ebx;
            assets.Add(new Asset(
                isRes ? AssetKind.Res : AssetKind.Ebx,
                name,
                size,
                isRes ? bytes.LittleU32(typesAt + (4 * (i - ebx))) : null,
                entries[(int)(1 + i)]));
        }

        for (var i = 0L; i < chunk; i++)
        {
            assets.Add(new Asset(AssetKind.Chunk, string.Empty, 0, null, entries[(int)(1 + ebx + res + i)]));
        }

        return assets;
    }

    /// <summary>
    /// The identifiers of a bundle's chunks, in order (the same order as the chunk blocks of its
    /// block list). They follow the type numbers and a 24-byte row per resource, one 24-byte row
    /// per chunk, the identifier first, in reading order.
    /// </summary>
    public static IReadOnlyList<ChunkId> ChunkIds(byte[] record)
    {
        var bytes = new ArchiveBytes(record, "bundle record");
        if (record.Length < 4 + (4 * HeaderWords))
        {
            throw new ArchiveFormatException("bundle record is shorter than its header");
        }

        var total = bytes.LittleU32(8);
        var ebx = bytes.LittleU32(12);
        var res = bytes.LittleU32(16);
        var chunk = bytes.LittleU32(20);
        if (total != (ulong)ebx + res + chunk)
        {
            throw new ArchiveFormatException($"bundle record counts disagree: total {total}, {ebx} + {res} + {chunk}");
        }

        var at = FirstRowAt + ((long)RowSize * total) + (8L * (ebx + res)) + (28L * res);
        var ids = new List<ChunkId>((int)chunk);
        for (var i = 0L; i < chunk; i++)
        {
            ids.Add(ChunkId.FromBytes(bytes.Slice(at + (24 * i), ChunkId.Size)));
        }

        return ids;
    }
}
