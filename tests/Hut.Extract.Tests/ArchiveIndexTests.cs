using System.Buffers.Binary;
using Hut.Extract.Archive;

namespace Hut.Extract.Tests;

public class DataLocationTests
{
    [Fact]
    public void Decodes_layer_package_and_file()
    {
        var update = new DataLocation(MadeUp.Location(ArchiveLayer.Update, 3, 12));
        Assert.Equal(ArchiveLayer.Update, update.Layer);
        Assert.Equal(3, update.InstallPackage);
        Assert.Equal(12, update.FileNumber);

        var basic = new DataLocation(MadeUp.Location(ArchiveLayer.Base, 1, 0));
        Assert.Equal(ArchiveLayer.Base, basic.Layer);
    }
}

public class TocFileTests
{
    private static readonly MadeUp.Block[] NoBlocks = [];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reads_bundle_names_sizes_and_offsets(bool huffman)
    {
        var bytes = MadeUp.Toc(
            [
                new("win32/alpha", 100, NoBlocks),
                new("levels/beta_2", 2000, NoBlocks),
                new("x", 3, NoBlocks),
            ],
            huffman,
            chunkCount: 7);

        var toc = TocFile.Parse(ArchiveLayer.Update, "ui.toc", bytes);

        Assert.Equal(ArchiveLayer.Update, toc.Layer);
        Assert.Equal("ui.toc", toc.Name);
        Assert.Equal(3, toc.BundleCount);
        Assert.Equal(7, toc.ChunkCount);
        Assert.Equal(["win32/alpha", "levels/beta_2", "x"], toc.Bundles.Select(b => b.Name));
        Assert.Equal([100u, 2000u, 3u], toc.Bundles.Select(b => b.Size));
        Assert.All(toc.Bundles, b => Assert.True(b.Offset > 0));
    }

    [Fact]
    public void A_location_applies_until_the_next_flagged_pair()
    {
        var first = MadeUp.Location(ArchiveLayer.Base, 1, 2);
        var second = MadeUp.Location(ArchiveLayer.Update, 2, 5);
        var bytes = MadeUp.Toc(
            [
                new("b", 1, [new(first, 10, 20), new(null, 30, 40), new(second, 50, 60), new(null, 70, 80)]),
            ],
            huffman: false);

        var toc = TocFile.Parse(ArchiveLayer.Base, "globals.toc", bytes);
        var entries = toc.ReadEntries(toc.Bundles[0]);

        Assert.Equal(4, entries.Count);
        Assert.Equal(new ArchiveEntry(new DataLocation(first), 10, 20), entries[0]);
        Assert.Equal(new ArchiveEntry(new DataLocation(first), 30, 40), entries[1]);
        Assert.Equal(new ArchiveEntry(new DataLocation(second), 50, 60), entries[2]);
        Assert.Equal(new ArchiveEntry(new DataLocation(second), 70, 80), entries[3]);
    }

    [Fact]
    public void Block_list_without_a_first_location_is_refused()
    {
        var bytes = MadeUp.Toc([new("b", 1, [new(null, 10, 20)])], huffman: false);
        var toc = TocFile.Parse(ArchiveLayer.Base, "a.toc", bytes);

        Assert.Throws<ArchiveFormatException>(() => toc.ReadEntries(toc.Bundles[0]));
    }

    [Fact]
    public void Wrong_marker_is_refused()
    {
        var bytes = MadeUp.Toc([new("b", 1, NoBlocks)], huffman: false);
        bytes[0] = 0x42;

        Assert.Throws<ArchiveFormatException>(() => TocFile.Parse(ArchiveLayer.Base, "a.toc", bytes));
    }

    [Fact]
    public void Short_file_is_refused()
    {
        Assert.Throws<ArchiveFormatException>(() => TocFile.Parse(ArchiveLayer.Base, "a.toc", [0x00, 0xD1, 0xCE, 0x01]));
    }

    [Fact]
    public void Cut_off_file_is_refused_not_an_index_error()
    {
        var bytes = MadeUp.Toc([new("a-long-bundle-name", 1, NoBlocks), new("b", 2, NoBlocks)], huffman: false);
        var cut = bytes[..(TocFile.BodyStart + 70)];

        Assert.Throws<ArchiveFormatException>(() => TocFile.Parse(ArchiveLayer.Base, "a.toc", cut));
    }

    [Fact]
    public void Huge_bundle_count_is_refused()
    {
        var bytes = MadeUp.Toc([new("b", 1, NoBlocks)], huffman: false);
        bytes[TocFile.BodyStart + 8] = 0x7F;

        Assert.Throws<ArchiveFormatException>(() => TocFile.Parse(ArchiveLayer.Base, "a.toc", bytes));
    }

    [Fact]
    public void A_false_bundle_count_is_refused_before_memory_is_reserved_for_it()
    {
        // A list for a million bundles would take over 20 MB; the file itself is tiny.
        const int Claimed = 1_000_000;
        var bytes = MadeUp.Toc([new("b", 1, NoBlocks)], huffman: false);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(TocFile.BodyStart + 8), Claimed);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var refused = Record.Exception(() => TocFile.Parse(ArchiveLayer.Base, "a.toc", bytes));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.IsType<ArchiveFormatException>(refused);
        Assert.True(allocated < 1_000_000, $"{allocated} bytes were reserved for a file of {bytes.Length}");
    }

    [Fact]
    public void A_bundle_table_may_end_exactly_at_the_end_of_the_file()
    {
        // The made-up file with a copy of its bundle table moved to the very end.
        var made = MadeUp.Toc([new("b", 7, NoBlocks)], huffman: false);
        var tableAt = TocFile.BodyStart + BinaryPrimitives.ReadInt32BigEndian(made.AsSpan(TocFile.BodyStart + 4));
        byte[] bytes = [.. made, .. made.AsSpan(tableAt, 16)];
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(TocFile.BodyStart + 4), made.Length - TocFile.BodyStart);

        var bundle = Assert.Single(TocFile.Parse(ArchiveLayer.Base, "a.toc", bytes).Bundles);
        Assert.Equal("b", bundle.Name);
        Assert.Equal(7u, bundle.Size);

        // One more bundle than the file holds.
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(TocFile.BodyStart + 8), 2);
        Assert.Throws<ArchiveFormatException>(() => TocFile.Parse(ArchiveLayer.Base, "a.toc", bytes));
    }
}

public class BundleRecordTests
{
    private static ArchiveEntry At(long offset, long size) => new(new DataLocation(1), offset, size);

    [Fact]
    public void Reads_named_data_resources_and_chunks_in_block_order()
    {
        var record = MadeUp.Record(
            ebx: [("game/one", 11), ("game/two", 22)],
            res: [("game/three", 33, 0xAABB)],
            chunks: 2);
        ArchiveEntry[] entries = [At(0, record.Length), At(100, 1), At(200, 2), At(300, 3), At(400, 4), At(500, 5)];

        var assets = BundleRecord.Parse(entries, record);

        Assert.Equal(5, assets.Count);
        Assert.Equal(new Asset(AssetKind.Ebx, "game/one", 11, null, entries[1]), assets[0]);
        Assert.Equal(new Asset(AssetKind.Ebx, "game/two", 22, null, entries[2]), assets[1]);
        Assert.Equal(new Asset(AssetKind.Res, "game/three", 33, 0xAABB, entries[3]), assets[2]);
        Assert.Equal(new Asset(AssetKind.Chunk, string.Empty, 0, null, entries[4]), assets[3]);
        Assert.Equal(new Asset(AssetKind.Chunk, string.Empty, 0, null, entries[5]), assets[4]);
    }

    [Fact]
    public void A_bundle_of_only_chunks_has_no_names()
    {
        var record = MadeUp.Record([], [], chunks: 1);

        var assets = BundleRecord.Parse([At(0, record.Length), At(9, 9)], record);

        Assert.Equal(AssetKind.Chunk, Assert.Single(assets).Kind);
    }

    [Fact]
    public void Counts_that_disagree_with_the_block_list_are_refused()
    {
        var record = MadeUp.Record([("a", 1)], [], chunks: 0);

        Assert.Throws<ArchiveFormatException>(() => BundleRecord.Parse([At(0, record.Length)], record));
        Assert.Throws<ArchiveFormatException>(() => BundleRecord.Parse([], record));
    }

    [Fact]
    public void A_short_record_is_refused()
    {
        Assert.Throws<ArchiveFormatException>(() => BundleRecord.Parse([At(0, 10), At(1, 1)], new byte[10]));
    }

    [Fact]
    public void A_cut_off_record_is_refused_not_an_index_error()
    {
        var record = MadeUp.Record([("game/one", 11)], [("game/two", 22, 5)], chunks: 1);

        Assert.Throws<ArchiveFormatException>(() =>
            BundleRecord.Parse([At(0, 0), At(1, 1), At(2, 2), At(3, 3)], record[..60]));
    }
}

public class ArchiveIndexTests
{
    private const uint DataFile = 0x00000102;

    // One bundle in the base layer and one in the update layer, both with their record in a
    // made-up data file at the given offset.
    private static MemorySource Build(out byte[] goodRecord)
    {
        var source = new MemorySource();
        goodRecord = MadeUp.Record([("a/one", 5)], [("a/two", 6, 9)], chunks: 1);
        var file = new byte[1000];
        goodRecord.CopyTo(file, 100);
        source.Data[DataFile] = file;

        MadeUp.Block[] Blocks(uint recordSize) =>
            [new(DataFile, 100, recordSize), new(null, 300, 10), new(null, 400, 20), new(null, 500, 30)];

        source.Tocs[(ArchiveLayer.Base, "globals.toc")] =
            MadeUp.Toc([new("base-bundle", 1, Blocks((uint)goodRecord.Length))], huffman: false);
        source.Tocs[(ArchiveLayer.Update, "globals.toc")] =
            MadeUp.Toc([new("update-bundle", 1, Blocks((uint)goodRecord.Length))], huffman: true);
        return source;
    }

    [Fact]
    public void Reads_the_bundles_of_both_layers_with_their_assets()
    {
        var index = new ArchiveIndex(Build(out _));

        var results = index.ReadBundles().ToList();

        Assert.Equal(["base-bundle", "update-bundle"], results.Select(r => r.BundleName));
        Assert.Equal([ArchiveLayer.Base, ArchiveLayer.Update], results.Select(r => r.Layer));
        Assert.All(results, r => Assert.Null(r.Error));
        var bundle = results[1].Bundle!;
        Assert.Equal("globals.toc", bundle.TocName);
        Assert.Equal(4, bundle.Entries.Count);
        Assert.Equal(["a/one", "a/two", string.Empty], bundle.Assets.Select(a => a.Name));
        Assert.Equal(new ArchiveEntry(new DataLocation(DataFile), 300, 10), bundle.Assets[0].Entry);
        Assert.Equal(9u, bundle.Assets[1].ResourceType);
    }

    [Fact]
    public void A_missing_index_file_is_skipped()
    {
        var index = new ArchiveIndex(Build(out _));

        var tocs = index.OpenTocs().ToList();

        Assert.Equal(2, tocs.Count);
        Assert.Empty(index.OpenTocs(["ui.toc"]));
    }

    [Fact]
    public void A_bad_bundle_is_reported_and_the_rest_still_read()
    {
        var source = Build(out var record);
        MadeUp.Block[] ok = [new(DataFile, 100, (uint)record.Length), new(null, 1, 1), new(null, 2, 2), new(null, 3, 3)];
        MadeUp.Block[] wrongCount = [new(DataFile, 100, (uint)record.Length), new(null, 1, 1)];
        source.Tocs[(ArchiveLayer.Base, "ui.toc")] =
            MadeUp.Toc([new("bad", 1, wrongCount), new("good", 1, ok)], huffman: false);

        var results = new ArchiveIndex(source).ReadBundles(["ui.toc"]).ToList();

        Assert.Equal(["bad", "good"], results.Select(r => r.BundleName));
        Assert.Null(results[0].Bundle);
        Assert.Contains("disagree", results[0].Error);
        Assert.NotNull(results[1].Bundle);
    }

    [Fact]
    public void A_bundle_whose_data_is_missing_is_reported()
    {
        var source = new MemorySource();
        source.Tocs[(ArchiveLayer.Base, "ui.toc")] =
            MadeUp.Toc([new("gone", 1, [new(DataFile, 100, 50), new(null, 1, 1)])], huffman: false);

        var result = Assert.Single(new ArchiveIndex(source).ReadBundles(["ui.toc"]));

        Assert.Null(result.Bundle);
        Assert.NotNull(result.Error);
    }
}

public sealed class GameFolderSourceTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-extract-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Finds_files_by_layer_and_location()
    {
        using var source = new GameFolderSource(folder);
        var location = new DataLocation(MadeUp.Location(ArchiveLayer.Update, 2, 7));

        var path = source.DataFilePath(location);

        Assert.EndsWith(Path.Combine("game-UPDATE", "Patch", "Gen4b", "superbundlelayout", "nhl_installpackage_02", "cas_07.cas"), path);
        Assert.EndsWith(
            Path.Combine("game", "Data", "Gen4b", "superbundlelayout", "nhl_installpackage_00", "cas_01.cas"),
            source.DataFilePath(new DataLocation(MadeUp.Location(ArchiveLayer.Base, 0, 1))));
    }

    [Fact]
    public void Reads_index_and_data_files_and_a_missing_index_is_null()
    {
        var gen = Path.Combine(folder, "game", "Data", "Gen4b");
        var cas = Path.Combine(gen, "superbundlelayout", "nhl_installpackage_01", "cas_02.cas");
        Directory.CreateDirectory(Path.GetDirectoryName(cas)!);
        File.WriteAllBytes(Path.Combine(gen, "ui.toc"), [1, 2, 3]);
        File.WriteAllBytes(cas, [10, 11, 12, 13, 14, 15]);

        using var source = new GameFolderSource(folder);

        Assert.Equal([1, 2, 3], source.ReadToc(ArchiveLayer.Base, "ui.toc"));
        Assert.Null(source.ReadToc(ArchiveLayer.Update, "ui.toc"));
        Assert.Null(source.ReadToc(ArchiveLayer.Base, "none.toc"));
        var location = new DataLocation(MadeUp.Location(ArchiveLayer.Base, 1, 2));
        Assert.Equal([12, 13, 14], source.Read(location, 2, 3));
        Assert.Throws<ArchiveFormatException>(() => source.Read(location, 4, 10));
        Assert.Throws<ArchiveFormatException>(() => source.Read(new DataLocation(MadeUp.Location(ArchiveLayer.Base, 9, 9)), 0, 1));
    }
}

public class ExtractCliTests
{
    [Fact]
    public void Index_prints_counts_and_a_few_names()
    {
        var source = new MemorySource();
        var record = MadeUp.Record([("a/one", 5), ("a/two", 6)], [("a/three", 7, 1)], chunks: 2);
        var file = new byte[200];
        record.CopyTo(file, 0);
        source.Data[0x0102] = file;
        MadeUp.Block[] blocks = [new(0x0102, 0, (uint)record.Length), new(null, 1, 1), new(null, 2, 2), new(null, 3, 3), new(null, 4, 4), new(null, 5, 5)];
        source.Tocs[(ArchiveLayer.Base, "ui.toc")] = MadeUp.Toc([new("x", 1, blocks), new("y", 1, blocks)], huffman: false);

        var output = new StringWriter();
        var error = new StringWriter();
        var code = ExtractCli.Index(new ArchiveIndex(source), output, error);

        Assert.Equal(0, code);
        var text = output.ToString();
        Assert.Contains("Index files: 1", text);
        Assert.Contains("Bundles: 2, failed: 0", text);
        Assert.Contains("named data 4, resources 2, chunks 4", text);
        Assert.Contains("Distinct named assets (layer, kind, name): 3", text);
        Assert.Contains("a/one", text);
        Assert.Equal(string.Empty, error.ToString());
    }

    [Fact]
    public void Bad_arguments_print_usage_and_fail()
    {
        var error = new StringWriter();

        Assert.Equal(1, ExtractCli.Run([], new StringWriter(), error));
        Assert.Contains("Usage", error.ToString());
        Assert.Equal(1, ExtractCli.Run(["index", Path.Combine(Path.GetTempPath(), "no-such-folder-" + Guid.NewGuid().ToString("N"))], new StringWriter(), error));
    }
}
