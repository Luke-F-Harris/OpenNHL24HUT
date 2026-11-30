namespace Hut.Blaze.Tests;

// The bytes are made by hand from R-012 sections 2 and 3.
public class TdfDecodeTests
{
    private static byte[] Bytes(string hex) => Convert.FromHexString(hex.Replace(" ", ""));

    private static TdfField Single(string hex) => Assert.Single(TdfDecoder.Decode(Bytes(hex)).Fields);

    private static T Value<T>(string hex)
        where T : TdfValue => Assert.IsType<T>(Single(hex).Value);

    private static long[] Numbers(IEnumerable<TdfValue> values) =>
        [.. values.Select(v => Assert.IsType<TdfInteger>(v).Value)];

    private static string[] Texts(IEnumerable<TdfValue> values) =>
        [.. values.Select(v => Assert.IsType<TdfText>(v).Value)];

    [Fact]
    public void AnEmptyBodyHasNoFields()
    {
        Assert.Empty(TdfDecoder.Decode([]).Fields);
    }

    [Theory]
    [InlineData("8A 99 00 00 07", "BID")]
    [InlineData("CE 58 F5 00 07", "SECU")]
    [InlineData("84 00 00 00 07", "A")]
    public void ReadsTheTag(string hex, string tag)
    {
        Assert.Equal(tag, Single(hex).Tag);
    }

    [Theory]
    [InlineData("00", 0L)]
    [InlineData("3F", 63L)]
    [InlineData("80 01", 64L)]
    [InlineData("41", -1L)]
    [InlineData("C0 01", -64L)]
    [InlineData("AC 04", 300L)]
    [InlineData("81 80 80 F0 0F", 2130706433L)]
    [InlineData("BF FF FF FF FF FF FF FF FF 01", long.MaxValue)]
    [InlineData("FF FF FF FF FF FF FF FF FF 01", -long.MaxValue)]
    [InlineData("40", long.MinValue)] // "minus zero"
    [InlineData("C0 80 80 80 80 80 80 80 80 02", long.MinValue)]
    public void ReadsANumber(string number, long expected)
    {
        Assert.Equal(expected, Value<TdfInteger>("8A 99 00 00 " + number).Value);
    }

    [Fact]
    public void ReadsTextBlobAndFloat()
    {
        Assert.Equal("abc", Value<TdfText>("BA 1B 65 01 04 61 62 63 00").Value);
        Assert.Equal("", Value<TdfText>("BA 1B 65 01 01 00").Value);
        Assert.Equal("é", Value<TdfText>("BA 1B 65 01 03 C3 A9 00").Value);
        Assert.Equal(Bytes("DE AD BF"), Value<TdfBlob>("92 1D 21 02 03 DE AD BF").Value);
        Assert.Equal(1.5f, Value<TdfFloat>("9A CD 00 0A 3F C0 00 00").Value);
    }

    [Fact]
    public void ReadsAListAndAMap()
    {
        var list = Value<TdfList>("B7 39 F3 04 01 02 02 61 00 02 62 00");
        Assert.Equal(TdfType.Text, list.ElementType);
        Assert.Equal(["a", "b"], Texts(list.Items));

        var map = Value<TdfMap>("87 4D 32 05 01 00 01 02 61 00 01");
        Assert.Equal((TdfType.Text, TdfType.Integer), (map.KeyType, map.ValueType));
        var (key, value) = Assert.Single(map.Entries);
        Assert.Equal("a", Assert.IsType<TdfText>(key).Value);
        Assert.Equal(1, Assert.IsType<TdfInteger>(value).Value);
    }

    [Fact]
    public void ReadsAChoiceHoldingAMessage()
    {
        var choice = Value<TdfChoice>(
            "86 49 32 06 00 DA 1B 35 03 A7 00 00 00 81 80 80 F0 0F C2 FC B4 00 8F 92 05 00");

        Assert.Equal((byte?)0, choice.Index);
        var message = Assert.IsType<TdfStruct>(choice.Field!.Value);
        Assert.Equal(["IP", "PORT"], message.Fields.Select(f => f.Tag));
        Assert.Equal([2130706433L, 42127L], Numbers(message.Fields.Select(f => f.Value)));
    }

    [Fact]
    public void ReadsAnUnsetChoice()
    {
        var choice = Value<TdfChoice>("86 49 32 06 7F");

        Assert.Null(choice.Index);
        Assert.Null(choice.Field);
    }

    [Fact]
    public void ReadsObjectTypeAndObjectId()
    {
        var type = Value<TdfObjectType>("8A 99 00 08 09 02");
        Assert.Equal((9, 2), (type.Component, type.Type));

        var id = Value<TdfObjectId>("8A 99 00 09 04 01 41");
        Assert.Equal((4, 1, -1L), (id.Component, id.Type, id.Id));
    }

    [Fact]
    public void ReadsAMessageAndTheFieldAfterIt()
    {
        var fields = TdfDecoder.Decode(Bytes("8A 99 00 03 8A 99 00 00 07 00 BA 1B 65 01 01 00")).Fields;

        Assert.Equal(["BID", "NAME"], fields.Select(f => f.Tag));
        var inner = Assert.IsType<TdfStruct>(fields[0].Value);
        Assert.Equal(7, Assert.IsType<TdfInteger>(Assert.Single(inner.Fields).Value).Value);
    }

    [Fact]
    public void ReadsElementsThatHaveTheirOwnForm()
    {
        // Messages: fields and 00. Choices: index and field, no 00. Times: type 11.
        var messages = Value<TdfList>("8A 99 00 04 03 02 8A 99 00 00 07 00 00");
        Assert.Equal([1, 0], messages.Items.Select(m => Assert.IsType<TdfStruct>(m).Fields.Count));

        var choices = Value<TdfList>("8A 99 00 04 06 02 00 8A 99 00 00 07 7F");
        Assert.Equal([0, null], choices.Items.Select(c => Assert.IsType<TdfChoice>(c).Index));

        var times = Value<TdfList>("8A 99 00 04 0B 01 AC 04");
        Assert.Equal(300, Assert.IsType<TdfTime>(Assert.Single(times.Items)).Value);

        var nested = Value<TdfList>("8A 99 00 04 04 01 00 02 01 02");
        Assert.Equal([1L, 2L], Numbers(Assert.IsType<TdfList>(Assert.Single(nested.Items)).Items));

        var maps = Value<TdfMap>("8A 99 00 05 00 05 01 07 00 00 01 01 02");
        Assert.IsType<TdfMap>(Assert.Single(maps.Entries).Value);

        var others = Value<TdfList>("8A 99 00 04 0A 01 3F C0 00 00");
        Assert.Equal(1.5f, Assert.IsType<TdfFloat>(Assert.Single(others.Items)).Value);
    }

    [Fact]
    public void KeepsFieldsInTheOrderReceived()
    {
        var fields = TdfDecoder.Decode(Bytes("BA 1B 65 00 01 8A 99 00 00 02")).Fields;

        Assert.Equal(["NAME", "BID"], fields.Select(f => f.Tag));
    }

    [Theory]
    [InlineData("8A 99 00 07 00", 3, 7)] // variable
    [InlineData("8A 99 00 0C 00", 3, 12)] // generic
    [InlineData("8A 99 00 04 07 01 00", 4, 7)] // variable as a list element
    [InlineData("8A 99 00 05 00 0C 00", 5, 12)] // generic as a map value
    [InlineData("8A 99 00 0B 01", 3, 11)] // time type in a field header
    [InlineData("8A 99 00 0D", 3, 13)]
    public void RefusesAKindThatIsNotKnownAndSaysWhere(string hex, int position, int kind)
    {
        var error = Assert.Throws<TdfException>(() => TdfDecoder.Decode(Bytes(hex)));

        Assert.Equal(position, error.Position);
        Assert.Contains($"wire type {kind} ", error.Message);
    }

    [Theory]
    [InlineData("8A")] // part of a field header
    [InlineData("8A 99 00 00")] // no number
    [InlineData("8A 99 00 00 80")] // a number cut short
    [InlineData("8A 99 00 00 FF FF FF FF FF FF FF FF FF FF 01")] // too long
    [InlineData("8A 99 00 00 80 80 80 80 80 80 80 80 80 02")] // 2^63, positive
    [InlineData("8A 99 00 00 C1 80 80 80 80 80 80 80 80 02")] // below the smallest
    [InlineData("8A 99 00 01 00")] // text without its zero byte counted
    [InlineData("8A 99 00 01 41")] // negative length
    [InlineData("8A 99 00 01 05 61 00")] // text longer than what follows
    [InlineData("8A 99 00 01 02 61 62")] // text not ending in zero
    [InlineData("8A 99 00 01 02 FF 00")] // not UTF-8
    [InlineData("8A 99 00 02 05 00")] // blob cut short
    [InlineData("8A 99 00 0A 3F C0")] // float cut short
    [InlineData("8A 99 00 03 8A 99 00 00 07")] // message without its end
    [InlineData("8A 99 00 04 00 BF FF FF FF 0F")] // a count no input could hold
    [InlineData("8A 99 00 05 00 00 BF FF FF FF 0F")]
    [InlineData("8A 99 00 06 00")] // choice without its field
    [InlineData("8A 99 00 08 80 80 08 00")] // component above 65,535
    [InlineData("00")] // an end byte at the top level
    public void RefusesBrokenInput(string hex)
    {
        var bytes = Bytes(hex);

        var error = Assert.Throws<TdfException>(() => TdfDecoder.Decode(bytes));

        Assert.InRange(error.Position, 0, bytes.Length);
    }

    [Fact]
    public void ReadsFiftyLevelsAndRefusesMore()
    {
        static byte[] Nested(int levels) =>
        [
            .. Enumerable.Repeat(Bytes("8A 99 00 03"), levels).SelectMany(b => b),
            .. new byte[levels],
        ];

        Assert.Single(TdfDecoder.Decode(Nested(50)).Fields);
        Assert.Throws<TdfException>(() => TdfDecoder.Decode(Nested(51)));
        Assert.Throws<TdfException>(() => TdfDecoder.Decode(Nested(100_000)));
    }

    [Fact]
    public void RandomAndDamagedInputOnlyEverThrowsTheDecodersError()
    {
        var valid = Bytes(
            "86 49 32 06 00 DA 1B 35 03 A7 00 00 00 81 80 80 F0 0F C2 FC B4 00 8F 92 05 00 " +
            "87 4D 32 05 01 00 01 02 61 00 01 B7 39 F3 04 01 02 02 61 00 02 62 00");
        var random = new Random(48);
        var refused = 0;
        for (var run = 0; run < 20_000; run++)
        {
            byte[] bytes;
            if (run % 2 == 0)
            {
                bytes = new byte[random.Next(0, 200)];
                random.NextBytes(bytes);
            }
            else
            {
                bytes = valid[..random.Next(1, valid.Length + 1)];
                for (var change = random.Next(4); change > 0; change--)
                {
                    bytes[random.Next(bytes.Length)] = (byte)random.Next(256);
                }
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
