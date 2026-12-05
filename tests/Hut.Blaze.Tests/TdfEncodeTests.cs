using System.Globalization;
using System.Text;

namespace Hut.Blaze.Tests;

// The bytes are made by hand from R-012 sections 2 and 3.
public class TdfEncodeTests
{
    private static byte[] Bytes(string hex) => Convert.FromHexString(hex.Replace(" ", ""));

    private static TdfStruct Message(params TdfField[] fields) => new(fields);

    private static TdfInteger Int(long value) => new(value);

    private static TdfText Text(string value) => new(value);

    private static void Encodes(string hex, params TdfField[] fields) =>
        Assert.Equal(Bytes(hex), TdfEncoder.Encode(Message(fields)));

    [Fact]
    public void AMessageWithoutFieldsIsEmpty()
    {
        Encodes("");
    }

    [Theory]
    [InlineData(0L, "00")]
    [InlineData(63L, "3F")]
    [InlineData(64L, "80 01")]
    [InlineData(-1L, "41")]
    [InlineData(-64L, "C0 01")]
    [InlineData(300L, "AC 04")]
    [InlineData(2130706433L, "81 80 80 F0 0F")]
    [InlineData(long.MaxValue, "BF FF FF FF FF FF FF FF FF 01")]
    [InlineData(-long.MaxValue, "FF FF FF FF FF FF FF FF FF 01")]
    [InlineData(long.MinValue, "40")]
    public void WritesANumber(long value, string number)
    {
        Encodes("8A 99 00 00 " + number, new TdfField("BID", Int(value)));
    }

    [Fact]
    public void WritesTheExamplesOfTheFinding()
    {
        Encodes("8A 99 00 00 07", new TdfField("BID", Int(7)));
        Encodes("BA 1B 65 01 04 61 62 63 00", new TdfField("NAME", Text("abc")));
        Encodes("BA 1B 65 01 01 00", new TdfField("NAME", Text("")));
        Encodes("92 1D 21 02 03 DE AD BF", new TdfField("DATA", new TdfBlob(Bytes("DE AD BF"))));
        Encodes("9A CD 00 0A 3F C0 00 00", new TdfField("FLT", new TdfFloat(1.5f)));
        Encodes(
            "B7 39 F3 04 01 02 02 61 00 02 62 00",
            new TdfField("MSGS", new TdfList(TdfType.Text, [Text("a"), Text("b")])));
        Encodes(
            "87 4D 32 05 01 00 01 02 61 00 01",
            new TdfField("ATTR", new TdfMap(TdfType.Text, TdfType.Integer, [(Text("a"), Int(1))])));
        var address = Message(new TdfField("IP", Int(2130706433)), new TdfField("PORT", Int(42127)));
        Encodes(
            "86 49 32 06 00 DA 1B 35 03 A7 00 00 00 81 80 80 F0 0F C2 FC B4 00 8F 92 05 00",
            new TdfField("ADDR", new TdfChoice(0, new TdfField("VALU", address))));
    }

    [Fact]
    public void WritesTheOtherKinds()
    {
        Encodes("8A 99 00 06 7F", new TdfField("BID", new TdfChoice(null, null)));
        Encodes("8A 99 00 08 09 02", new TdfField("BID", new TdfObjectType(9, 2)));
        Encodes("8A 99 00 09 04 01 41", new TdfField("BID", new TdfObjectId(4, 1, -1)));
        Encodes(
            "8A 99 00 04 0B 01 AC 04",
            new TdfField("BID", new TdfList(TdfType.Time, [new TdfTime(300)])));
        Encodes(
            "8A 99 00 04 03 02 8A 99 00 00 07 00 00",
            new TdfField("BID", new TdfList(TdfType.Message, [Message(new TdfField("BID", Int(7))), Message()])));
        Encodes(
            "8A 99 00 04 06 02 00 8A 99 00 00 07 7F",
            new TdfField("BID", new TdfList(
                TdfType.Choice,
                [new TdfChoice(0, new TdfField("BID", Int(7))), new TdfChoice(null, null)])));
        // An empty list is written, not left out.
        Encodes("8A 99 00 04 00 00", new TdfField("BID", new TdfList(TdfType.Integer, [])));
    }

    [Fact]
    public void WritesFieldsInRisingTagOrderAtEveryLevel()
    {
        var inner = Message(new TdfField("PORT", Int(2)), new TdfField("IP", Int(1)));

        var bytes = TdfEncoder.Encode(Message(
            new TdfField("NAME", inner),
            new TdfField("BID", Int(0)),
            new TdfField("B", Int(0))));

        var fields = TdfDecoder.Decode(bytes).Fields;
        Assert.Equal(["B", "BID", "NAME"], fields.Select(f => f.Tag));
        Assert.Equal(["IP", "PORT"], ((TdfStruct)fields[2].Value).Fields.Select(f => f.Tag));
    }

    [Theory]
    [InlineData("")]
    [InlineData("TOOLONG")]
    [InlineData("name")]
    [InlineData(" A")]
    [InlineData("A ")]
    public void RefusesATagThatCannotBeWritten(string tag)
    {
        Assert.Throws<ArgumentException>(() => TdfEncoder.Encode(Message(new TdfField(tag, Int(0)))));
    }

    public static TheoryData<string, TdfValue> Unwritable() => new()
    {
        { "a time as a field", new TdfTime(1) },
        { "an element of another kind", new TdfList(TdfType.Integer, [Text("a")]) },
        { "a key of another kind", new TdfMap(TdfType.Text, TdfType.Integer, [(Int(1), Int(1))]) },
        { "a value of another kind", new TdfMap(TdfType.Text, TdfType.Integer, [(Text("a"), Text("b"))]) },
        { "an element kind without a form", new TdfList((TdfType)7, []) },
        { "a set choice without a field", new TdfChoice(0, null) },
        { "an unset choice with a field", new TdfChoice(null, new TdfField("A", Int(0))) },
        { "the index that means unset", new TdfChoice(0x7F, new TdfField("A", Int(0))) },
        { "half a character", Text("\uD800") },
        { "a generic, which is only read", new TdfGeneric(null, null) },
        { "a list of generics", new TdfList(TdfType.Generic, []) },
        { "a variable, which is only read", new TdfVariable(null, null) },
        { "a tag twice", Message(new TdfField("A", Int(0)), new TdfField("A", Int(1))) },
    };

    [Theory]
    [MemberData(nameof(Unwritable))]
    public void RefusesAValueThatCannotBeWritten(string why, TdfValue value)
    {
        var error = Record.Exception(() => TdfEncoder.Encode(Message(new TdfField("BID", value))));

        Assert.True(error is ArgumentException, $"{why}: {error?.GetType().Name ?? "no error"}");
    }

    [Fact]
    public void WritesAsDeepAsTheDecoderReadsAndNoDeeper()
    {
        static TdfStruct Nested(int levels) =>
            levels == 0 ? Message() : Message(new TdfField("A", Nested(levels - 1)));

        TdfDecoder.Decode(TdfEncoder.Encode(Nested(TdfDecoder.MaxDepth)));
        Assert.Throws<ArgumentException>(() => TdfEncoder.Encode(Nested(TdfDecoder.MaxDepth + 1)));
    }

    [Fact]
    public void RandomTreesComeBackAsTheyWere()
    {
        for (var seed = 0; seed < 2_000; seed++)
        {
            var random = new Random(seed);
            var tree = RandomMessage(random, 0);

            var bytes = TdfEncoder.Encode(tree);
            var read = TdfDecoder.Decode(bytes);

            Assert.True(Describe(tree) == Describe(read), $"seed {seed}: {Describe(tree)} / {Describe(read)}");
            Assert.Equal(bytes, TdfEncoder.Encode(read));
        }
    }

    // Fields are generated in rising tag order, so the tree read back has the same order.
    private static TdfStruct RandomMessage(Random random, int depth)
    {
        var tags = new[] { "A", "AB", "B", "BID", "NAME", "Z9_" };
        return new TdfStruct(
            [.. tags.Where(_ => random.Next(3) == 0).Select(t => new TdfField(t, RandomValue(random, Kind(random, depth, false), depth + 1)))]);
    }

    private static TdfType Kind(Random random, int depth, bool inside)
    {
        var kinds = Enum.GetValues<TdfType>()
            .Where(k => inside || k != TdfType.Time)
            .Where(k => k is not (TdfType.Generic or TdfType.Variable)) // read only
            .Where(k => depth < 3 || k is not (TdfType.Message or TdfType.List or TdfType.Map or TdfType.Choice))
            .ToArray();
        return kinds[random.Next(kinds.Length)];
    }

    private static TdfValue RandomValue(Random random, TdfType kind, int depth)
    {
        long Number() => random.NextInt64(long.MinValue, long.MaxValue) >> random.Next(64);
        TdfValue Inside(TdfType type) => RandomValue(random, type, depth + 1);

        switch (kind)
        {
            case TdfType.Integer:
                return Int(Number());
            case TdfType.Time:
                return new TdfTime(Number());
            case TdfType.Text:
                return Text(new string([.. Enumerable.Range(0, random.Next(5)).Select(_ => "a é€\0"[random.Next(5)])]));
            case TdfType.Blob:
                var blob = new byte[random.Next(5)];
                random.NextBytes(blob);
                return new TdfBlob(blob);
            case TdfType.Float:
                return new TdfFloat(random.NextSingle() - 0.5f);
            case TdfType.ObjectType:
                return new TdfObjectType((ushort)random.Next(65536), (ushort)random.Next(65536));
            case TdfType.ObjectId:
                return new TdfObjectId((ushort)random.Next(65536), (ushort)random.Next(65536), Number());
            case TdfType.Message:
                return RandomMessage(random, depth);
            case TdfType.List:
                var element = Kind(random, depth, true);
                return new TdfList(element, [.. Enumerable.Range(0, random.Next(3)).Select(_ => Inside(element))]);
            case TdfType.Map:
                var (key, value) = (Kind(random, depth, true), Kind(random, depth, true));
                return new TdfMap(key, value, [.. Enumerable.Range(0, random.Next(3)).Select(_ => (Inside(key), Inside(value)))]);
            default:
                return random.Next(3) == 0
                    ? new TdfChoice(null, null)
                    : new TdfChoice((byte)random.Next(127), new TdfField("VALU", Inside(Kind(random, depth, false))));
        }
    }

    // One line that differs whenever two trees do.
    private static string Describe(TdfValue value) => value switch
    {
        TdfInteger v => $"i{v.Value}",
        TdfTime v => $"t{v.Value}",
        TdfText v => $"s{Convert.ToHexString(Encoding.UTF8.GetBytes(v.Value))}",
        TdfBlob v => $"b{Convert.ToHexString(v.Value)}",
        TdfFloat v => "f" + v.Value.ToString("R", CultureInfo.InvariantCulture),
        TdfObjectType v => $"o{v.Component},{v.Type}",
        TdfObjectId v => $"d{v.Component},{v.Type},{v.Id}",
        TdfStruct v => "{" + string.Join(' ', v.Fields.Select(f => f.Tag + "=" + Describe(f.Value))) + "}",
        TdfList v => $"l{v.ElementType}[{string.Join(' ', v.Items.Select(Describe))}]",
        TdfMap v => $"m{v.KeyType},{v.ValueType}[" +
            string.Join(' ', v.Entries.Select(e => Describe(e.Key) + ":" + Describe(e.Value))) + "]",
        TdfChoice v => v.Field is null ? $"c{v.Index}" : $"c{v.Index}({v.Field.Tag}={Describe(v.Field.Value)})",
        _ => throw new InvalidOperationException(value.GetType().Name),
    };
}
