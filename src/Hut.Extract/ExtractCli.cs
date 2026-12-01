using Hut.Extract.Archive;

namespace Hut.Extract;

/// <summary>
/// The command line of hut-extract. Today only the diagnostic <c>index</c> exists (T-094);
/// T-098 adds the real command and may reshape this.
/// </summary>
public static class ExtractCli
{
    private const int SampleNames = 5;

    private const string Usage = """
        Usage: hut-extract index <game folder>

        index reads the archive index files of the game folder (read-only) and prints counts:
        index files, bundles, assets by kind, the distinct named assets, bundles that could not
        be read, and a few asset names. It writes nothing.
        """;

    /// <returns>0, or 1 when the command could not be carried out.</returns>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args is not ["index", var gameFolder])
        {
            error.WriteLine(Usage);
            return 1;
        }

        if (!Directory.Exists(gameFolder))
        {
            error.WriteLine($"The game folder '{gameFolder}' does not exist.");
            return 1;
        }

        using var source = new GameFolderSource(gameFolder);
        return Index(new ArchiveIndex(source), output, error);
    }

    /// <summary>Counts what the archive index holds and prints the totals.</summary>
    public static int Index(ArchiveIndex index, TextWriter output, TextWriter error)
    {
        var tocs = new List<string>();
        var bundles = 0;
        var failures = 0;
        var assetsByKind = new long[3];
        var distinct = new HashSet<(ArchiveLayer, AssetKind, string)>();
        var samples = new List<string>();

        try
        {
            foreach (var toc in index.OpenTocs())
            {
                tocs.Add($"{toc.Layer} {toc.Name}: {toc.BundleCount} bundles, {toc.ChunkCount} chunks");
            }

            foreach (var result in index.ReadBundles())
            {
                bundles++;
                if (result.Bundle is not { } bundle)
                {
                    failures++;
                    if (failures <= 3)
                    {
                        error.WriteLine($"Could not read bundle '{result.BundleName}' of {result.Layer} {result.TocName}: {result.Error}");
                    }

                    continue;
                }

                foreach (var asset in bundle.Assets)
                {
                    assetsByKind[(int)asset.Kind]++;
                    if (asset.Kind != AssetKind.Chunk && distinct.Add((bundle.Layer, asset.Kind, asset.Name)) && samples.Count < SampleNames)
                    {
                        samples.Add(asset.Name);
                    }
                }
            }
        }
        catch (ArchiveFormatException e)
        {
            error.WriteLine($"The archive index could not be read: {e.Message}");
            return 1;
        }

        output.WriteLine($"Index files: {tocs.Count}");
        foreach (var line in tocs)
        {
            output.WriteLine($"  {line}");
        }

        output.WriteLine($"Bundles: {bundles}, failed: {failures}");
        output.WriteLine($"Entries: named data {assetsByKind[(int)AssetKind.Ebx]}, resources {assetsByKind[(int)AssetKind.Res]}, chunks {assetsByKind[(int)AssetKind.Chunk]}");
        output.WriteLine($"Distinct named assets (layer, kind, name): {distinct.Count}");
        output.WriteLine($"Sample names: {string.Join(", ", samples)}");
        return failures == 0 ? 0 : 1;
    }
}
