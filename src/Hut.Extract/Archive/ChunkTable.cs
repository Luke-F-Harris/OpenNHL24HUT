namespace Hut.Extract.Archive;

/// <summary>
/// Every chunk of the game by identifier, and where its stored bytes are (R-009, "Recommended
/// extraction method"). Two places name chunks: the chunk table of each index file, and the
/// chunk rows inside each bundle's record. Index files are read base layer first, update
/// second, and within one file its table before its bundles; a later entry for an identifier
/// replaces an earlier one. That is how the update layer overrides the installed game.
/// </summary>
public sealed class ChunkTable
{
    private readonly Dictionary<ChunkId, ArchiveEntry> entries = [];

    /// <summary>Distinct identifiers.</summary>
    public int Count => entries.Count;

    /// <summary>Entries read from index file chunk tables, counting every row.</summary>
    public long FromIndexFiles { get; private set; }

    /// <summary>Entries read from bundle records, counting every row.</summary>
    public long FromBundles { get; private set; }

    /// <summary>How many times an entry replaced an earlier one for the same identifier.</summary>
    public long Replaced { get; private set; }

    /// <summary>How many of those replacements were an update layer entry over a base layer one.</summary>
    public long ReplacedByUpdate { get; private set; }

    /// <summary>Bundles whose record could not be read (their chunks are missing from the table).</summary>
    public int FailedBundles { get; private set; }

    public bool TryGet(ChunkId id, out ArchiveEntry entry) => entries.TryGetValue(id, out entry);

    public bool Contains(ChunkId id) => entries.ContainsKey(id);

    /// <summary>Reads both layers of the archive.</summary>
    /// <exception cref="ArchiveFormatException">An index file is not an index file.</exception>
    public static ChunkTable Build(ArchiveIndex index, IEnumerable<string>? tocNames = null)
    {
        var table = new ChunkTable();
        foreach (var toc in index.OpenTocs(tocNames))
        {
            foreach (var (id, entry) in toc.ReadChunkTable())
            {
                table.FromIndexFiles++;
                table.Set(id, entry);
            }

            foreach (var reference in toc.Bundles)
            {
                IReadOnlyList<(ChunkId Id, ArchiveEntry Entry)> found;
                try
                {
                    found = index.ReadBundleChunks(toc, reference);
                }
                catch (ArchiveFormatException)
                {
                    table.FailedBundles++;
                    continue;
                }

                foreach (var (id, entry) in found)
                {
                    table.FromBundles++;
                    table.Set(id, entry);
                }
            }
        }

        return table;
    }

    /// <summary>Adds an entry; one for an identifier already present replaces it.</summary>
    public void Set(ChunkId id, ArchiveEntry entry)
    {
        if (entries.TryGetValue(id, out var old))
        {
            Replaced++;
            if (old.Location.Layer == ArchiveLayer.Base && entry.Location.Layer == ArchiveLayer.Update)
            {
                ReplacedByUpdate++;
            }
        }

        entries[id] = entry;
    }
}
