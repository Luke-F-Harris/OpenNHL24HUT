using Hut.Extract.Archive;

namespace Hut.Extract;

/// <summary>
/// The command line of hut-extract. Today only the diagnostics <c>index</c> (T-094) and
/// <c>chunks</c> (T-095) exist; T-098 adds the real command and may reshape this.
/// </summary>
public static class ExtractCli
{
    private const int SampleNames = 5;

    private const string Usage = """
        Usage: hut-extract index <game folder>
               hut-extract chunks <game folder> <file name> [--list <loose-file list>]

        index reads the archive index files of the game folder (read-only) and prints counts:
        index files, bundles, assets by kind, the distinct named assets, bundles that could not
        be read, and a few asset names. It writes nothing.

        chunks finds the blocks that make up one loose file of the game, for example
        gamemodes/database/t3db/nhl_game.db, and prints their count and sizes (stored and
        unpacked), the chunk they are in and which layer it comes from. It unpacks nothing and
        writes nothing. The list of loose files is itself packed with Oodle: until unpacking
        exists (T-096) give it, already unpacked, with --list <file>.
        """;

    /// <returns>0, or 1 when the command could not be carried out.</returns>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        string? gameFolder = args switch
        {
            ["index", var folder] => folder,
            ["chunks", var folder, _] => folder,
            ["chunks", var folder, _, "--list", _] => folder,
            _ => null,
        };
        if (gameFolder is null)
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
        var index = new ArchiveIndex(source);
        if (args[0] == "index")
        {
            return Index(index, output, error);
        }

        byte[]? list = null;
        if (args is [_, _, _, "--list", var listPath])
        {
            if (!File.Exists(listPath))
            {
                error.WriteLine($"The list file '{listPath}' does not exist.");
                return 1;
            }

            list = File.ReadAllBytes(listPath);
        }

        return Chunks(index, args[2], list, null, output, error);
    }

    /// <summary>
    /// Finds the blocks of one loose file and prints their count and sizes. The loose-file list is
    /// <paramref name="list"/> (already unpacked) or, when null, read from the archive, which needs a
    /// <paramref name="decompressor"/> for its compressed blocks.
    /// </summary>
    public static int Chunks(ArchiveIndex index, string fileName, byte[]? list, IBlockDecompressor? decompressor, TextWriter output, TextWriter error)
    {
        try
        {
            var chunks = ChunkTable.Build(index);
            output.WriteLine($"Chunk table: {chunks.Count} chunks ({chunks.FromIndexFiles} index file rows, {chunks.FromBundles} bundle rows; {chunks.Replaced} replaced, {chunks.ReplacedByUpdate} of them by the update layer; {chunks.FailedBundles} bundles failed)");
            var files = list is null ? LooseFileList.Load(index, chunks, decompressor) : LooseFileList.Parse(list);
            output.WriteLine($"Loose files listed: {files.Count}");
            var file = files.LastOrDefault(f => f.Name == fileName);
            if (file is null)
            {
                error.WriteLine($"The file '{fileName}' is not in the loose-file list.");
                return 1;
            }

            var found = FileChunks.Locate(index.Source, chunks, file);
            output.WriteLine($"File: {file.Name}, {file.Size} bytes");
            output.WriteLine($"Chunk {file.Chunk}: {found.Chunk.Size} bytes stored in {found.Chunk.Location} at {found.Chunk.Offset} ({found.Chunk.Location.Layer} layer)");
            output.WriteLine($"Stored stretch: {found.Stored.Size} bytes at {found.Stored.Offset}; the file starts {file.InnerOffset} bytes into the unpacked blocks");
            output.WriteLine($"Blocks: {found.BlockCount}, packed {found.PackedBytes} bytes, unpacked {found.UnpackedBytes} bytes");
            output.WriteLine($"Compression codes: {string.Join(", ", found.Blocks.GroupBy(b => b.Code).OrderBy(g => g.Key).Select(g => $"0x{g.Key:x} x {g.Count()}"))}");
            return 0;
        }
        catch (ArchiveFormatException e)
        {
            error.WriteLine($"The chunks could not be found: {e.Message}");
            return 1;
        }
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
