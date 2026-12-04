namespace Hut.Blaze.Tests;

public class TdfPrinterTests
{
    private static TdfStruct Message(params TdfField[] fields) => new(fields);

    [Fact]
    public void Every_kind_of_value_is_shown_with_its_tag_and_kind()
    {
        var tree = Message(
            new TdfField("INT", new TdfInteger(-5)),
            new TdfField("TEXT", new TdfText("abc")),
            new TdfField("BLOB", new TdfBlob([0xDE, 0xAD])),
            new TdfField("FLT", new TdfFloat(1.5f)),
            new TdfField("SUB", Message(new TdfField("A", new TdfInteger(1)))),
            new TdfField("LIST", new TdfList(TdfType.Time, [new TdfTime(7)])),
            new TdfField("MAP", new TdfMap(
                TdfType.Text, TdfType.Integer, [(new TdfText("k"), new TdfInteger(2))])),
            new TdfField("ONE", new TdfChoice(0, new TdfField("IP", new TdfInteger(3)))),
            new TdfField("NONE", new TdfChoice(null, null)),
            new TdfField("OT", new TdfObjectType(4, 5)),
            new TdfField("OID", new TdfObjectId(4, 5, 6)));

        var shown = TdfPrinter.Print(tree);

        Assert.Equal(
            """
            INT integer -5
            TEXT text "abc"
            BLOB blob, 2 bytes: DEAD
            FLT float 1.5
            SUB message
              A integer 1
            LIST list of Time, 1
              [0] time 7
            MAP map of Text to Integer, 1
              [0] key text "k"
              [0] value integer 2
            ONE choice 0
              IP integer 3
            NONE choice, none set
            OT object type 4/5
            OID object id 4/5/6
            """.ReplaceLineEndings("\n"),
            shown);
    }

    [Fact]
    public void A_message_inside_a_list_is_shown_with_its_fields()
    {
        var tree = Message(new TdfField(
            "L", new TdfList(TdfType.Message, [Message(new TdfField("A", new TdfInteger(1)))])));

        Assert.Equal("L list of Message, 1\n  [0] message\n    A integer 1", TdfPrinter.Print(tree));
    }

    [Fact]
    public void A_generic_is_shown_with_its_type_id_and_value()
    {
        var tree = Message(
            new TdfField("G", new TdfGeneric(0xB219C5C1, new TdfInteger(2))),
            new TdfField("NONE", new TdfGeneric(null, null)));

        Assert.Equal(
            "G generic, type id 0xB219C5C1\n  value integer 2\nNONE generic, not set",
            TdfPrinter.Print(tree));
    }

    [Fact]
    public void A_message_without_fields_says_so() => Assert.Equal("(no fields)", TdfPrinter.Print(Message()));

    // Captured text is data: it must not break lines or steer a terminal.
    [Fact]
    public void Control_characters_and_quotes_are_escaped()
    {
        var tree = Message(new TdfField("T", new TdfText("a\"\\\n\u001b[2J\u009b‮")));

        Assert.Equal("T text \"a\\\"\\\\\\u000a\\u001b[2J\\u009b\\u202e\"", TdfPrinter.Print(tree));
    }
}
