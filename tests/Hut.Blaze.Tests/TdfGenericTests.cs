namespace Hut.Blaze.Tests;

// Generic values (wire type 12). The bytes are made up, by the forms of R-012 section 2
// and docs/protocol.md "TDF encoding": a present byte; if it is 1, a type id, the value
// and a zero byte. As a field the value has a field header with the generic's own tag; in
// a list or map it has none, and the type id alone says what it is.
public class TdfGenericTests
{
    // Type ids, written as numbers: a built-in type's id is its kind number; a named
    // type's is the FNV-1 hash of its full name.
    private const string Text = "06";
    private const string Blob = "09";
    private const string UInt32 = "15";
    private const string PresenceMode = "81 97 CE A1 16"; // 0xB219C5C1
    private const string PlatformList = "8D FC EE 9F 0A"; // 0x51FDDF0D
    private const string Unknown = "B8 99 AB A4 04"; // 0x22456678, made up

    private static byte[] Bytes(string hex) => Convert.FromHexString(hex.Replace(" ", ""));

    private static IReadOnlyList<TdfField> Fields(string hex) => TdfDecoder.Decode(Bytes(hex)).Fields;

    private static TdfGeneric Generic(TdfValue value) => Assert.IsType<TdfGeneric>(value);

    private static long Integer(TdfValue? value) => Assert.IsType<TdfInteger>(value).Value;

    private static string String(TdfValue? value) => Assert.IsType<TdfText>(value).Value;

    [Fact]
    public void ReadsAGenericThatIsNotSetAndTheFieldAfterIt()
    {
        var fields = Fields("8A 99 00 0C 00 BA 1B 65 00 07");

        var generic = Generic(fields[0].Value);
        Assert.Null(generic.TypeId);
        Assert.Null(generic.Value);
        Assert.Equal(7, Integer(fields[1].Value));
    }

    // The header says what the value is, so any type id can be read.
    [Fact]
    public void ReadsAGenericFieldWhoseValueHasAHeader()
    {
        var fields = Fields($"8A 99 00 0C 01 {Unknown} 8A 99 00 01 03 68 69 00 00 BA 1B 65 00 07");

        var generic = Generic(fields[0].Value);
        Assert.Equal(0x22456678u, generic.TypeId);
        Assert.Equal("hi", String(generic.Value));
        Assert.Equal(("NAME", 7L), (fields[1].Tag, Integer(fields[1].Value)));
    }

    // Map "a" to "e": text, blob, uint32, an enumeration and a list, then a field.
    [Fact]
    public void ReadsGenericsAsMapValuesByTheirTypeIds()
    {
        var fields = Fields(
            "87 4D 32 05 01 0C 05 " +
            $"02 61 00 01 {Text} 03 68 69 00 00 " +
            $"02 62 00 01 {Blob} 02 DE AD 00 " +
            $"02 63 00 01 {UInt32} AC 04 00 " +
            $"02 64 00 01 {PresenceMode} 02 00 " +
            $"02 65 00 01 {PlatformList} 00 02 14 18 00 " +
            "BA 1B 65 00 07");

        var map = Assert.IsType<TdfMap>(fields[0].Value);
        Assert.Equal(TdfType.Generic, map.ValueType);
        Assert.Equal(["a", "b", "c", "d", "e"], map.Entries.Select(e => String(e.Key)));
        var values = map.Entries.Select(e => Generic(e.Value)).ToArray();
        Assert.Equal(
            [6u, 9u, 21u, 0xB219C5C1u, 0x51FDDF0Du], values.Select(v => v.TypeId!.Value));
        Assert.Equal("hi", String(values[0].Value));
        Assert.Equal(Bytes("DE AD"), Assert.IsType<TdfBlob>(values[1].Value).Value);
        Assert.Equal(300, Integer(values[2].Value));
        Assert.Equal(2, Integer(values[3].Value));
        var list = Assert.IsType<TdfList>(values[4].Value);
        Assert.Equal([20L, 24L], list.Items.Select(Integer));
        Assert.Equal(7, Integer(fields[1].Value));
    }

    [Theory]
    [InlineData("0C", "04 01", typeof(TdfObjectType))]
    [InlineData("0D", "04 01 41", typeof(TdfObjectId))]
    [InlineData("0E", "AC 04", typeof(TdfTime))]
    [InlineData("0F", "01", typeof(TdfInteger))]
    [InlineData("10", "41", typeof(TdfInteger))]
    [InlineData("11", "05", typeof(TdfInteger))]
    [InlineData("12", "05", typeof(TdfInteger))]
    [InlineData("13", "05", typeof(TdfInteger))]
    [InlineData("14", "41", typeof(TdfInteger))]
    [InlineData("16", "05", typeof(TdfInteger))]
    [InlineData("17", "05", typeof(TdfInteger))]
    public void ReadsTheOtherBuiltInTypesWithoutAHeader(string id, string value, Type expected)
    {
        var fields = Fields($"8A 99 00 04 0C 02 01 {id} {value} 00 00 BA 1B 65 00 07");

        var items = Assert.IsType<TdfList>(fields[0].Value).Items;
        Assert.IsType(expected, Generic(items[0]).Value);
        Assert.Null(Generic(items[1]).Value);
        Assert.Equal(7, Integer(fields[1].Value));
    }

    // A message holding a list of messages, each with a map of generics; one generic is a
    // field whose value is a list of generics. Every level has a field after it.
    private const string Nested =
        "8A 99 00 03 " +                          // BID message
        "8A 99 00 04 03 01 " +                    //   BID list of one message
        "87 4D 32 05 01 0C 01 02 6B 00 " +        //     ATTR map "k" to
        $"01 {Blob} 01 FF 00 " +                  //       a blob
        $"92 1D 21 0C 01 {Unknown} " +            //     DATA generic field
        "92 1D 21 04 0C 01 " +                    //       holding a list of one generic
        $"01 {Text} 02 78 00 00 " +               //         a text
        "00 " +                                   //       end of DATA
        "BA 1B 65 00 03 " +                       //     NAME after it
        "00 " +                                   //     end of the list's message
        "BA 1B 65 00 02 " +                       //   NAME after the list
        "00 " +                                   // end of BID
        "BA 1B 65 00 01";                         // NAME after everything

    [Fact]
    public void ReadsGenericsNestedInsideOtherValuesWithFieldsAfterThem()
    {
        var fields = Fields(Nested);

        var outer = Assert.IsType<TdfStruct>(fields[0].Value);
        var element = Assert.IsType<TdfStruct>(Assert.Single(Assert.IsType<TdfList>(outer.Fields[0].Value).Items));
        var map = Assert.IsType<TdfMap>(element.Fields[0].Value);
        Assert.Equal(Bytes("FF"), Assert.IsType<TdfBlob>(Generic(Assert.Single(map.Entries).Value).Value).Value);
        var list = Assert.IsType<TdfList>(Generic(element.Fields[1].Value).Value);
        Assert.Equal("x", String(Generic(Assert.Single(list.Items)).Value));
        Assert.Equal(3, Integer(element.Fields[2].Value));
        Assert.Equal(2, Integer(outer.Fields[1].Value));
        Assert.Equal(1, Integer(fields[1].Value));
    }

    [Fact]
    public void RefusesAGenericCutOffAnywhere()
    {
        // The first field alone: all of Nested but the field after everything.
        var whole = Bytes(Nested)[..^5];
        Assert.Single(TdfDecoder.Decode(whole).Fields);

        for (var length = 1; length < whole.Length; length++)
        {
            var cut = whole[..length];
            Assert.Throws<TdfException>(() => TdfDecoder.Decode(cut));
        }
    }

    [Theory]
    [InlineData("8A 99 00 0C 02", 4)] // present is neither 0 nor 1
    [InlineData("8A 99 00 0C 01 00 8A 99 00 00 07 00", 5)] // type id 0
    [InlineData("8A 99 00 0C 01 41 8A 99 00 00 07 00", 5)] // negative type id
    [InlineData("8A 99 00 0C 01 80 80 80 80 20 8A 99 00 00 07 00", 5)] // type id above 32 bits
    [InlineData("8A 99 00 0C 01 06 BA 1B 65 00 07 00", 6)] // another tag than the generic's
    [InlineData("8A 99 00 0C 01 06 8A 99 00 0B 07 00", 9)] // time type in a field header
    [InlineData("8A 99 00 0C 01 06 8A 99 00 07 07 00", 10)] // a variable inside, marked 7
    [InlineData("8A 99 00 0C 01 06 8A 99 00 00 07 01", 11)] // no zero byte after the value
    [InlineData("8A 99 00 0C 01 06 8A 99 00 00 07 8A 99 00 00 07 00", 11)] // a second value
    [InlineData("8A 99 00 04 0C 01 01 15 05 07", 9)] // no zero byte, in a list
    [InlineData("8A 99 00 04 0C BF FF FF FF 0F", 5)] // a count no input could hold
    [InlineData("8A 99 00 04 0C 01 01 06 09 61 00 00", 8)] // text longer than what follows
    public void RefusesAMalformedGenericAndSaysWhere(string hex, int position)
    {
        var error = Assert.Throws<TdfException>(() => TdfDecoder.Decode(Bytes(hex)));

        Assert.Equal(position, error.Position);
    }

    // Without a header only the type id says what the bytes are, so nothing is guessed.
    [Theory]
    [InlineData(Unknown, "0x22456678")]
    [InlineData("01", "0x00000001")] // a generic itself
    [InlineData("04", "0x00000004")] // no description of a float type was found
    public void RefusesAnUnknownTypeIdWithoutAHeaderAndNamesIt(string id, string shown)
    {
        var error = Assert.Throws<TdfException>(() => TdfDecoder.Decode(Bytes($"8A 99 00 04 0C 01 01 {id} 05 00")));

        Assert.Equal(7, error.Position);
        Assert.Contains(shown, error.Message);
    }

    [Fact]
    public void CountsGenericsAsNesting()
    {
        // Each level: present, any type id, and a header that holds the next generic.
        static byte[] Deep(int levels) =>
        [
            .. Bytes("8A 99 00 0C"),
            .. Enumerable.Repeat(Bytes("01 06 8A 99 00 0C"), levels - 1).SelectMany(b => b),
            0,
            .. new byte[levels - 1],
        ];

        Assert.Single(TdfDecoder.Decode(Deep(TdfDecoder.MaxDepth)).Fields);
        Assert.Throws<TdfException>(() => TdfDecoder.Decode(Deep(TdfDecoder.MaxDepth + 1)));
        Assert.Throws<TdfException>(() => TdfDecoder.Decode(Deep(100_000)));
    }

    [Fact]
    public void DamagedGenericsOnlyEverThrowTheDecodersError()
    {
        var valid = Bytes(Nested);
        var random = new Random(111);
        var refused = 0;
        for (var run = 0; run < 20_000; run++)
        {
            var bytes = valid.ToArray();
            for (var change = random.Next(1, 5); change > 0; change--)
            {
                bytes[random.Next(bytes.Length)] = (byte)random.Next(256);
            }

            try
            {
                TdfDecoder.Decode(bytes);
            }
            catch (TdfException)
            {
                refused++;
            }
        }

        Assert.InRange(refused, 1, 19_999);
    }
}
