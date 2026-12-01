using System.Buffers.Binary;
using System.Text;
using Hut.Extract.Archive;

namespace Hut.Extract.Tests;

/// <summary>Builders for small made-up archive files in the layout R-009 describes. Nothing
/// here comes from a game file.</summary>
internal static class MadeUp
{
    public sealed record Block(uint? NewLocation, uint Offset, uint Size);

    public sealed record BundleSpec(string Name, uint Size, IReadOnlyList<Block> Blocks);

    public static byte[] Toc(IReadOnlyList<BundleSpec> bundles, bool huffman, int chunkCount = 0)
    {
        var body = new List<byte>();
        void Put(uint value) => body.AddRange(BigEndian(value));

        // 15 header words, then the bundle table, then each bundle's blocks.
        body.AddRange(new byte[60]);
        var tableAt = body.Count;
        body.AddRange(new byte[16 * bundles.Count]);

        var offsets = new List<int>();
        foreach (var bundle in bundles)
        {
            offsets.Add(body.Count);
            var flagsAt = 20;
            var pairsAt = flagsAt + bundle.Blocks.Count;
            Put(0);
            Put(0);
            Put((uint)flagsAt);
            Put((uint)bundle.Blocks.Count);
            Put((uint)pairsAt);
            body.AddRange(bundle.Blocks.Select(b => b.NewLocation is null ? (byte)0 : (byte)1));
            foreach (var block in bundle.Blocks)
            {
                if (block.NewLocation is { } location)
                {
                    Put(location);
                }

                Put(block.Offset);
                Put(block.Size);
            }
        }

        var namesAt = body.Count;
        var nameOffsets = new List<uint>();
        uint treeAt = 0;
        uint treeWords = 0;
        if (!huffman)
        {
            foreach (var bundle in bundles)
            {
                nameOffsets.Add((uint)(body.Count - namesAt));
                body.AddRange(Encoding.Latin1.GetBytes(bundle.Name));
                body.Add(0);
            }
        }
        else
        {
            var bits = new List<bool>();
            var alphabet = bundles.SelectMany(b => b.Name).Distinct().Select(c => (int)c).Prepend(0).ToList();
            var width = Math.Max(1, (int)Math.Ceiling(Math.Log2(alphabet.Count)));
            foreach (var bundle in bundles)
            {
                nameOffsets.Add((uint)bits.Count);
                foreach (var c in bundle.Name.Select(x => (int)x).Append(0))
                {
                    var code = alphabet.IndexOf(c);
                    for (var i = 0; i < width; i++)
                    {
                        bits.Add(((code >> i) & 1) != 0);
                    }
                }
            }

            while (bits.Count % 32 != 0)
            {
                bits.Add(false);
            }

            for (var word = 0; word < bits.Count / 32; word++)
            {
                uint value = 0;
                for (var i = 0; i < 32; i++)
                {
                    value |= bits[(word * 32) + i] ? 1u << i : 0;
                }

                Put(value);
            }

            // Post-order, so the root is the last node: children are words 2n and 2n+1.
            var nodes = new List<int>();
            int Build(int depth, int prefix)
            {
                if (depth == width)
                {
                    return -1 - (prefix < alphabet.Count ? alphabet[prefix] : 1);
                }

                var left = Build(depth + 1, prefix);
                var right = Build(depth + 1, prefix | (1 << depth));
                nodes.Add(left);
                nodes.Add(right);
                return (nodes.Count / 2) - 1;
            }

            Build(0, 0);
            treeAt = (uint)body.Count;
            treeWords = (uint)nodes.Count;
            foreach (var node in nodes)
            {
                Put((uint)node);
            }
        }

        var array = body.ToArray();
        for (var i = 0; i < bundles.Count; i++)
        {
            var at = tableAt + (16 * i);
            BinaryPrimitives.WriteUInt32BigEndian(array.AsSpan(at), nameOffsets[i]);
            BinaryPrimitives.WriteUInt32BigEndian(array.AsSpan(at + 4), bundles[i].Size);
            BinaryPrimitives.WriteUInt64BigEndian(array.AsSpan(at + 8), (ulong)offsets[i]);
        }

        void Word(int index, uint value) => BinaryPrimitives.WriteUInt32BigEndian(array.AsSpan(4 * index), value);
        Word(1, (uint)tableAt);
        Word(2, (uint)bundles.Count);
        Word(5, (uint)chunkCount);
        Word(8, (uint)namesAt);
        Word(11, huffman ? 4u : 0u);
        Word(13, treeWords);
        Word(14, treeAt);

        var file = new byte[TocFile.BodyStart + array.Length];
        new byte[] { 0x00, 0xD1, 0xCE, 0x01 }.CopyTo(file, 0);
        array.CopyTo(file, TocFile.BodyStart);
        return file;
    }

    /// <summary>A bundle record: named data, resources (with their type), and a number of chunks.</summary>
    public static byte[] Record(
        IReadOnlyList<(string Name, uint Size)> ebx,
        IReadOnlyList<(string Name, uint Size, uint Type)> res,
        int chunks)
    {
        var total = ebx.Count + res.Count + chunks;
        var rows = 36 + (20 * total);
        var typesAt = rows + (8 * (ebx.Count + res.Count));
        var stringsAt = typesAt + (4 * res.Count);
        var record = new List<byte>(new byte[rows]);
        var strings = new List<byte>();
        void Put(uint value) => record.AddRange(BitConverter.GetBytes(value));

        var header = new uint[] { 0, (uint)total, (uint)ebx.Count, (uint)res.Count, (uint)chunks, (uint)(stringsAt - 4), 0, 0 };
        var named = ebx.Select(e => (e.Name, e.Size)).Concat(res.Select(r => (r.Name, r.Size))).ToList();
        foreach (var (name, size) in named)
        {
            Put((uint)strings.Count);
            Put(size);
            strings.AddRange(Encoding.Latin1.GetBytes(name));
            strings.Add(0);
        }

        foreach (var r in res)
        {
            Put(r.Type);
        }

        var array = record.Concat(strings).ToArray();
        for (var i = 0; i < header.Length; i++)
        {
            BitConverter.GetBytes(header[i]).CopyTo(array, 4 + (4 * i));
        }

        return array;
    }

    public static byte[] BigEndian(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        return bytes;
    }

    /// <summary>The location word for a layer, install package and file number.</summary>
    public static uint Location(ArchiveLayer layer, int package, int file) =>
        (layer == ArchiveLayer.Update ? 1u << 16 : 0u) | ((uint)package << 8) | (uint)file;
}

/// <summary>An archive held in memory: made-up index files and data files.</summary>
internal sealed class MemorySource : IArchiveSource
{
    public Dictionary<(ArchiveLayer, string), byte[]> Tocs { get; } = [];

    public Dictionary<uint, byte[]> Data { get; } = [];

    public byte[]? ReadToc(ArchiveLayer layer, string name) => Tocs.GetValueOrDefault((layer, name));

    public byte[] Read(DataLocation location, long offset, long size)
    {
        if (!Data.TryGetValue(location.Raw, out var file) || offset + size > file.Length)
        {
            throw new ArchiveFormatException($"no data at {location}");
        }

        return file.AsSpan((int)offset, (int)size).ToArray();
    }
}
