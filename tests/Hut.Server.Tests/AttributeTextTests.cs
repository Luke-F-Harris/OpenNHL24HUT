using Hut.Blaze;

namespace Hut.Server.Tests;

/// <summary>
/// The text form of a game group's attributes (T-129, R-039 section 3): a message's values in tag
/// order without names, text quoted, a message inside as {...}, a list inside as [...] (T-131, R-042 section 1), and a long
/// value in pieces. The values here are made up.
/// </summary>
public sealed class AttributeTextTests
{
    [Fact]
    public void Numbers_go_in_tag_order_comma_separated_without_names_or_outer_brackets() => Assert.Equal(
        "-1,3,2000000101,0",
        AttributeText.Write(Message(Number("CTID", 2000000101), Number("AJID", -1), Number("TMID", 0), Number("CTCX", 3))));

    [Fact]
    public void Text_is_quoted() => Assert.Equal(
        "\"Made-up name\",\"\",7",
        AttributeText.Write(Message(Words("DSPN", "Made-up name"), Words("DSPU", ""), Number("PLAT", 7))));

    [Fact]
    public void A_message_inside_a_message_is_in_braces() => Assert.Equal(
        "\"a\",{1,{2,\"b\"}},3",
        AttributeText.Write(Message(
            Words("DSPN", "a"),
            new TdfField("FVTI", Message(Number("AJID", 1), new TdfField("CTCX", Message(Number("AAAA", 2), Words("BBBB", "b"))))),
            Number("PLAT", 3))));

    [Fact]
    public void A_list_inside_a_message_is_in_one_pair_of_brackets() => Assert.Equal(
        "0,[],[4,5],[{92,0},{93,1}]",
        AttributeText.Write(Message(
            Number("CLTI", 0),
            new TdfField("CTSA", new TdfList(TdfType.Message, [])),
            new TdfField("CTSB", new TdfList(TdfType.Integer, [new TdfInteger(4), new TdfInteger(5)])),
            new TdfField("CTSC", new TdfList(
                TdfType.Message,
                [Message(Number("SETI", 92), Number("SETV", 0)), Message(Number("SETI", 93), Number("SETV", 1))])))));

    // What the form of these is has not been established.
    [Theory]
    [InlineData("a \"quoted\" name")]
    [InlineData("<name")]
    [InlineData("näme")]
    [InlineData("two\nlines")]
    public void Text_whose_written_form_is_unknown_is_refused(string text) =>
        Assert.Throws<ArgumentException>(() => AttributeText.Write(Message(Words("DSPN", text))));

    [Fact]
    public void A_value_of_a_kind_whose_written_form_is_unknown_is_refused() => Assert.Throws<ArgumentException>(
        () => AttributeText.Write(Message(new TdfField("BLOB", new TdfBlob([1])))));

    [Theory]
    [InlineData(1)]
    [InlineData(256)]
    [InlineData(257)]
    public void A_value_up_to_257_characters_stays_in_the_one_attribute(int length)
    {
        var value = new string('7', length);

        Assert.Equal([("made_up", value)], AttributeText.Pieces("made_up", value));
    }

    // R-039 section 3, corrected by T-129: the readers go on only after a piece of exactly 257
    // characters, to the name with _0, then _1 and so on.
    [Theory]
    [InlineData(258, new[] { 257, 1 })]
    [InlineData(514, new[] { 257, 257 })]
    [InlineData(600, new[] { 257, 257, 86 })]
    public void A_longer_value_is_split_over_the_name_and_numbered_names_from_0(int length, int[] pieces)
    {
        var value = string.Concat(Enumerable.Range(0, length).Select(i => (char)('a' + (i % 26))));

        var split = AttributeText.Pieces("made_up", value);

        Assert.Equal(
            new[] { "made_up" }.Concat(Enumerable.Range(0, pieces.Length - 1).Select(i => $"made_up_{i}")),
            split.Select(p => p.Name));
        Assert.Equal(pieces, split.Select(p => p.Value.Length));
        Assert.Equal(value, string.Concat(split.Select(p => p.Value)));
    }

    private static TdfStruct Message(params TdfField[] fields) => new(fields);

    private static TdfField Number(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfField Words(string tag, string value) => new(tag, new TdfText(value));
}
