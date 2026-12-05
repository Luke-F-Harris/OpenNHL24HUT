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
    public const ushort LookupUsers = 13;

    /// <param name="config">The Blaze settings.</param>
    /// <param name="groups">The game groups; while one prepares a match the lookup holds less.</param>
    /// <param name="sessionBegins">Run at each login, which begins a session; its text goes into the log.</param>
    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(
        BlazeConfig config, GameManagerHandlers.Groups? groups = null, Func<string?>? sessionBegins = null)
    {
        // The platform block of the last login, which the lookup of the user sends back.
        TdfStruct? platform = null;
        return new()
        {
            [(Authentication, Login)] = request =>
            {
                Volatile.Write(ref platform, Field(request.Body, "AIDS") as TdfStruct);
                return Answer(config.Login, request) with { Note = sessionBegins?.Invoke() };
            },
            // UserOptions: telemetry opt-out (0). No telemetry or ticker server is named.
            [(UtilHandlers.Component, PostAuth)] = _ => new BlazeReply(Message(
                ("UROP", Message(("TMOP", Number(0)), ("UID", Number(config.Login.BlazeId)))))),
            [(UserSessions, LookupUsers)] = request => Lookup(
                config, Volatile.Read(ref platform), groups?.PreparingMatch ?? false, request.Body),
        };
    }

    // lookupUsers (R-039 section 4): only the one local user exists. A request that names anyone
    // else, by number or in another way, or nobody, is refused (REQ-054). While a match is prepared
    // the reply holds no console (PSN) account: given one, the game asks PSN for its profile, which
    // cannot be answered, and gives up (T-131, R-042 section 4; that this is the failing part is
    // likely, not shown).
    private static BlazeReply Lookup(BlazeConfig config, TdfStruct? platform, bool preparing, TdfStruct body) =>
        Field(body, "ULST") is TdfList { Items.Count: > 0 } asked
        && asked.Items.All(i => Field(i as TdfStruct, "ID") is TdfInteger id && id.Value == config.Login.BlazeId)
            ? new BlazeReply(
                Message(("ULST", new TdfList(TdfType.Message,
                [
                    Message(
                        // No extended data, as at the login (R-022).
                        ("EDAT", Message()),
                        ("FLGS", Number(config.MatchSetup.UserFlags)),
                        ("USER", preparing ? NameOnly(config.Login) : Identification(config.Login, platform))),
                ]))),
                Note: preparing
                    ? "the lookup of the one user without the console account, for a match (R-042, T-131)"
                    : "the lookup of the one user (R-039, T-129)")
            : new BlazeReply(
                ErrorCode: config.MatchSetup.RefusalErrorCode, Note: "refused: there is no other user (REQ-054)");

    private static TdfStruct NameOnly(LoginConfig user) => Message(
        ("ID", Number(user.BlazeId)),
        ("ISPP", Number(1)),
        ("NAME", new TdfText(user.DisplayName)));

    // UserIdentification of the one user; the console account's number and the platform as the
    // game itself sent them.
    private static TdfStruct Identification(LoginConfig user, TdfStruct? platform) => Message(
        ("AID", Number(user.AccountId)),
        ("AIDS", platform),
        ("EXID", Field(Field(platform, "EXID") as TdfStruct, "PSID")),
        ("ID", Number(user.BlazeId)),
        ("ISPP", Number(1)),
        ("NAME", new TdfText(user.DisplayName)));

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
                    ("USER", Identification(user, platform)))),
            ]);
    }

    private static TdfValue? Field(TdfStruct? message, string tag) =>
        message?.Fields.FirstOrDefault(f => f.Tag == tag)?.Value;

    private static TdfInteger Number(long value) => new(value);

    // A message of the given fields; one without a value is left out.
    private static TdfStruct Message(params (string Tag, TdfValue? Value)[] fields) =>
        new([.. fields.Where(f => f.Value is not null).Select(f => new TdfField(f.Tag, f.Value!))]);
}
