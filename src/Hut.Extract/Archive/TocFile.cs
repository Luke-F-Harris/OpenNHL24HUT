namespace Hut.Extract.Archive;

/// <summary>One line of an index file's bundle table: the bundle's name, its size and where
/// its block list starts inside the index file's body.</summary>
public readonly record struct BundleRef(string Name, uint Size, long Offset);

/// <summary>
/// One index file (".toc") read into memory. Layout (R-009): the marker <c>00 D1 CE 01</c>,
/// then the body from 0x22C, all numbers big-endian. The body starts with twelve 32-bit
/// header words giving the offsets and counts of the bundle table (16 bytes per bundle:
/// name, size, offset) and of the chunk table (read by T-095, which uses the internal
/// members below). When bit 4 of the flags word is set, names are Huffman-coded.
/// </summary>
public sealed class TocFile
{
    public const int BodyStart = 0x22C;
    private const int MaxNameLength = 1024;
    private static readonly byte[] Marker = [0x00, 0xD1, 0xCE, 0x01];

    private readonly ArchiveBytes body;
    private readonly uint namesAt;
    private readonly int[]? huffmanNodes;

    private TocFile(ArchiveLayer layer, string name, byte[] bytes)
    {
        Layer = layer;
        Name = name;
        var label = $"{layer} {name}";
        if (bytes.Length < BodyStart + 60 || !bytes.AsSpan(0, 4).SequenceEqual(Marker))
        {
            throw new ArchiveFormatException($"{label}: not an index file (marker or length wrong)");
        }

        body = new ArchiveBytes(bytes.AsMemory(BodyStart), label);
        BundleTableAt = body.BigU32(4);
        BundleCount = checked((int)body.BigU32(8));
        ChunkMapAt = body.BigU32(12);
        ChunkTableAt = body.BigU32(16);
        ChunkCount = checked((int)body.BigU32(20));
        ChunkEntriesAt = body.BigU32(24);
        namesAt = body.BigU32(32);
        var flags = body.BigU32(44);

        if ((flags & 4) != 0)
        {
            var tableWords = checked((int)body.BigU32(52));
            var tableAt = body.BigU32(56);
            huffmanNodes = new int[tableWords];
            for (var i = 0; i < tableWords; i++)
            {
                huffmanNodes[i] = body.BigI32(tableAt + (4L * i));
            }
        }

        // The count is only a claim: check it against the file before reserving memory for it.
        if (16L * BundleCount > Math.Max(0, body.Length - (long)BundleTableAt))
        {
            throw new ArchiveFormatException($"{label}: claims {BundleCount} bundles, more than the file can hold");
        }

        var bundles = new List<BundleRef>(BundleCount);
        for (var i = 0; i < BundleCount; i++)
        {
            var at = BundleTableAt + (16L * i);
            bundles.Add(new BundleRef(ReadName(body.BigU32(at)), body.BigU32(at + 4), checked((long)body.BigU64(at + 8))));
        }

        Bundles = bundles;
    }

    public ArchiveLayer Layer { get; }

    /// <summary>The file name below the layer's folder, with forward slashes, for example <c>ui.toc</c>.</summary>
    public string Name { get; }

    public IReadOnlyList<BundleRef> Bundles { get; }

    public int BundleCount { get; }

    /// <summary>How many chunks the chunk table lists (see <see cref="ReadChunkTable"/>).</summary>
    public int ChunkCount { get; }

    internal uint BundleTableAt { get; }

    internal uint ChunkMapAt { get; }

    internal uint ChunkTableAt { get; }

    internal uint ChunkEntriesAt { get; }

    /// <summary>The body (from 0x22C) for the readers of the chunk table.</summary>
    internal ArchiveBytes Body => body;

    /// <exception cref="ArchiveFormatException">The bytes are not an index file.</exception>
    public static TocFile Parse(ArchiveLayer layer, string name, byte[] bytes)
    {
        try
        {
            return new TocFile(layer, name, bytes);
        }
        catch (OverflowException e)
        {
            throw new ArchiveFormatException($"{layer} {name}: a count is out of range", e);
        }
    }

    /// <summary>
    /// The block list of one bundle: (location, offset, size) for the bundle record first,
    /// then for each of its assets. A flag byte per pair says whether a new four-byte
    /// location comes first; otherwise the previous location still applies.
    /// </summary>
    public IReadOnlyList<ArchiveEntry> ReadEntries(BundleRef bundle)
    {
        var flagsAt = body.BigU32(bundle.Offset + 8);
        var count = checked((int)body.BigU32(bundle.Offset + 12));
        var pairsAt = body.BigU32(bundle.Offset + 16);
        var flags = body.Slice(bundle.Offset + flagsAt, count);
        var at = bundle.Offset + pairsAt;
        DataLocation? location = null;
        var entries = new List<ArchiveEntry>(count);
        foreach (var flag in flags)
        {
            if (flag != 0)
            {
                location = new DataLocation(body.BigU32(at));
                at += 4;
            }

            if (location is not { } current)
            {
                throw new ArchiveFormatException($"{Layer} {Name}: bundle '{bundle.Name}' starts without a location");
            }

            entries.Add(new ArchiveEntry(current, body.BigU32(at), body.BigU32(at + 4)));
            at += 8;
        }

        return entries;
    }

    /// <summary>
    /// The chunk table: 20 bytes per row, the identifier stored reversed, then a word that, times
    /// four from the start of the entry area, gives the place of a 12-byte entry (location,
    /// offset, size).
    /// </summary>
    public IEnumerable<(ChunkId Id, ArchiveEntry Entry)> ReadChunkTable()
    {
        for (var i = 0; i < ChunkCount; i++)
        {
            var at = ChunkTableAt + (20L * i);
            var id = ChunkId.FromReversed(body.Slice(at, ChunkId.Size));
            var entryAt = ChunkEntriesAt + (4L * (body.BigU32(at + 16) & 0x00FFFFFF));
            yield return (id, new ArchiveEntry(new DataLocation(body.BigU32(entryAt)), body.BigU32(entryAt + 4), body.BigU32(entryAt + 8)));
        }
    }

    private string ReadName(uint at)
    {
        if (huffmanNodes is null)
        {
            return body.CString(namesAt + (long)at);
        }

        // The tree is a table of 32-bit words: node n has its two children at words 2n and
        // 2n+1; a negative word is a leaf holding -(character + 1); the last node is the
        // root. The names are one bit string, read from the lowest bit of each word, and
        // every name ends with the character 0. "at" is a bit position.
        var name = new System.Text.StringBuilder();
        long bit = at;
        while (true)
        {
            var node = (huffmanNodes.Length / 2) - 1;
            while (node >= 0)
            {
                var word = body.BigU32(namesAt + ((bit / 32) * 4));
                var child = (node * 2) + (int)((word >> (int)(bit % 32)) & 1);
                if (child >= huffmanNodes.Length)
                {
                    throw new ArchiveFormatException($"{Layer} {Name}: name tree points outside itself");
                }

                node = huffmanNodes[child];
                bit++;
            }

            var character = -1 - node;
            if (character == 0)
            {
                return name.ToString();
            }

            if (name.Length >= MaxNameLength)
            {
                throw new ArchiveFormatException($"{Layer} {Name}: a bundle name has no end");
            }

            name.Append((char)character);
        }
    }
}
