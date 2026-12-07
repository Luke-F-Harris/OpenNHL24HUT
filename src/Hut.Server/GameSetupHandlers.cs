using System.Globalization;
using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// The GameSetup component. On entering the setup of a match the game asks that mode's
/// configuration; ours offers only play against the CPU (T-114, R-036, REQ-054). A mode the
/// settings do not name is left to the default reply. In the open game group (T-128) the setup
/// screen's requests up to setValidityFlag change the group's attributes (T-129, R-039 sections 3
/// and 4): each is answered with a version number, which the attribute notification after it
/// publishes. A request for another group, another user, a second controller or about other players
/// is refused (REQ-054). From the ready step to the start of the offline match (T-131, R-042
/// section 3) the requests change the ready flags, the settings step, the game state and the
/// presence; the settings preview offers no matchmaking settings, and the only kind of game is a
/// local one against the CPU. The component's other requests are not answered.
/// </summary>
public static class GameSetupHandlers
{
    public const ushort Component = 2072;
    public const ushort GetOnlineGameSetupConfig = 10;
    public const ushort GetMatchmakingPreviewSettings = 40;
    public const ushort GetMatchmakingGameType = 50;
    public const ushort OnJoinGameSetupGroup = 60;
    public const ushort AddController = 70;
    public const ushort SetControllerSettings = 80;
    public const ushort JoinSide = 90;
    public const ushort SetTeamInfo = 100;
    public const ushort SetValidityFlag = 110;
    public const ushort SetGameSettingsInfo = 120;
    public const ushort SetPresenceState = 150;
    public const ushort SetReadyFlag = 230;
    public const ushort SetSoloGameSettings = 240;
    public const ushort UpdateGameType = 350;
    public const ushort SetStartingLinesInfo = 370;
    public const ushort SetChallengeGameInfo = 380;
    public const ushort SetStrategyInfoList = 400;
    public const ushort SetGameState = 440;

    // onJoinLobbyGroup, setHUTPlayAFriendRequirements, bootUser, kickUnreadyUsers and
    // openToSetupMatchmaking: the binary's command names.
    private static readonly ushort[] ForOtherPlayers = [61, 250, 460, 470, 640];

    // The tags of Blaze::GameSetup::TeamInfo, StartingLinesInfo and ChallengeGameInfo.
    private static readonly string[] TeamTags = ["AJID", "CTCX", "CTID", "HJID", "ICSL", "LGID", "TGEN", "TMID"];
    private static readonly string[] StartingLineTags = ["DEFL", "OFFL"];
    private static readonly string[] StrategyTags = ["STRA", "VALU"];
    private static readonly string[] ChallengeTags = ["CHAL"];

    // TeamSide: home 0, away 1; 3, a player on neither.
    private const long NoSide = 3;

    // ClientPlatformType ps4.
    private const long PlayStation4 = 20;

    // GameType GAME_TYPE_PLAY_CPU: the only game offered, so not a setting (REQ-054).
    private const long PlayAgainstCpu = 1;

    // PresenceState in game (R-042 section 3).
    private const long PresenceInGame = 4;

    // Position POSITION_NONE.
    private const long NoPosition = -1;

    /// <param name="groups">The game groups; without them only the configuration is answered.</param>
    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(
        BlazeConfig config, GameManagerHandlers.Groups? groups = null)
    {
        var handlers = new Dictionary<(ushort Component, ushort Command), BlazeHandler>
        {
            [(Component, GetOnlineGameSetupConfig)] = request =>
                Integer(request.Body, "GSGT") is { } mode && config.MatchSetup.SetupModes.Any(m => m == mode)
                    ? new BlazeReply(
                        MatchSetupReplies.SetupConfiguration(config.MatchSetup),
                        Note: "the game setup configuration: only play against the CPU (R-036, T-114)")
                    : new BlazeReply(Declined: true),
        };
        if (groups is null)
        {
            return handlers;
        }

        // A request about the open group.
        void Setup(ushort command, Func<TdfStruct, GameGroup, SetupAttributes, SetupChange> change) =>
            handlers[(Component, command)] = request => groups.Change(
                Integer(request.Body, "GRUP"), (group, kept) => change(request.Body, group, kept));

        // One that also names the user, who must be the one local user.
        void Own(ushort command, Func<TdfStruct, SetupAttributes, SetupChange> change) =>
            Setup(command, (body, _, kept) => Integer(body, "USRI") == config.Login.BlazeId
                ? change(body, kept)
                : Refused("a request for another user (REQ-054)"));

        Setup(OnJoinGameSetupGroup, (body, group, _) => Join(config, body, group));
        Own(AddController, (body, kept) => Add(config, body, kept));
        // The settings themselves are not written into the controller: that was not tried (R-039).
        Own(SetControllerSettings, (body, kept) => HasController(body, kept) ? new SetupChange() : NoController());
        Own(JoinSide, Joining);
        Own(SetTeamInfo, (body, _) => Side(body) is { } side && Whole(body, "FVTI", TeamTags) is { } team
            ? new SetupChange(Game: [Sided("teaminfo", side, team)])
            : Incomplete());
        Setup(SetValidityFlag, (body, _, kept) => kept.State is { } state && Integer(body, "VLDS") is { } validity
            ? new SetupChange(State: With(state, "GVDS", Number(validity)))
            : Refused("a validity without a joined group"));
        // The names and forms of the next two attributes are R-039's guess from the requests.
        Own(SetStartingLinesInfo, (body, _) => Side(body) is { } side && Whole(body, "STRL", StartingLineTags) is { } lines
            ? new SetupChange(Game: [Sided("startinglinesinfo", side, lines)])
            : Incomplete());
        Setup(SetChallengeGameInfo, (body, _, _) => Whole(body, "CHAL", ChallengeTags) is { } challenge
            ? new SetupChange(Game: [("challengeinfo", AttributeText.Write(challenge))])
            : Incomplete());
        // The match takes a side's strategies from this attribute (T-138, R-045).
        Own(SetStrategyInfoList, (body, _) => Side(body) is { } side ? StrategyAttribute(body, side) : Incomplete());
        // From the ready step to the start of the match (T-131, R-042 section 3).
        handlers[(Component, SetReadyFlag)] = request => groups.Change(
            Integer(request.Body, "GSTI"), (_, kept) => Readying(request.Body, kept));
        handlers[(Component, GetMatchmakingPreviewSettings)] = request => Integer(request.Body, "MPGT") == PlayAgainstCpu
            ? new BlazeReply(MatchSetupReplies.Preview(config.MatchSetup), Note: "no matchmaking settings (R-042, T-131)")
            : groups.Refuse("a preview of anything but play against the CPU");
        Setup(SetGameSettingsInfo, (body, _, _) => GameSettings(body));
        // Neither of these two writes an attribute that the game was seen to need.
        Setup(UpdateGameType, (_, _, _) => new SetupChange());
        Setup(SetSoloGameSettings, (_, _, _) => new SetupChange());
        handlers[(Component, GetMatchmakingGameType)] = request => groups.Ask(
            Integer(request.Body, "GSTI"),
            () => Integer(request.Body, "MBLZ") == config.Login.BlazeId && PlayType(request.Body) == "cpu"
                ? new BlazeReply(MatchSetupReplies.LocalGame(), Note: "play a local game against the CPU (R-042, T-131)")
                : groups.Refuse("matchmaking, or a game of anyone but the one user against the CPU"));
        Setup(SetGameState, (body, _, kept) => kept.State is { } state && Integer(body, "GSTA") is { } next
            ? new SetupChange(State: Moved(state, next))
            : Incomplete());
        Own(SetPresenceState, Present);
        foreach (var command in ForOtherPlayers)
        {
            handlers[(Component, command)] = _ => groups.Refuse("requests about other players are not offered");
        }

        return handlers;
    }

    // onJoinGameSetupGroup: the game state, the request's two teams, the user and the presence.
    private static SetupChange Join(BlazeConfig config, TdfStruct body, GameGroup group)
    {
        var setup = config.MatchSetup;
        var initial = Field(body, "INIT") as TdfStruct;
        var user = Field(body, "USER") as TdfStruct;
        if (Integer(body, "NGMT") is not { } mode || !setup.SetupModes.Any(m => m == mode))
        {
            return Refused("not a mode set up in the settings");
        }

        if (Whole(initial, "HTI", TeamTags) is not { } home
            || Whole(initial, "ATI", TeamTags) is not { } away
            || Whole(user, "FVTI", TeamTags) is not { } favourite
            || Field(user, "DSPU") is not TdfText uri
            || Integer(user, "XPLA") is not { } crossplay)
        {
            return Incomplete();
        }

        // GameStateInfo. What is 0 here is a flag or a state that has not begun.
        var state = Message(
            ("ARFL", Number(0)),
            ("GGTP", Number(0)),
            ("GIVR", Number(0)),
            ("GMST", Number(setup.SetupGameState)),
            ("GMTY", Number(PlayAgainstCpu)),
            ("GVDS", Number(setup.SetupValidity)),
            ("HRFL", Number(0)),
            ("HTOB", Number(0)),
            ("IJAB", Number(setup.SetupJoinable)),
            ("ISRL", Number(0)),
            ("MMUI", Number(config.Login.BlazeId)),
            ("NGMT", Number(mode)),
            ("PVGS", Number(0)),
            ("SAGR", Number(0)),
            ("TGT", Number(0)),
            ("TSTM", Number(0)),
            ("XPLE", Number(0)));
        var info = Message(
            ("DSPN", new TdfText(config.Login.DisplayName)),
            ("DSPU", uri),
            ("FVTI", favourite),
            // The one user is required.
            ("IRQU", Number(1)),
            ("PLAT", Number(PlayStation4)),
            ("POID", new TdfText(group.ConsoleUser.ToString(CultureInfo.InvariantCulture))),
            ("XPLA", Number(crossplay)));
        return new SetupChange(
            State: state,
            User: info,
            Game: [Sided("teaminfo", 0, home), Sided("teaminfo", 1, away)],
            Player: [("presencestate", setup.PresenceState.ToString(CultureInfo.InvariantCulture))]);
    }

    // addController: ControllerInfo from the request: local, connected, on no side yet.
    private static SetupChange Add(BlazeConfig config, TdfStruct body, SetupAttributes kept)
    {
        if (Integer(body, "DVCI") is not { } device
            || Field(body, "DSPN") is not TdfText name
            || Field(body, "DSPU") is not TdfText uri
            || Integer(body, "IRQU") is not { } required
            || Integer(body, "PLAT") is not { } platform
            || Field(body, "POID") is not TdfText online
            || Integer(body, "XPLA") is not { } crossplay)
        {
            return Incomplete();
        }

        if (kept.Controller is not null && !HasController(body, kept))
        {
            return Refused("a second controller (REQ-054)");
        }

        return new SetupChange(Controller: Message(
            ("CLTI", Number(0)),
            ("COLR", Number(config.MatchSetup.ControllerColour)),
            ("CSPI", Number(0)),
            ("CTST", new TdfList(TdfType.Message, [])),
            ("DSPN", name.Value.Length == 0 ? new TdfText(config.Login.DisplayName) : name),
            ("DSPU", uri),
            ("DVCI", Number(device)),
            ("ISCN", Number(1)),
            ("ISGS", Number(0)),
            ("ISLC", Number(1)),
            ("ISRE", Number(1)),
            ("ISRU", Number(required)),
            ("JNOR", Number(0)),
            ("PLAT", Number(platform)),
            ("POID", online),
            ("POLC", Number(0)),
            ("POST", Number(NoPosition)),
            ("PRST", Number(config.MatchSetup.PresenceState)),
            ("RGBC", Number(0)),
            ("SIDE", Number(NoSide)),
            ("USRI", Number(config.Login.BlazeId)),
            ("ZISL", Number(1)),
            ("ZIXP", Number(crossplay))));
    }

    // joinSide: the controller takes the side, and the request's favourite team is that side's.
    private static SetupChange Joining(TdfStruct body, SetupAttributes kept)
    {
        if (!HasController(body, kept))
        {
            return NoController();
        }

        if (Side(body) is not { } side || Whole(body, "FVTI", TeamTags) is not { } team)
        {
            return Incomplete();
        }

        return new SetupChange(
            User: kept.User is { } user ? With(user, "FVTI", team) : null,
            Controller: With(kept.Controller!, "SIDE", Number(side)),
            Game: [Sided("teaminfo", side, team)]);
    }

    // setReadyFlag: the side's ready flag in the game state, home (0) or away (1).
    private static SetupChange Readying(TdfStruct body, SetupAttributes kept) =>
        kept.State is { } state && Integer(body, "TMSD") is { } side and (0 or 1) && Integer(body, "IRDY") is { } ready and (0 or 1)
            ? new SetupChange(State: With(state, side == 0 ? "HRFL" : "ARFL", Number(ready)))
            : Incomplete();

    // setGameSettingsInfo: the attribute holds the request's key, an empty list and its flag, as run
    // (R-042 section 3). The game waits for it. What the list holds is unknown.
    private static SetupChange GameSettings(TdfStruct body) =>
        Field(body, "GMSI") is TdfStruct settings && Field(settings, "GSTK") is TdfText key && Integer(settings, "STAF") is { } flag
            ? new SetupChange(Game:
            [
                ("gamesettingsinfo", string.Create(
                    CultureInfo.InvariantCulture,
                    $"{AttributeText.Write(new TdfStruct([new TdfField("GSTK", key)]))},[],{flag}")),
            ])
            : Incomplete();

    // setPresenceState: the player's presence. "In game" while the game is configured moves the group
    // to in game, on which the match starts; the presence alone did not (R-042 section 3).
    private static SetupChange Present(TdfStruct body, SetupAttributes kept)
    {
        if (kept.State is not { } state || Integer(body, "PRST") is not { } presence)
        {
            return Incomplete();
        }

        var starts = presence == PresenceInGame && Integer(state, "GMST") == SetupAttributes.ConfiguringGame;
        return new SetupChange(
            State: starts ? Moved(state, SetupAttributes.InGame) : null,
            Player: [("presencestate", presence.ToString(CultureInfo.InvariantCulture))]);
    }

    // The game state with the one before it kept.
    private static TdfStruct Moved(TdfStruct state, long next) =>
        With(With(state, "PVGS", Number(Integer(state, "GMST") ?? 0)), "GMST", Number(next));

    // The "play_type" value among getMatchmakingGameType's matchmaking values.
    private static string? PlayType(TdfStruct body) => (Field(body, "MGSV") as TdfList)?.Items
        .OfType<TdfStruct>()
        .Where(v => (Field(v, "MVSN") as TdfText)?.Value == "play_type")
        .Select(v => (Field(v, "SVVL") as TdfText)?.Value)
        .FirstOrDefault();

    private static bool HasController(TdfStruct body, SetupAttributes kept) =>
        Integer(kept.Controller, "DVCI") is { } device && Integer(body, "DVCI") == device;

    private static long? Side(TdfStruct body) => Integer(body, "SIDE") is { } side and (0 or 1) ? side : null;

    private static (string Name, string Value) Sided(string name, long side, TdfStruct message) =>
        (string.Create(CultureInfo.InvariantCulture, $"{name}_{side}"), AttributeText.Write(message));

    // The attribute is a list of {strategy, value}, the values of each message in tag order. The
    // game leaves the list out when a side has none to send; then only the version changes.
    private static SetupChange StrategyAttribute(TdfStruct body, long side)
    {
        if (Field(body, "STRA") is not { } sent)
        {
            return new SetupChange();
        }

        if (sent is not TdfList list || !list.Items.All(item => item is TdfStruct message
            && message.Fields.Select(f => f.Tag).Order(StringComparer.Ordinal).SequenceEqual(StrategyTags)
            && message.Fields.All(f => f.Value is TdfInteger)))
        {
            return Incomplete();
        }

        var value = string.Join(',', list.Items.Select(item => "{" + AttributeText.Write((TdfStruct)item) + "}"));
        return new SetupChange(Game: [(string.Create(CultureInfo.InvariantCulture, $"strategiesinfo_{side}"), value)]);
    }

    // A message with exactly these numbers: with one left out, its text form would be read shifted.
    private static TdfStruct? Whole(TdfStruct? holder, string tag, string[] tags) =>
        Field(holder, tag) is TdfStruct message
        && message.Fields.Select(f => f.Tag).Order(StringComparer.Ordinal).SequenceEqual(tags)
        && message.Fields.All(f => f.Value is TdfInteger)
            ? message
            : null;

    private static TdfStruct With(TdfStruct message, string tag, TdfValue value) =>
        new([.. message.Fields.Select(f => f.Tag == tag ? new TdfField(tag, value) : f)]);

    private static SetupChange Refused(string why) => new(Refusal: why);

    private static SetupChange Incomplete() => Refused("the request lacks a value that the attributes need");

    private static SetupChange NoController() => Refused("not the controller that was added");

    private static TdfStruct Message(params (string Tag, TdfValue Value)[] fields) =>
        new([.. fields.Select(f => new TdfField(f.Tag, f.Value))]);

    private static TdfInteger Number(long value) => new(value);

    private static TdfValue? Field(TdfStruct? message, string tag) => message?.Fields.FirstOrDefault(f => f.Tag == tag)?.Value;

    private static long? Integer(TdfStruct? message, string tag) => (Field(message, tag) as TdfInteger)?.Value;
}
