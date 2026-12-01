using System.Buffers.Binary;
using System.Text;

namespace Hut.Extract.Tests;

/// <summary>Builds a small made-up t3db file and its description XML in the layout R-009 describes.
/// Nothing here comes from a game file.</summary>
internal static class MadeUpT3db
{
    public enum Kind
    {
        Number = 3,
        FixedText = 0,
        Decimal = 4,
        ShortHuffman = 13,
        LongHuffman = 14,
    }

    /// <param name="Name">Full field name (the description file).</param>
    /// <param name="Short">Four-letter short name.</param>
    /// <param name="Depth">Bits for a number, bytes times eight for fixed text; ignored otherwise.</param>
    /// <param name="Low">The smallest value; the file stores value minus this.</param>
    public sealed record Field(string Name, string Short, Kind Kind, int Depth = 0, int Low = 0);

    /// <param name="Rows">One dictionary per record (field name to long, string or double); a null entry is a deleted record.</param>
    public sealed record Table(string Name, string Short, IReadOnlyList<Field> Fields, IReadOnlyList<IReadOnlyDictionary<string, object>?> Rows);

    public static byte[] DbBytes(IReadOnlyList<Table> tables)
    {
        var bodies = tables.Select(Body).ToList();
        var directory = 24 + (8 * tables.Count);
        var offset = 0u;
        var head = new byte[directory];
        head[0] = 0x44;
        head[1] = 0x42;
        head[3] = 8;
        BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(16), (uint)tables.Count);
        for (var i = 0; i < tables.Count; i++)
        {
            Encoding.Latin1.GetBytes(tables[i].Short).CopyTo(head, 24 + (8 * i));
            BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(28 + (8 * i)), offset);
            offset += (uint)bodies[i].Length;
        }

        var file = head.Concat(bodies.SelectMany(b => b)).ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(8), (uint)file.Length);
        return file;
    }

    public static byte[] MetaBytes(IReadOnlyList<Table> tables)
    {
        var xml = new StringBuilder("<database name=\"made_up\" shortname=\"made\" version=\"1\">\n");
        foreach (var table in tables)
        {
            xml.Append($"  <table name=\"{table.Name}\" shortname=\"{table.Short}\">\n");
            foreach (var field in table.Fields)
            {
                xml.Append($"    <field name=\"{field.Name}\" shortname=\"{field.Short}\" type=\"x\" depth=\"{field.Depth}\" rangelow=\"{field.Low}\" />\n");
            }

            xml.Append("  </table>\n");
        }

        return Encoding.UTF8.GetBytes(xml.Append("</database>\n").ToString());
    }

    private static byte[] Body(Table table)
    {
        // Lay the fields out one after another; text, decimals and Huffman offsets start on a byte.
        var positions = new List<int>();
        var bit = 0;
        foreach (var field in table.Fields)
        {
            if (field.Kind != Kind.Number)
            {
                bit = (bit + 7) / 8 * 8;
            }

            positions.Add(bit);
            bit += field.Kind switch
            {
                Kind.Number => field.Depth,
                Kind.FixedText => field.Depth,
                _ => 32,
            };
        }

        var recordSize = (bit + 1 + 7) / 8; // one spare bit for the "deleted" mark
        var capacity = table.Rows.Count + 2;

        var tree = new HuffmanTree(table.Rows.Where(r => r is not null).SelectMany(r => r!.Values.OfType<string>()));
        var strings = new List<byte>(tree.Bytes);

        var records = new byte[recordSize * capacity];
        for (var r = 0; r < table.Rows.Count; r++)
        {
            var record = records.AsSpan(recordSize * r, recordSize);
            if (table.Rows[r] is not { } row)
            {
                record[^1] = 0x80;
                continue;
            }

            for (var f = 0; f < table.Fields.Count; f++)
            {
                var field = table.Fields[f];
                var value = row[field.Name];
                var at = positions[f];
                switch (field.Kind)
                {
                    case Kind.Number:
                        var stored = Convert.ToInt64(value) - field.Low;
                        for (var i = 0; i < field.Depth; i++)
                        {
                            if (((stored >> i) & 1) != 0)
                            {
                                record[(at + i) / 8] |= (byte)(1 << ((at + i) % 8));
                            }
                        }

                        break;
                    case Kind.FixedText:
                        Encoding.UTF8.GetBytes((string)value).CopyTo(record[(at / 8)..]);
                        break;
                    case Kind.Decimal:
                        BitConverter.GetBytes((float)Convert.ToDouble(value)).CopyTo(record[(at / 8)..]);
                        break;
                    default:
                        var text = (string)value;
                        if (text.Length == 0)
                        {
                            BinaryPrimitives.WriteUInt32LittleEndian(record[(at / 8)..], 0xFFFFFFFF);
                            break;
                        }

                        BinaryPrimitives.WriteUInt32LittleEndian(record[(at / 8)..], (uint)strings.Count);
                        if (field.Kind == Kind.LongHuffman)
                        {
                            strings.Add((byte)(text.Length >> 8));
                        }

                        strings.Add((byte)text.Length);
                        strings.AddRange(tree.Encode(text));
                        break;
                }
            }
        }

        var header = new byte[40 + (16 * table.Fields.Count)];
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(8), (uint)recordSize);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(12), (uint)bit);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(16), (uint)strings.Count);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(20), (ushort)capacity);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(22), (ushort)table.Rows.Count);
        header[28] = (byte)table.Fields.Count;
        for (var f = 0; f < table.Fields.Count; f++)
        {
            var at = 40 + (16 * f);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(at), (uint)table.Fields[f].Kind);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(at + 4), (uint)positions[f]);
            Encoding.Latin1.GetBytes(table.Fields[f].Short).CopyTo(header, at + 8);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(at + 12), (uint)table.Fields[f].Depth);
        }

        return header.Concat(records).Concat(strings).ToArray();
    }

    /// <summary>A made-up prefix code in the shape the files use: nodes of [child, leaf, child, leaf].</summary>
    private sealed class HuffmanTree
    {
        private readonly List<byte[]> nodes = [];
        private readonly Dictionary<char, List<int>> codes = [];

        public HuffmanTree(IEnumerable<string> texts)
        {
            var symbols = texts.SelectMany(t => t).Distinct().OrderBy(c => c).ToList();
            symbols.AddRange(['\u0001', '\u0002']); // spares, so there are always two symbols
            Build(symbols, []);
        }

        public byte[] Bytes => nodes.SelectMany(n => n).ToArray();

        public IEnumerable<byte> Encode(string text)
        {
            var bits = text.SelectMany(c => codes[c]).ToList();
            for (var i = 0; i < bits.Count; i += 8)
            {
                byte b = 0;
                for (var j = 0; j < 8 && i + j < bits.Count; j++)
                {
                    b |= (byte)(bits[i + j] << (7 - j));
                }

                yield return b;
            }
        }

        private int Build(List<char> symbols, List<int> prefix)
        {
            var index = nodes.Count;
            nodes.Add(new byte[4]);
            var half = symbols.Count / 2;
            var sides = new[] { symbols.Take(half).ToList(), symbols.Skip(half).ToList() };
            for (var side = 0; side < 2; side++)
            {
                var code = prefix.Append(side).ToList();
                if (sides[side].Count == 1)
                {
                    nodes[index][(2 * side) + 1] = (byte)sides[side][0];
                    codes[sides[side][0]] = code;
                }
                else
                {
                    nodes[index][2 * side] = (byte)Build(sides[side], code);
                }
            }

            return index;
        }
    }
}
