using Hut.Blaze;

namespace Hut.Server.Tests;

/// <summary>
/// A made-up offline game report (GameReporting 28/2) of the shape R-040 section 3 describes, with
/// its variable values (wire type 7), which the encoder does not write, put together by hand. Every
/// value, the type ids among them, is made up.
/// </summary>
internal static class MadeUpReport
{
    private const byte MessageType = 3;
    private const byte VariableType = 7;

    public static byte[] Of(
        long user,
        long opponent,
        int goals,
        int against,
        bool overtime = false,
        bool shootout = false,
        long seconds = 3600,
        long number = 0,
        string? leftOut = null)
    {
        byte[][] Present(params (string Tag, long Value)[] fields) =>
            [.. fields.Where(f => f.Tag != leftOut).Select(f => Field(f.Tag, new TdfInteger(f.Value)))];

        var attributes = Variable("CGRT", Struct("CGRT", Present(("CHAL", opponent), ("GMDF", 2), ("PLEN", 2))));
        var game = Struct("GAMR", [attributes, .. Present(("GTIM", seconds), ("OVRT", overtime ? 1 : 0), ("SHOO", shootout ? 1 : 0))]);
        var player = new TdfStruct(
        [
            .. new (string Tag, long Value)[] { ("LOSS", 0), ("OSCO", against), ("SCOR", goals), ("WINS", 0) }
                .Where(f => f.Tag != leftOut)
                .Select(f => new TdfField(f.Tag, new TdfInteger(f.Value))),
        ]);
        var players = Field("PLYR", new TdfMap(TdfType.Integer, TdfType.Message, [(new TdfInteger(user), player)]));
        var report = Struct(
            "RPRT",
            [
                Variable("GAME", Struct("GAME", [game, players])),
                Field("GRID", new TdfInteger(number)),
                Field("GTYP", new TdfText("made up")),
            ]);
        return [.. Field("FNSH", new TdfInteger(0)), .. Absent("PRVT"), .. report];
    }

    // A field's bytes: a body of one field has no end byte.
    private static byte[] Field(string tag, TdfValue value) =>
        TdfEncoder.Encode(new TdfStruct([new TdfField(tag, value)]));

    private static byte[] Header(string tag, byte type) => [.. Field(tag, new TdfInteger(0))[..3], type];

    private static byte[] Struct(string tag, byte[][] fields) =>
        [.. Header(tag, MessageType), .. fields.SelectMany(f => f), 0];

    // Present, a type id (6, any number will do), the value under the same tag, a zero byte.
    private static byte[] Variable(string tag, byte[] value) => [.. Header(tag, VariableType), 1, 6, .. value, 0];

    private static byte[] Absent(string tag) => [.. Header(tag, VariableType), 0];
}
