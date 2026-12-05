namespace Hut.Blaze.Tests;

// Variable values (wire type 7), in the form of R-040 section 3: a present byte; if it is 1,
// a type id, one field with the same tag and a zero byte. Every byte here is made up.
public class TdfVariableTests
{
    private const string TypeId = "B8 99 AB A4 04"; // 0x22456678, made up

    private static byte[] Bytes(string hex) => Convert.FromHexString(hex.Replace(" ", ""));

    private static IReadOnlyList<TdfField> Fields(string hex) => TdfDecoder.Decode(Bytes(hex)).Fields;

    private static TdfVariable Variable(TdfValue value) => Assert.IsType<TdfVariable>(value);

    private static long Integer(TdfValue? value) => Assert.IsType<TdfInteger>(value).Value;

    [Fact]
    public void ReadsAVariableThatIsNotSetAndTheFieldAfterIt()
    {
        var fields = Fields("8A 99 00 07 00 BA 1B 65 00 07");

        var variable = Variable(fields[0].Value);
        Assert.Null(variable.TypeId);
        Assert.Null(variable.Value);
        Assert.Equal(7, Integer(fields[1].Value));
    }

    [Fact]
    public void ReadsAVariableOfAnyTypeIdByTheHeaderOfItsValue()
    {
        var fields = Fields($"8A 99 00 07 01 {TypeId} 8A 99 00 01 03 68 69 00 00 BA 1B 65 00 07");

        var variable = Variable(fields[0].Value);
        Assert.Equal(0x22456678u, variable.TypeId);
        Assert.Equal("hi", Assert.IsType<TdfText>(variable.Value).Value);
        Assert.Equal(("NAME", 7L), (fields[1].Tag, Integer(fields[1].Value)));
    }

    // A message in a variable, holding another variable and a field after it.
    private const string Nested =
        $"8A 99 00 07 01 {TypeId} 8A 99 00 03 " + // BID variable holding a message
        $"92 1D 21 07 01 {TypeId} 92 1D 21 03 " + //   DATA variable holding a message
        "BA 1B 65 00 02 " +                       //     NAME
        "00 00 " +                                //   end of that message and of DATA
        "BA 1B 65 00 03 " +                       //   NAME after it
        "00 00 " +                                // end of BID's message and of BID
        "BA 1B 65 00 01";                         // NAME after everything

    [Fact]
    public void ReadsVariablesInsideVariablesWithFieldsAfterThem()
    {
        var fields = Fields(Nested);

        var outer = Assert.IsType<TdfStruct>(Variable(fields[0].Value).Value);
        var inner = Assert.IsType<TdfStruct>(Variable(outer.Fields[0].Value).Value);
        Assert.Equal(2, Integer(Assert.Single(inner.Fields).Value));
        Assert.Equal(3, Integer(outer.Fields[1].Value));
        Assert.Equal(1, Integer(fields[1].Value));
    }

    [Fact]
    public void RefusesAVariableCutOffAnywhere()
    {
        var whole = Bytes(Nested)[..^5];
        Assert.Single(TdfDecoder.Decode(whole).Fields);

        for (var length = 1; length < whole.Length; length++)
        {
            var cut = whole[..length];
            Assert.Throws<TdfException>(() => TdfDecoder.Decode(cut));
        }
    }

    [Theory]
    [InlineData("8A 99 00 07 02", 4)] // present is neither 0 nor 1
    [InlineData("8A 99 00 07 01 00 8A 99 00 00 07 00", 5)] // type id 0
    [InlineData("8A 99 00 07 01 06 BA 1B 65 00 07 00", 6)] // another tag than the variable's
    [InlineData("8A 99 00 07 01 06 8A 99 00 00 07 01", 11)] // no zero byte after the value
    public void RefusesAMalformedVariableAndSaysWhere(string hex, int position)
    {
        var error = Assert.Throws<TdfException>(() => TdfDecoder.Decode(Bytes(hex)));

        Assert.Equal(position, error.Position);
    }

    [Fact]
    public void CountsVariablesAsNesting()
    {
        static byte[] Deep(int levels) =>
        [
            .. Bytes("8A 99 00 07"),
            .. Enumerable.Repeat(Bytes("01 06 8A 99 00 07"), levels - 1).SelectMany(b => b),
            0,
            .. new byte[levels - 1],
        ];

        Assert.Single(TdfDecoder.Decode(Deep(TdfDecoder.MaxDepth)).Fields);
        Assert.Throws<TdfException>(() => TdfDecoder.Decode(Deep(TdfDecoder.MaxDepth + 1)));
        Assert.Throws<TdfException>(() => TdfDecoder.Decode(Deep(100_000)));
    }

    [Fact]
    public void ShowsAVariableForTheLog()
    {
        var shown = TdfPrinter.Print(TdfDecoder.Decode(Bytes($"8A 99 00 07 00 BA 1B 65 07 01 06 BA 1B 65 00 07 00")));

        Assert.Equal("BID variable, not set\nNAME variable, type id 0x00000006\n  value integer 7", shown);
    }
}
