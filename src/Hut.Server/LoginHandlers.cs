using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// Answers the game's Blaze login and the postAuth that follows it, for the one local
/// user, with the messages R-022 read in the game's code. Field names and tags are the
/// binary's. Every value is a local placeholder or comes from the request.
/// </summary>
public static class LoginHandlers
{
    public const ushort Authentication = 1;
    public const ushort Login = 10;
    public const ushort PostAuth = 8;
    public const ushort UserSessions = 30722;
    public const ushort UserAdded = 2;
    public const ushort UserAuthenticated = 8;

    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(BlazeConfig config) => new()
    {
        [(Authentication, Login)] = request => Answer(config.Login, request),
        // UserOptions: telemetry opt-out (0). No telemetry or ticker server is named.
        [(UtilHandlers.Component, PostAuth)] = _ => new BlazeReply(Message(
            ("UROP", Message(("TMOP", Number(0)), ("UID", Number(config.Login.BlazeId)))))),
    };

    // The game copies these four from a successful reply and goes no further by itself.
    // UserAuthenticated makes it send postAuth, and UserAdded gives the user the
    // extended data without which the login does not finish (R-022).
    private static BlazeReply Answer(LoginConfig user, BlazeRequest request)
    {
        var platform = Field(request.Body, "AIDS") as TdfStruct;
        // The console account's number and the platform, as the game itself sent them.
        var external = Field(Field(platform, "EXID") as TdfStruct, "PSID");
        var kind = Field(platform, "PLAT");
        return new BlazeReply(
            Message(
                ("ANON", Number(0)),
                ("SESS", Message(("PAAI", Number(0)))),
                ("SPAM", Number(1)),
                ("UNDR", Number(0))),
            Notifications:
            [
                new(UserSessions, UserAuthenticated, nameof(UserAuthenticated), Message(
                    ("AIDS", platform),
                    ("BUID", Number(user.BlazeId)),
                    ("DSNM", new TdfText(user.DisplayName)),
                    ("KEY", new TdfText(user.SessionKey)),
                    ("PID", Number(user.PersonaId)),
                    ("PLAT", kind),
                    ("UID", Number(user.AccountId)),
                    ("XREF", external))),
                new(UserSessions, UserAdded, nameof(UserAdded), Message(
                    // Empty extended data: no value in it is known to be needed.
                    ("DATA", Message()),
                    ("USER", Message(
                        ("AID", Number(user.AccountId)),
                        ("AIDS", platform),
                        ("EXID", external),
                        ("ID", Number(user.BlazeId)),
                        ("ISPP", Number(1)),
                        ("NAME", new TdfText(user.DisplayName)))))),
            ]);
    }

    private static TdfValue? Field(TdfStruct? message, string tag) =>
        message?.Fields.FirstOrDefault(f => f.Tag == tag)?.Value;

    private static TdfInteger Number(long value) => new(value);

    // A message of the given fields; one without a value is left out.
    private static TdfStruct Message(params (string Tag, TdfValue? Value)[] fields) =>
        new([.. fields.Where(f => f.Value is not null).Select(f => new TdfField(f.Tag, f.Value!))]);
}
