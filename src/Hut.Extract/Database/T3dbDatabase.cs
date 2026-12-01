using System.Buffers.Binary;
using System.Text;
using System.Xml.Linq;
using Hut.Extract.Archive;

namespace Hut.Extract.Database;

/// <summary>
/// A reader for the game's "t3db" databases (R-009), over the bytes of an unpacked database file and
/// the bytes of its companion description (the "-meta.xml" file), which gives the full table and
/// field names and the smallest value of each number field. Nothing here touches a file.
/// </summary>
/// <remarks>
/// Layout (little-endian), as R-009 records it: the signature 44 42 00 08, the table count at 16, a
/// directory of (four letter short name, offset) pairs from 24, then the tables. A table starts with
/// its record size (at +8), string area size (+16), capacity (+20, 16 bits), records written (+22,
/// 16 bits) and field count (+28, one byte); the 16-byte field descriptions follow from +40; the records
/// follow the descriptions and the string area follows all the capacity's records. A record whose last
/// byte has the top bit set is deleted.
/// </remarks>
public sealed class T3dbDatabase
{
    private const int DirectoryAt = 24;
    private const int FieldsAt = 40;
    private const int FieldSize = 16;
    private const int MaxIntegerBits = 63;
    private const uint NoString = 0xFFFFFFFF;

    private readonly byte[] data;
    private readonly Dictionary<string, MetaTable> meta;
    private readonly Dictionary<string, long> tableAt;

    private T3dbDatabase(byte[] data, Dictionary<string, MetaTable> meta, Dictionary<string, long> tableAt)
    {
        this.data = data;
        this.meta = meta;
        this.tableAt = tableAt;
    }

    /// <summary>How many tables the database holds.</summary>
    public int TableCount => tableAt.Count;

    /// <summary>Reads the directory of tables and the description file.</summary>
    /// <exception cref="ArchiveFormatException">Either buffer is not what it should be.</exception>
    public static T3dbDatabase Open(byte[] database, byte[] metaXml)
    {
        if (database.Length < DirectoryAt || database[0] != 0x44 || database[1] != 0x42 || database[2] != 0 || database[3] != 8)
        {
            throw new ArchiveFormatException("The database does not start with the t3db signature (44 42 00 08)");
        }

        var count = BinaryPrimitives.ReadUInt32LittleEndian(database.AsSpan(16, 4));
        var start = DirectoryAt + (8L * count);
        if (count > 4096 || start > database.Length)
        {
            throw new ArchiveFormatException($"The database claims {count} tables, more than its bytes can hold");
        }

        var tables = new Dictionary<string, long>();
        for (var i = 0; i < count; i++)
        {
            var entry = DirectoryAt + (8 * i);
            var shortName = Encoding.Latin1.GetString(database, entry, 4);
            tables[shortName] = start + BinaryPrimitives.ReadUInt32LittleEndian(database.AsSpan(entry + 4, 4));
        }

        return new T3dbDatabase(database, ReadMeta(metaXml), tables);
    }

    /// <summary>True when the description names the table and the database holds it.</summary>
    public bool HasTable(string name) => meta.TryGetValue(name, out var table) && tableAt.ContainsKey(table.ShortName);

    /// <summary>
    /// The live (not deleted) records of one table, in file order. Number fields come as <see cref="long"/>
    /// with their smallest value added; fixed and Huffman text as <see cref="string"/>; 32-bit decimals as
    /// <see cref="double"/>; fields of a kind this reader does not know are left out.
    /// </summary>
    /// <exception cref="ArchiveFormatException">The table is unknown or its bytes do not fit the file.</exception>
    public IEnumerable<T3dbRow> Rows(string tableName)
    {
        if (!meta.TryGetValue(tableName, out var description))
        {
            throw new ArchiveFormatException($"The description names no table '{tableName}'");
        }

        if (!tableAt.TryGetValue(description.ShortName, out var at))
        {
            throw new ArchiveFormatException($"The database has no table '{tableName}' (short name {description.ShortName})");
        }

        var table = ReadTable(at, tableName);
        var columns = table.Fields
            .Where(f => description.Fields.ContainsKey(f.ShortName))
            .Select(f => (Field: f, Meta: description.Fields[f.ShortName]))
            .ToArray();

        var rows = new List<T3dbRow>(table.Written);
        for (var i = 0; i < table.Written; i++)
        {
            var record = data.AsSpan((int)(table.RecordsAt + ((long)table.RecordSize * i)), table.RecordSize);
            if ((record[^1] & 0x80) != 0)
            {
                continue;
            }

            var values = new Dictionary<string, object>(columns.Length);
            foreach (var (field, info) in columns)
            {
                if (ReadValue(record, field, info.RangeLow, table) is { } value)
                {
                    values[info.Name] = value;
                }
            }

            rows.Add(new T3dbRow(values));
        }

        return rows;
    }

    private static Dictionary<string, MetaTable> ReadMeta(byte[] xml)
    {
        try
        {
            using var stream = new MemoryStream(xml);
            var root = XDocument.Load(stream).Root ?? throw new ArchiveFormatException("The description file is empty");
            var tables = new Dictionary<string, MetaTable>();
            foreach (var table in root.Descendants("table"))
            {
                var name = (string?)table.Attribute("name");
                var shortName = (string?)table.Attribute("shortname");
                if (name is null || shortName is null)
                {
                    continue;
                }

                var fields = new Dictionary<string, MetaField>();
                foreach (var field in table.Descendants("field"))
                {
                    if ((string?)field.Attribute("name") is { } fieldName && (string?)field.Attribute("shortname") is { } fieldShort)
                    {
                        _ = long.TryParse((string?)field.Attribute("rangelow"), out var low);
                        fields[fieldShort] = new MetaField(fieldName, low);
                    }
                }

                tables[name] = new MetaTable(shortName, fields);
            }

            return tables;
        }
        catch (System.Xml.XmlException e)
        {
            throw new ArchiveFormatException("The description file is not readable XML: " + e.Message, e);
        }
    }

    private TableHeader ReadTable(long at, string name)
    {
        if (at < 0 || at + FieldsAt > data.Length)
        {
            throw new ArchiveFormatException($"Table '{name}' starts outside the database");
        }

        var recordSize = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan((int)at + 8, 4));
        var stringBytes = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan((int)at + 16, 4));
        var capacity = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan((int)at + 20, 2));
        var written = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan((int)at + 22, 2));
        var fieldCount = data[(int)at + 28];

        var recordsAt = at + FieldsAt + ((long)FieldSize * fieldCount);
        var stringsAt = recordsAt + ((long)recordSize * capacity);
        if (recordSize <= 0 || written > capacity || stringsAt + stringBytes > data.Length)
        {
            throw new ArchiveFormatException($"Table '{name}' does not fit the database (record size {recordSize}, {written} of {capacity} records)");
        }

        var fields = new List<FieldHeader>(fieldCount);
        for (var i = 0; i < fieldCount; i++)
        {
            var f = (int)at + FieldsAt + (FieldSize * i);
            fields.Add(new FieldHeader(
                BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(f, 4)),
                (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(f + 4, 4)),
                Encoding.Latin1.GetString(data, f + 8, 4),
                (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(f + 12, 4))));
        }

        return new TableHeader(recordSize, written, recordsAt, stringsAt, stringBytes, fields);
    }

    private object? ReadValue(ReadOnlySpan<byte> record, FieldHeader field, long rangeLow, TableHeader table)
    {
        switch (field.Kind)
        {
            case 3:
                return ReadBits(record, field.Bit, field.Depth) + rangeLow;
            case 0:
                var width = field.Depth / 8;
                var at = field.Bit / 8;
                if (at < 0 || at + width > record.Length)
                {
                    throw new ArchiveFormatException($"A text field reaches past its record (field {field.ShortName})");
                }

                var text = record.Slice(at, width);
                var end = text.IndexOf((byte)0);
                return Encoding.UTF8.GetString(end < 0 ? text : text[..end]);
            case 4:
                RequireInside(record, field.Bit / 8, 4, field);
                return (double)BitConverter.ToSingle(record.Slice(field.Bit / 8, 4));
            case 13:
            case 14:
                RequireInside(record, field.Bit / 8, 4, field);
                return ReadHuffmanText(BinaryPrimitives.ReadUInt32LittleEndian(record.Slice(field.Bit / 8, 4)), field.Kind == 14, table);
            default:
                return null;
        }
    }

    private static void RequireInside(ReadOnlySpan<byte> record, int at, int width, FieldHeader field)
    {
        if (at < 0 || at + width > record.Length)
        {
            throw new ArchiveFormatException($"A field reaches past its record (field {field.ShortName})");
        }
    }

    private static long ReadBits(ReadOnlySpan<byte> record, int bit, int depth)
    {
        if (depth is < 0 or > MaxIntegerBits || bit < 0 || bit + depth > record.Length * 8)
        {
            throw new ArchiveFormatException($"A number field of {depth} bits at bit {bit} does not fit its {record.Length}-byte record");
        }

        long value = 0;
        for (var i = 0; i < depth; i++)
        {
            var position = bit + i;
            value |= (long)((record[position >> 3] >> (position & 7)) & 1) << i;
        }

        return value;
    }

    /// <summary>
    /// Huffman text: a tree of 4-byte nodes [child, leaf, child, leaf] starts the string area; a string is
    /// a length (one byte, or two big-endian for the long kind), then the code bits from the high end of each byte.
    /// </summary>
    private string ReadHuffmanText(uint offset, bool longLength, TableHeader table)
    {
        if (offset == NoString)
        {
            return string.Empty;
        }

        var strings = table.StringsAt;
        var end = strings + table.StringBytes;
        var p = strings + offset;
        var header = longLength ? 2 : 1;
        if (p + header > end)
        {
            throw new ArchiveFormatException("A text offset points outside the string area");
        }

        var length = longLength ? BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan((int)p, 2)) : data[(int)p];
        p += header;
        var output = new List<byte>(length);
        long node = 0;
        long bit = 0;
        while (output.Count < length)
        {
            if (p + (bit / 8) >= end || strings + (4 * node) + 4 > end)
            {
                throw new ArchiveFormatException("A Huffman text runs past the string area");
            }

            var side = (data[p + (bit / 8)] >> (int)(7 - (bit % 8))) & 1;
            bit++;
            var child = data[strings + (4 * node) + (2 * side)];
            var leaf = data[strings + (4 * node) + (2 * side) + 1];
            if (child != 0)
            {
                node = child;
            }
            else
            {
                output.Add(leaf);
                node = 0;
            }
        }

        return Encoding.UTF8.GetString(output.ToArray());
    }

    private sealed record MetaField(string Name, long RangeLow);

    private sealed record MetaTable(string ShortName, Dictionary<string, MetaField> Fields);

    private sealed record FieldHeader(uint Kind, int Bit, string ShortName, int Depth);

    private sealed record TableHeader(int RecordSize, int Written, long RecordsAt, long StringsAt, long StringBytes, List<FieldHeader> Fields);
}
