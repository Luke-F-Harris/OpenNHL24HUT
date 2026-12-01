namespace Hut.Extract.Archive;

/// <summary>One bundle with its block list and its assets.</summary>
public sealed record Bundle(
    ArchiveLayer Layer,
    string TocName,
    string Name,
    IReadOnlyList<ArchiveEntry> Entries,
    IReadOnlyList<Asset> Assets);

/// <summary>The outcome for one bundle: the bundle, or why it could not be read.</summary>
public sealed record BundleResult(ArchiveLayer Layer, string TocName, string BundleName, Bundle? Bundle, string? Error);

/// <summary>
/// The archive index of a game folder: every index file of both layers, and from them the
/// bundles and their assets (T-094). Later parts build on <see cref="OpenTocs"/> (chunk
/// table, T-095) and <see cref="Source"/> (reading and unpacking data, T-096).
/// </summary>
public sealed class ArchiveIndex(IArchiveSource source)
{
    /// <summary>The index files that hold the game's bundles, as listed by R-009; names are
    /// below the layer's folder.</summary>
    public static IReadOnlyList<string> DefaultTocNames { get; } =
    [
        "globals.toc", "globalsfull.toc", "contentsb.toc", "contentlaunchsb.toc",
        "worldssb.toc", "ui.toc", "movies.toc", "levels/game/game.toc",
    ];

    /// <summary>Layers in reading order: the update comes second so a reader that keeps the
    /// last entry of a name lets the update win.</summary>
    public static IReadOnlyList<ArchiveLayer> Layers { get; } = [ArchiveLayer.Base, ArchiveLayer.Update];

    public IArchiveSource Source => source;

    /// <summary>The index files that exist, layer by layer, in the order of <paramref name="names"/>
    /// (default <see cref="DefaultTocNames"/>); one a layer lacks is skipped.</summary>
    /// <exception cref="ArchiveFormatException">A file that exists is not an index file.</exception>
    public IEnumerable<TocFile> OpenTocs(IEnumerable<string>? names = null)
    {
        var wanted = (names ?? DefaultTocNames).ToList();
        foreach (var layer in Layers)
        {
            foreach (var name in wanted)
            {
                if (source.ReadToc(layer, name) is { } bytes)
                {
                    yield return TocFile.Parse(layer, name, bytes);
                }
            }
        }
    }

    /// <summary>Reads one bundle: its block list, then its record from the first block.</summary>
    /// <exception cref="ArchiveFormatException">Anything in it is wrong.</exception>
    public Bundle ReadBundle(TocFile toc, BundleRef bundle)
    {
        var entries = toc.ReadEntries(bundle);
        if (entries.Count == 0)
        {
            throw new ArchiveFormatException($"{toc.Layer} {toc.Name}: bundle '{bundle.Name}' has no blocks");
        }

        var first = entries[0];
        var record = source.Read(first.Location, first.Offset, first.Size);
        return new Bundle(toc.Layer, toc.Name, bundle.Name, entries, BundleRecord.Parse(entries, record));
    }

    /// <summary>The chunks of one bundle: each identifier with where its bytes are. The chunks are
    /// the last entries of the block list, after the named data and the resources.</summary>
    /// <exception cref="ArchiveFormatException">Anything in it is wrong.</exception>
    public IReadOnlyList<(ChunkId Id, ArchiveEntry Entry)> ReadBundleChunks(TocFile toc, BundleRef bundle)
    {
        var entries = toc.ReadEntries(bundle);
        if (entries.Count == 0)
        {
            throw new ArchiveFormatException($"{toc.Layer} {toc.Name}: bundle '{bundle.Name}' has no blocks");
        }

        var first = entries[0];
        var record = source.Read(first.Location, first.Offset, first.Size);
        var assets = BundleRecord.Parse(entries, record);
        var ids = BundleRecord.ChunkIds(record);
        var chunkAssets = assets.Where(a => a.Kind == AssetKind.Chunk).ToList();
        if (chunkAssets.Count != ids.Count)
        {
            throw new ArchiveFormatException($"{toc.Layer} {toc.Name}: bundle '{bundle.Name}' lists {chunkAssets.Count} chunks but {ids.Count} identifiers");
        }

        return ids.Select((id, i) => (id, chunkAssets[i].Entry)).ToList();
    }

    /// <summary>
    /// Every bundle of every index file, one at a time (the real game has about 150,000,
    /// so nothing is kept). A bundle that cannot be read comes back with its error instead of
    /// stopping the run, the way R-009's reader counted failures.
    /// </summary>
    public IEnumerable<BundleResult> ReadBundles(IEnumerable<string>? tocNames = null)
    {
        foreach (var toc in OpenTocs(tocNames))
        {
            foreach (var reference in toc.Bundles)
            {
                BundleResult result;
                try
                {
                    result = new BundleResult(toc.Layer, toc.Name, reference.Name, ReadBundle(toc, reference), null);
                }
                catch (ArchiveFormatException e)
                {
                    result = new BundleResult(toc.Layer, toc.Name, reference.Name, null, e.Message);
                }

                yield return result;
            }
        }
    }
}
