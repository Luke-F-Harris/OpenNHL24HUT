using System.Globalization;
using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// A game group: the lobby the game's match setup screens live in, made for the one local user
/// from the game's createGameTemplate request.
/// </summary>
/// <param name="Created">When it was made, in microseconds since 1970.</param>
/// <param name="Attributes">The group's attributes by name.</param>
/// <param name="PersistedId">The request's name for the group.</param>
/// <param name="Version">The request's game protocol version text.</param>
/// <param name="Platform">The request's platform block of the user, sent back as it came.</param>
/// <param name="Address">The request's network address, sent back as it came; nothing connects to it.</param>
public sealed record GameGroup(
    long Number,
    long Created,
    IReadOnlyList<(string Name, string Value)> Attributes,
    string PersistedId,
    string Version,
    TdfStruct Platform,
    long ConsoleUser,
    string PlayerName,
    TdfValue Address)
{
    /// <summary>
    /// Whether this is the game the game itself asked to be made out of a Rivals setup group
    /// (createGame, R-051), not a setup group.
    /// </summary>
    public bool IsOwnGame { get; init; }

    /// <summary>The attributes the createGame request added to those of its setup group.</summary>
    public IReadOnlyList<(string Name, string Value)> Added { get; init; } = [];
}

/// <summary>
/// The notifications of the game group (T-128, R-039 section 1) and what its setup requests are
/// answered with (T-129, section 3). The fields are those of the
/// throwaway server's runs that reached the setup screen; which of them the game needs was not
/// narrowed down, and what EA sends is unknown. Everything that names a player names the one local
/// user, and the group has room for one (REQ-054): neither is a setting.
/// </summary>
public static class GameGroupReplies
{
    // Blaze::ClientPlatformType ps4.
    private const long PlayStation4 = 20;

    // GameType GAME_TYPE_GAMESESSION and GAME_TYPE_GROUP.
    private const long Session = 0;
    private const long Group = 1;

    // GameState INITIALIZING and PRE_GAME.
    private const long Initializing = 1;
    private const long PreGame = 130;

    // PlayerState ACTIVE_CONNECTING.
    private const long Connecting = 2;

    // GameNetworkTopology NETWORK_DISABLED.
    private const long NoNetwork = 255;

    // The team number of the player in the game's request, which has no team.
    private const long NoTeam = 65534;

    public static TdfStruct Setup(MatchSetupConfig setup, long user, GameGroup group) => new(
    [
        Message(
            "GAME",
            Numbers("ADMN", user),
            new TdfField("ATTR", new TdfMap(
                TdfType.Text,
                TdfType.Text,
                [.. group.Attributes.Select(a => ((TdfValue)new TdfText(a.Name), (TdfValue)new TdfText(a.Value)))])),
            Numbers("BCPL", PlayStation4),
            Numbers("CAP", 1, 0, 0, 0),
            Number("CPLY", 0),
            Numbers("CPOV", PlayStation4),
            Number("CTIM", group.Created),
            Number("GGTY", group.IsOwnGame ? Session : Group),
            Number("GID", group.Number),
            Text("GNAM", group.PersistedId),
            Number("GPVH", setup.GroupProtocolVersionHash),
            Number("GSET", 0),
            Number("GSID", group.Number),
            Number("GSTA", Initializing),
            Number("MCAP", 1),
            Number("MNCP", 1),
            // No network, also where the game asks for a peer-to-peer one: that made it try a
            // broadcast (R-051).
            Number("NTOP", NoNetwork),
            Text("PGID", group.PersistedId),
            Host("PHST", user),
            Number("PRES", 0),
            Number("QCAP", 0),
            // One unnamed role for one player.
            Message("RNFO", new TdfField("CRIT", new TdfMap(
                TdfType.Text,
                TdfType.Message,
                [(new TdfText(""), new TdfStruct([Number("RCAP", 1)]))]))),
            Number("SEED", setup.GroupSeed),
            Text("TAME", setup.TemplateName),
            Numbers("TCAP", 1),
            Host("THST", user),
            Numbers("TIDS", NoTeam),
            // Made up, one for each group.
            Text("UUID", string.Create(CultureInfo.InvariantCulture, $"00000000-0000-4000-8000-{group.Number:D12}")),
            Number("VOIP", 0),
            Text("VSTR", group.Version)),
        new TdfField("PROS", new TdfList(TdfType.Message,
        [
            new TdfStruct(
            [
                new TdfField("AIDS", group.Platform),
                Number("CONG", user),
                Number("CSID", 0),
                Number("EXID", group.ConsoleUser),
                Number("GID", group.Number),
                Text("NAME", group.PlayerName),
                Number("PID", user),
                new TdfField("PNET", group.Address),
                Number("SID", 0),
                Number("SLOT", 0),
                Number("STAT", Connecting),
                Number("TIDX", 0),
                Number("TIME", group.Created),
                Number("UID", user),
            ]),
        ])),
        // The union's first member, DatalessSetupContext, CREATE_GAME_SETUP_CONTEXT.
        new TdfField("REAS", new TdfChoice(0, Message("DLSC", Number("DCTX", 0)))),
    ]);

    public static TdfStruct JoinCompleted(long user, GameGroup group) =>
        new([Number("GID", group.Number), Number("PID", user), Number("TIME", group.Created)]);

    public static TdfStruct HostInitialized(long user, long group) =>
        new([Number("GID", group), Number("PHID", user), Number("PHST", 0)]);

    public static TdfStruct ReadyForSetup(long group) => new([Number("GID", group), Number("GSTA", PreGame)]);

    public static TdfStruct PlayerRemoved(long user, long group, long reason, long context) =>
        new([Number("CNTX", context), Number("GID", group), Number("PID", user), Number("REAS", reason)]);

    public static TdfStruct GameAttributes(long group, TdfMap attributes) =>
        new([new TdfField("ATTR", attributes), Number("GID", group)]);

    public static TdfStruct PlayerAttributes(long user, long group, TdfMap attributes) =>
        new([new TdfField("ATTR", attributes), Number("GID", group), Number("PID", user)]);

    /// <summary>The reply to a setup request: GameAttributeVersionResponse (R-039 section 3).</summary>
    public static TdfStruct AttributeVersion(long group, long version) => new(
    [
        new TdfField("GIVL", new TdfList(
            TdfType.Message,
            [new TdfStruct([Number("GRUP", group), Message("VINF", Number("VNUM", version))])])),
    ]);

    // HostInfo: the one user is the host, in the first slot.
    private static TdfField Host(string tag, long user) => Message(
        tag, Number("CONG", user), Number("CSID", 0), Number("HPID", user), Number("HSES", user), Number("HSLT", 0));

    private static TdfField Message(string tag, params TdfField[] fields) => new(tag, new TdfStruct(fields));

    private static TdfField Number(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfField Numbers(string tag, params long[] values) =>
        new(tag, new TdfList(TdfType.Integer, [.. values.Select(v => (TdfValue)new TdfInteger(v))]));

    private static TdfField Text(string tag, string value) => new(tag, new TdfText(value));
}
