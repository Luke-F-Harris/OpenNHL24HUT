using System.Buffers.Binary;
using Hut.Extract.Archive;

namespace Hut.Extract.Tests;

internal sealed class UpperCaseStandIn : IBlockDecompressor
{
    // A made-up "compression": the packed bytes are the unpacked bytes in lower case.
    public byte[] Decompress(int code, byte[] packed, int rawSize) =>
        System.Text.Encoding.ASCII.GetBytes(System.Text.Encoding.ASCII.GetString(packed).ToUpperInvariant());
}

public class ChunkIdTests
{
    [Fact]
    public void A_reversed_identifier_equals_the_same_bytes_in_reading_order()
    {
        byte[] reading = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];

        Assert.Equal(ChunkId.FromBytes(reading), ChunkId.FromReversed(reading.Reverse().ToArray()));
        Assert.NotEqual(ChunkId.FromBytes(reading), ChunkId.FromReversed(reading));
        Assert.Equal("0102030405060708090a0b0c0d0e0f10", ChunkId.FromBytes(reading).ToString());
        Assert.Throws<ArgumentException>(() => ChunkId.FromBytes(reading[..15]));
    }
}

public class BlockRunTests
{
    [Fact]
    public void Scan_reads_sizes_and_codes_without_unpacking()
    {
        var run = MadeUp.PackedBlock(0x11, new byte[10], 0x40000)
            .Concat(MadeUp.PackedBlock(0, new byte[5], 5))
            .ToArray();

        var blocks = BlockRun.Scan(run);

        Assert.Equal([new BlockHeader(0x40000, 0x11, 10), new BlockHeader(5, 0, 5)], blocks);
    }

    [Fact]
    public void Packed_size_is_extended_by_the_low_bits_of_the_byte_after_the_code()
    {
        var block = MadeUp.PackedBlock(0x11, new byte[0x10005], 0x40000);

        var header = Assert.Single(BlockRun.Scan(block));

        Assert.Equal(0x10005, header.PackedSize);
    }

    [Fact]
    public void The_top_byte_of_the_unpacked_size_word_is_ignored()
    {
        var block = MadeUp.PackedBlock(0, new byte[3], 3);
        block[0] = 0x80;

        Assert.Equal(3, Assert.Single(BlockRun.Scan(block)).RawSize);
    }

    [Fact]
    public void A_cut_off_header_or_block_is_refused()
    {
        var block = MadeUp.PackedBlock(0, new byte[6], 6);

        Assert.Throws<ArchiveFormatException>(() => BlockRun.Scan(block[..5]));
        Assert.Throws<ArchiveFormatException>(() => BlockRun.Scan(block[..^1]));
    }

    [Fact]
    public void Unpack_copies_stored_blocks_and_hands_others_to_the_unpacker()
    {
        var run = MadeUp.PackedBlock(0, "ab"u8.ToArray(), 2)
            .Concat(MadeUp.PackedBlock(0x11, "cd"u8.ToArray(), 2))
            .ToArray();

        Assert.Equal("abCD"u8.ToArray(), BlockRun.Unpack(run, new UpperCaseStandIn()));
    }

    [Fact]
    public void A_compressed_block_without_an_unpacker_gives_a_clear_message()
    {
        var run = MadeUp.PackedBlock(0x11, "cd"u8.ToArray(), 2);

        var e = Assert.Throws<ArchiveFormatException>(() => BlockRun.Unpack(run, null));
        Assert.Contains("T-096", e.Message);
        Assert.Equal("cd"u8.ToArray(), BlockRun.Unpack(MadeUp.PackedBlock(0, "cd"u8.ToArray(), 2), null));
    }

    [Fact]
    public void An_unpacker_that_returns_the_wrong_size_is_refused()
    {
        var run = MadeUp.PackedBlock(0x11, "cd"u8.ToArray(), 9);

        Assert.Throws<ArchiveFormatException>(() => BlockRun.Unpack(run, new UpperCaseStandIn()));
    }
}

public class ChunkTableTests
{
    private static readonly ChunkId IdA = new(1, 10);
    private static readonly ChunkId IdB = new(2, 20);
    private static readonly uint BaseFile = MadeUp.Location(ArchiveLayer.Base, 1, 2);
    private static readonly uint UpdateFile = MadeUp.Location(ArchiveLayer.Update, 1, 2);

    [Fact]
    public void An_index_file_chunk_table_is_read()
    {
        var bytes = MadeUp.Toc([], huffman: false, chunks: [new(IdA, BaseFile, 100, 50), new(IdB, UpdateFile, 7, 8)]);

        var toc = TocFile.Parse(ArchiveLayer.Base, "ui.toc", bytes);
        var rows = toc.ReadChunkTable().ToList();

        Assert.Equal(2, toc.ChunkCount);
        Assert.Equal([IdA, IdB], rows.Select(r => r.Id));
        Assert.Equal(new ArchiveEntry(new DataLocation(BaseFile), 100, 50), rows[0].Entry);
        Assert.Equal(new ArchiveEntry(new DataLocation(UpdateFile), 7, 8), rows[1].Entry);
    }

    [Fact]
    public void A_chunk_table_pointing_outside_the_file_is_refused()
    {
        var bytes = MadeUp.Toc([], huffman: false, chunkCount: 100000);
        var toc = TocFile.Parse(ArchiveLayer.Base, "ui.toc", bytes);

        Assert.Throws<ArchiveFormatException>(() => toc.ReadChunkTable().ToList());
    }

    [Fact]
    public void A_bundle_record_lists_its_chunk_identifiers_in_order()
    {
        var record = MadeUp.RecordWithChunks([("a/one", 5)], [("a/two", 6, 9)], [IdB, IdA]);

        Assert.Equal([IdB, IdA], BundleRecord.ChunkIds(record));
        Assert.Throws<ArchiveFormatException>(() => BundleRecord.ChunkIds(record[..50]));
    }

    [Fact]
    public void A_bundle_gives_each_chunk_with_its_own_entry()
    {
        var record = MadeUp.RecordWithChunks([("a/one", 5)], [("a/two", 6, 9)], [IdB, IdA]);
        var source = new MemorySource();
        source.Data[BaseFile] = new byte[500];
        record.CopyTo(source.Data[BaseFile], 0);
        MadeUp.Block[] blocks =
            [new(BaseFile, 0, (uint)record.Length), new(null, 100, 1), new(null, 110, 2), new(null, 120, 3), new(null, 130, 4)];
        source.Tocs[(ArchiveLayer.Base, "ui.toc")] = MadeUp.Toc([new("b", 1, blocks)], huffman: false);
        var index = new ArchiveIndex(source);
        var toc = index.OpenTocs().Single();

        var chunks = index.ReadBundleChunks(toc, toc.Bundles[0]);

        Assert.Equal(2, chunks.Count);
        Assert.Equal((IdB, new ArchiveEntry(new DataLocation(BaseFile), 120, 3)), chunks[0]);
        Assert.Equal((IdA, new ArchiveEntry(new DataLocation(BaseFile), 130, 4)), chunks[1]);
    }

    [Fact]
    public void The_update_layer_replaces_the_base_layer()
    {
        var source = new MemorySource();
        source.Tocs[(ArchiveLayer.Base, "ui.toc")] =
            MadeUp.Toc([], huffman: false, chunks: [new(IdA, BaseFile, 1, 1), new(IdB, BaseFile, 2, 2)]);
        source.Tocs[(ArchiveLayer.Update, "ui.toc")] =
            MadeUp.Toc([], huffman: false, chunks: [new(IdA, UpdateFile, 9, 9)]);

        var table = ChunkTable.Build(new ArchiveIndex(source));

        Assert.Equal(2, table.Count);
        Assert.Equal(3, table.FromIndexFiles);
        Assert.Equal(1, table.Replaced);
        Assert.Equal(1, table.ReplacedByUpdate);
        Assert.True(table.TryGet(IdA, out var a));
        Assert.Equal(new ArchiveEntry(new DataLocation(UpdateFile), 9, 9), a);
        Assert.True(table.TryGet(IdB, out var b));
        Assert.Equal(ArchiveLayer.Base, b.Location.Layer);
        Assert.False(table.TryGet(new ChunkId(3, 3), out _));
    }

    [Fact]
    public void A_bundle_that_cannot_be_read_is_counted_not_fatal()
    {
        var source = new MemorySource();
        source.Tocs[(ArchiveLayer.Base, "ui.toc")] =
            MadeUp.Toc([new("gone", 1, [new(BaseFile, 0, 50), new(null, 1, 1)])], huffman: false, chunks: [new(IdA, BaseFile, 1, 1)]);

        var table = ChunkTable.Build(new ArchiveIndex(source));

        Assert.Equal(1, table.FailedBundles);
        Assert.True(table.Contains(IdA));
    }
}

public class LooseFileTests
{
    private static readonly ChunkId Shared = new(7, 7);
    private static readonly ChunkId Own = new(8, 8);
    private static readonly uint BaseFile = MadeUp.Location(ArchiveLayer.Base, 1, 2);

    [Fact]
    public void The_list_rows_are_read_and_the_inner_position_is_taken_within_a_block()
    {
        var list = MadeUp.LooseList(
            [("dir/one.db", 10, 90, 0x40000 + 5, 300, Shared), ("dir/two.txt", 0, 0, 0, 12, Own)]);

        var files = LooseFileList.Parse(list);

        Assert.Equal(new LooseFile("dir/one.db", 10, 90, 5, 300, Shared), files[0]);
        Assert.Equal(new LooseFile("dir/two.txt", 0, 0, 0, 12, Own), files[1]);
    }

    [Fact]
    public void A_cut_off_or_lying_list_is_refused()
    {
        var list = MadeUp.LooseList([("a", 0, 0, 0, 1, Own)]);

        Assert.Throws<ArchiveFormatException>(() => LooseFileList.Parse(list[..40]));
        Assert.Throws<ArchiveFormatException>(() => LooseFileList.Parse(new byte[8]));
        BitConverter.GetBytes(1_000_000u).CopyTo(list, 12);
        Assert.Throws<ArchiveFormatException>(() => LooseFileList.Parse(list));
    }

    [Fact]
    public void The_collector_names_one_known_chunk_somewhere_inside_it()
    {
        var table = new ChunkTable();
        table.Set(Shared, new ArchiveEntry(new DataLocation(BaseFile), 0, 1));
        var collector = new byte[60];
        BinaryPrimitives.WriteUInt64BigEndian(collector.AsSpan(21), Shared.High);
        BinaryPrimitives.WriteUInt64BigEndian(collector.AsSpan(29), Shared.Low);

        Assert.Equal(Shared, LooseFileList.FindListChunk(collector, table));
        Assert.Throws<ArchiveFormatException>(() => LooseFileList.FindListChunk(new byte[60], table));

        table.Set(Own, new ArchiveEntry(new DataLocation(BaseFile), 0, 1));
        BinaryPrimitives.WriteUInt64BigEndian(collector.AsSpan(44), Own.High);
        BinaryPrimitives.WriteUInt64BigEndian(collector.AsSpan(52), Own.Low);
        Assert.Throws<ArchiveFormatException>(() => LooseFileList.FindListChunk(collector, table));
    }

    [Fact]
    public void A_file_sharing_a_chunk_is_found_by_its_packed_range()
    {
        // The chunk holds three blocks; the file lives in the last two.
        var b1 = MadeUp.PackedBlock(0x11, new byte[4], 100);
        var b2 = MadeUp.PackedBlock(0x11, new byte[6], 200);
        var b3 = MadeUp.PackedBlock(0, new byte[50], 50);
        var chunk = b1.Concat(b2).Concat(b3).ToArray();
        var source = new MemorySource();
        source.Data[BaseFile] = new byte[40].Concat(chunk).ToArray();
        var table = new ChunkTable();
        table.Set(Shared, new ArchiveEntry(new DataLocation(BaseFile), 40, chunk.Length));
        var file = new LooseFile("x/y.db", b1.Length, chunk.Length, 20, 230, Shared);

        var found = FileChunks.Locate(source, table, file);

        Assert.Equal(2, found.BlockCount);
        Assert.Equal(b2.Length + b3.Length, found.Stored.Size);
        Assert.Equal(40 + b1.Length, found.Stored.Offset);
        Assert.Equal(6 + 50, found.PackedBytes);
        Assert.Equal(250, found.UnpackedBytes);
    }

    [Fact]
    public void A_file_with_its_own_chunk_uses_all_of_it()
    {
        var chunk = MadeUp.PackedBlock(0, new byte[12], 12);
        var source = new MemorySource();
        source.Data[BaseFile] = chunk;
        var table = new ChunkTable();
        table.Set(Own, new ArchiveEntry(new DataLocation(BaseFile), 0, chunk.Length));

        var found = FileChunks.Locate(source, table, new LooseFile("a", 0, 0, 0, 12, Own));

        Assert.Equal(1, found.BlockCount);
        Assert.Equal(12, found.UnpackedBytes);
    }

    [Fact]
    public void Impossible_files_are_refused()
    {
        var chunk = MadeUp.PackedBlock(0, new byte[12], 12);
        var source = new MemorySource();
        source.Data[BaseFile] = chunk;
        var table = new ChunkTable();
        table.Set(Own, new ArchiveEntry(new DataLocation(BaseFile), 0, chunk.Length));

        Assert.Throws<ArchiveFormatException>(() => FileChunks.Locate(source, table, new LooseFile("a", 0, 0, 0, 12, Shared)));
        Assert.Throws<ArchiveFormatException>(() => FileChunks.Locate(source, table, new LooseFile("a", 0, 0, 0, 13, Own)));
        Assert.Throws<ArchiveFormatException>(() => FileChunks.Locate(source, table, new LooseFile("a", 4, 999, 0, 1, Own)));
        Assert.Throws<ArchiveFormatException>(() => FileChunks.Locate(source, table, new LooseFile("a", 9, 4, 0, 1, Own)));
    }
}

public class LooseFileLoadTests
{
    private static readonly ChunkId BaseList = new(100, 1);
    private static readonly ChunkId UpdateList = new(200, 2);
    private static readonly ChunkId Data = new(300, 3);
    private static readonly uint BaseFile = MadeUp.Location(ArchiveLayer.Base, 1, 2);
    private static readonly uint UpdateFile = MadeUp.Location(ArchiveLayer.Update, 1, 2);

    // One data file per layer holds: the bundle record, the collector (a stored block naming a
    // list chunk) and the list chunk (a stored block with the list). The collector is the only asset.
    private static void AddLayer(MemorySource source, ArchiveLayer layer, uint file, ChunkId listChunk, string name)
    {
        var collectorBytes = new byte[40];
        BinaryPrimitives.WriteUInt64BigEndian(collectorBytes.AsSpan(10), listChunk.High);
        BinaryPrimitives.WriteUInt64BigEndian(collectorBytes.AsSpan(18), listChunk.Low);
        var collector = MadeUp.PackedBlock(0, collectorBytes, collectorBytes.Length);
        var listBytes = MadeUp.LooseList([(name, 0, 0, 0, 1, Data)]);
        var list = MadeUp.PackedBlock(0, listBytes, listBytes.Length);
        var record = MadeUp.Record([(LooseFileList.CollectorAssetName, 40)], [], 0);
        source.Data[file] = record.Concat(collector).Concat(list).ToArray();
        MadeUp.Block[] blocks = [new(file, 0, (uint)record.Length), new(null, (uint)record.Length, (uint)collector.Length)];
        source.Tocs[(layer, "globals.toc")] = MadeUp.Toc(
            [new("gen4b/default_settings", 1, blocks)],
            huffman: false,
            chunks: [new(listChunk, file, (uint)(record.Length + collector.Length), (uint)list.Length)]);
    }

    [Fact]
    public void The_list_is_found_through_the_collector_and_the_update_layer_wins()
    {
        var source = new MemorySource();
        AddLayer(source, ArchiveLayer.Base, BaseFile, BaseList, "from/base.txt");
        var index = new ArchiveIndex(source);

        var baseOnly = LooseFileList.Load(index, ChunkTable.Build(index), null);
        Assert.Equal("from/base.txt", Assert.Single(baseOnly).Name);

        AddLayer(source, ArchiveLayer.Update, UpdateFile, UpdateList, "from/update.txt");
        var both = LooseFileList.Load(index, ChunkTable.Build(index), null);
        Assert.Equal("from/update.txt", Assert.Single(both).Name);
    }

    [Fact]
    public void A_missing_collector_is_reported()
    {
        var source = new MemorySource();
        source.Tocs[(ArchiveLayer.Base, "globals.toc")] = MadeUp.Toc([], huffman: false);
        var index = new ArchiveIndex(source);

        var e = Assert.Throws<ArchiveFormatException>(() => LooseFileList.Load(index, ChunkTable.Build(index), null));
        Assert.Contains("chunkfilecollector", e.Message);
    }
}

public class ChunksCommandTests
{
    private static readonly ChunkId Shared = new(7, 7);
    private static readonly uint BaseFile = MadeUp.Location(ArchiveLayer.Base, 1, 2);

    private static (ArchiveIndex Index, byte[] List) Build()
    {
        var b1 = MadeUp.PackedBlock(0, new byte[8], 8);
        var b2 = MadeUp.PackedBlock(0, new byte[20], 20);
        var chunk = b1.Concat(b2).ToArray();
        var source = new MemorySource();
        source.Data[BaseFile] = chunk;
        source.Tocs[(ArchiveLayer.Base, "ui.toc")] =
            MadeUp.Toc([], huffman: false, chunks: [new(Shared, BaseFile, 0, (uint)chunk.Length)]);
        var list = MadeUp.LooseList([("game/data.db", b1.Length, chunk.Length, 2, 12, Shared), ("other", 0, b1.Length, 0, 4, Shared)]);
        return (new ArchiveIndex(source), list);
    }

    [Fact]
    public void Prints_block_count_and_sizes()
    {
        var (index, list) = Build();
        var output = new StringWriter();
        var error = new StringWriter();

        var code = ExtractCli.Chunks(index, "game/data.db", list, null, output, error);

        Assert.Equal(0, code);
        var text = output.ToString();
        Assert.Contains("Loose files listed: 2", text);
        Assert.Contains("File: game/data.db, 12 bytes", text);
        Assert.Contains("Blocks: 1, packed 20 bytes, unpacked 20 bytes", text);
        Assert.Contains("Base layer", text);
        Assert.Equal(string.Empty, error.ToString());
    }

    [Fact]
    public void An_unknown_file_name_fails_with_a_message()
    {
        var (index, list) = Build();
        var error = new StringWriter();

        var code = ExtractCli.Chunks(index, "missing.db", list, null, new StringWriter(), error);

        Assert.Equal(1, code);
        Assert.Contains("missing.db", error.ToString());
    }

    [Fact]
    public void Without_a_list_the_collector_is_needed_and_its_absence_is_reported()
    {
        var (index, _) = Build();
        var error = new StringWriter();

        var code = ExtractCli.Chunks(index, "game/data.db", null, null, new StringWriter(), error);

        Assert.Equal(1, code);
        Assert.Contains("chunkfilecollector", error.ToString());
    }

    [Theory]
    [InlineData("chunks")]
    [InlineData("chunks", "folder")]
    [InlineData("chunks", "folder", "name", "--list")]
    [InlineData("chunks", "folder", "name", "--other", "x")]
    public void Wrong_arguments_print_usage(params string[] args)
    {
        var error = new StringWriter();

        Assert.Equal(1, ExtractCli.Run(args, new StringWriter(), error));
        Assert.Contains("chunks <game folder> <file name>", error.ToString());
    }
}

public class UnpackCommandTests
{
    private static readonly ChunkId Own = new(9, 9);
    private static readonly uint BaseFile = MadeUp.Location(ArchiveLayer.Base, 1, 2);

    private static (ArchiveIndex Index, byte[] List) Build()
    {
        // Two made-up compressed blocks: "abc" and "defgh" (the stand-in upper-cases them).
        var chunk = MadeUp.PackedBlock(0x11, "abc"u8.ToArray(), 3).Concat(MadeUp.PackedBlock(0x11, "defgh"u8.ToArray(), 5)).ToArray();
        var source = new MemorySource();
        source.Data[BaseFile] = chunk;
        source.Tocs[(ArchiveLayer.Base, "ui.toc")] =
            MadeUp.Toc([], huffman: false, chunks: [new(Own, BaseFile, 0, (uint)chunk.Length)]);
        return (new ArchiveIndex(source), MadeUp.LooseList([("game/data.db", 0, 0, 1, 6, Own)]));
    }

    [Fact]
    public void A_file_is_cut_out_of_the_unpacked_blocks()
    {
        var (index, list) = Build();
        var chunks = ChunkTable.Build(index);
        var file = LooseFileList.Parse(list)[0];

        var bytes = FileChunks.Locate(index.Source, chunks, file).Unpack(index.Source, new UpperCaseStandIn());

        Assert.Equal("BCDEFG"u8.ToArray(), bytes);
    }

    [Fact]
    public void The_command_prints_the_unpacked_size_and_a_short_signature_only()
    {
        var (index, list) = Build();
        var output = new StringWriter();

        var code = ExtractCli.Chunks(index, "game/data.db", list, new UpperCaseStandIn(), output, new StringWriter());

        Assert.Equal(0, code);
        Assert.Contains("Unpacked with the Oodle library: 6 bytes, the table states 6; first bytes 42434445", output.ToString());
        Assert.DoesNotContain("BCDEFG", output.ToString());
    }

    [Fact]
    public void Without_a_list_the_library_setting_is_read_and_a_missing_one_is_reported()
    {
        var folder = Directory.CreateTempSubdirectory("hut-extract-test").FullName;
        try
        {
            var config = Path.Combine(folder, "hut.jsonc");
            File.WriteAllText(config, "{ }");
            var error = new StringWriter();

            var code = ExtractCli.Run(["chunks", folder, "game/data.db", "--config", config], new StringWriter(), error);

            Assert.Equal(1, code);
            Assert.Contains("extract.oodle_library", error.ToString());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void A_config_file_that_is_missing_is_reported_in_plain_words()
    {
        var folder = Directory.CreateTempSubdirectory("hut-extract-test").FullName;
        try
        {
            var error = new StringWriter();

            var code = ExtractCli.Run(["chunks", folder, "x", "--config", Path.Combine(folder, "none.jsonc")], new StringWriter(), error);

            Assert.Equal(1, code);
            Assert.Contains("none.jsonc", error.ToString());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}

public class OodleLoaderTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_path_says_what_to_set(string? path)
    {
        var e = Assert.Throws<OodleLibraryException>(() => OodleDecompressor.Open(path));

        Assert.Contains("extract.oodle_library", e.Message);
        Assert.Contains("config\\hut.jsonc", e.Message);
    }

    [Fact]
    public void A_missing_file_is_named()
    {
        var path = Path.Combine(Path.GetTempPath(), "hut-no-such-folder", "oo2core_9_win64.dll");

        var e = Assert.Throws<OodleLibraryException>(() => OodleDecompressor.Open(path));

        Assert.Contains(path, e.Message);
        Assert.Contains("does not exist", e.Message);
    }

    [Fact]
    public void A_file_that_is_not_a_library_is_reported_as_not_loadable()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hut-not-a-library-{Guid.NewGuid():N}.dll");
        File.WriteAllText(path, "this is not a library");
        try
        {
            var e = Assert.Throws<OodleLibraryException>(() => OodleDecompressor.Open(path));

            Assert.Contains(path, e.Message);
            Assert.Contains("could not be loaded", e.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
