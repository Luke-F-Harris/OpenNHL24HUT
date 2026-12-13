using System.Globalization;
using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Opponents;

namespace Hut.Server;

/// <summary>
/// The GameManager component: the game group of a match's setup (T-128, R-039 section 1), for the
/// one local user. The game asks for the group from a template, reports its link to it, finalizes
/// it and later leaves or destroys it; the notifications the game waits for follow the replies.
/// Matchmaking, other players' games, and any request that names another player or a group this
/// server did not make are refused (REQ-054). The server carries no match traffic: the "mesh"
/// requests report the game's link to its own group. The open group also keeps the attributes
/// that the setup requests change (T-129). One request to create a game is answered (T-150, R-051,
/// ADR-0009 amendment of 2026-12-10): the one the game sends out of a Rivals setup group with a CPU
/// side, for the one local user. That game holds nobody else, has no network, and the setup then
/// moves into it (GameSetup migrateInfo). After the match in it is over, the server tells the game
/// once that the user was removed from it (T-151, R-055, ADR-0009 amendment of 2026-12-11):
/// without that the game waits for ever.
/// </summary>
public static class GameManagerHandlers
{
    public const ushort Component = 4;
    public const ushort CreateGame = 1;
    public const ushort DestroyGame = 2;
    public const ushort AdvanceGameState = 3;
    public const ushort CreateGameTemplate = 10;
    public const ushort FinalizeGameCreation = 15;
    public const ushort LeaveGameByGroup = 22;
    public const ushort MeshEndpointsConnected = 65;
    public const ushort MeshEndpointsDisconnected = 66;
    public const ushort UpdatePrimaryExternalSession = 177;

    public const ushort NotifyGameSetup = 20;
    public const ushort NotifyPlayerJoinCompleted = 30;
    public const ushort NotifyPlayerRemoved = 40;
    public const ushort NotifyGameAttribChange = 80;
    public const ushort NotifyPlayerAttribChange = 90;
    public const ushort NotifyPlatformHostInitialized = 71;
    public const ushort NotifyGameStateChange = 100;

    /// <summary>The online setting (preAuth) that names the group's mode attribute (R-039 section 2).</summary>
    public const string ModeKeySetting = "GAMESETUP_MODE_KEY";

    // joinGame, startMatchmakingScenario, joinGameByUserList, createOrJoinGame, the pseudo and
    // tournament games, the game lists and swapPlayers: the binary's command names.
    private static readonly ushort[] ForOtherPlayers = [9, 16, 30, 45, 50, 51, 90, 99, 100, 101, 111, 112, 152];

    // The user's connection group, as the mesh requests name it (R-039): object type 30722/2.
    private const ushort UserSessions = 30722;
    private const ushort ConnectionGroup = 2;

    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(Groups groups)
    {
        var handlers = new Dictionary<(ushort Component, ushort Command), BlazeHandler>
        {
            [(Component, CreateGame)] = request => groups.MakeOwnGame(request.Body),
            [(Component, AdvanceGameState)] = request => groups.Advance(request.Body),
            [(Component, CreateGameTemplate)] = request => groups.Make(request.Body),
            [(Component, MeshEndpointsConnected)] = request => groups.Connected(request.Body),
            [(Component, FinalizeGameCreation)] = request => groups.Finalize(request.Body),
            [(Component, UpdatePrimaryExternalSession)] = request => groups.ExternalSession(request.Body),
            [(Component, LeaveGameByGroup)] = request => groups.Leave(request.Body),
            [(Component, MeshEndpointsDisconnected)] = request => groups.Disconnected(request.Body),
            [(Component, DestroyGame)] = request => groups.Destroy(request.Body),
        };
        foreach (var command in ForOtherPlayers)
        {
            handlers[(Component, command)] = _ => groups.Refuse("matchmaking and games of other players are not offered");
        }

        return handlers;
    }

    /// <summary>
    /// The groups of this server run. The game has one at a time; the numbers of ended ones are kept
    /// because the game still names them while leaving (R-039 section 1 rows 5 and 6).
    /// </summary>
    /// <param name="newNumber">Gives each group a number never given before.</param>
    public sealed class Groups(BlazeConfig config, Func<long> newNumber, TimeProvider clock)
    {
        private readonly Lock gate = new();
        private readonly HashSet<long> made = [];
        private GameGroup? current;

        // The open group's attributes: made and dropped with it.
        private SetupAttributes? setup;

        // The game the open Rivals setup group asked for, until the setup has moved into it (T-150).
        private GameGroup? own;

        // When the match in the open Rivals game ended, until the game was told it is removed.
        private DateTimeOffset? matchOver;

        private long User => config.Login.BlazeId;

        public BlazeReply Refuse(string why) => new(
            ErrorCode: config.MatchSetup.RefusalErrorCode, Note: $"refused: {why} (REQ-054)");

        public BlazeReply Make(TdfStruct request)
        {
            if (Read(request, out var why) is not { } asked)
            {
                return Refuse(why);
            }

            lock (gate)
            {
                var group = asked with
                {
                    Number = newNumber(),
                    Created = Microseconds(),
                };
                made.Add(group.Number);
                current = group;
                own = null;
                matchOver = null;
                setup = new SetupAttributes(group.Attributes);
                return new BlazeReply(
                    new TdfStruct([Number("GID", group.Number), Number("JGS", 0)]),
                    Note: "a new game group of the one user (R-039, T-128)",
                    Notifications: [Notify(NotifyGameSetup, "NotifyGameSetup", GameGroupReplies.Setup(config.MatchSetup, User, group))]);
            }
        }

        /// <summary>
        /// createGame (4/1, R-051 row 4): a game of the one user for the open Rivals setup group that
        /// has a CPU side. It gets the group's attributes, those of the request and, copied from
        /// them, the two checks the game then reads.
        /// </summary>
        public BlazeReply MakeOwnGame(TdfStruct request)
        {
            if (Field(Field(request, "PLJD") as TdfStruct, "PLDL") is not TdfList { Items: [TdfStruct player] }
                || Integer(Field(player, "USID") as TdfStruct, "ID") != User)
            {
                return Refuse("a game for anyone but the one local user");
            }

            var asked = Attributes(Field(Field(request, "GMCD") as TdfStruct, "ATTR") as TdfMap);
            var roster = asked.FirstOrDefault(a => a.Name == "SA_DESIRED_ROSTERCRC").Value;
            var tuner = asked.FirstOrDefault(a => a.Name == "SA_DESIRED_TUNERSETCRC").Value;
            if (roster is null || tuner is null)
            {
                return Refuse("a game without the roster and tuner checks");
            }

            lock (gate)
            {
                if (current is null || current.IsOwnGame || setup is not { IsRivals: true, Opponent: not null })
                {
                    return Refuse("a game is only made for a Rivals setup with a CPU side");
                }

                List<(string Name, string Value)> added = [.. asked, ("NHL_RosterCRC", roster), ("NHL_TunerCRC", tuner)];
                own = current with
                {
                    Number = newNumber(),
                    Created = Microseconds(),
                    IsOwnGame = true,
                    Added = added,
                    Attributes = [.. current.Attributes.Where(a => added.All(x => x.Name != a.Name)), .. added],
                };
                made.Add(own.Number);
                return new BlazeReply(
                    new TdfStruct([Number("GID", own.Number), Number("JGS", 0)]),
                    Note: "the game's own Rivals game, of the one user and without a network (R-051, T-150)",
                    Notifications: [Notify(NotifyGameSetup, "NotifyGameSetup", GameGroupReplies.Setup(config.MatchSetup, User, own))]);
            }
        }

        /// <summary>
        /// advanceGameState of the game's own game (R-051 row 6): an empty success without the state
        /// notification, which would start the game's 30 second setup timer.
        /// </summary>
        public BlazeReply Advance(TdfStruct request)
        {
            lock (gate)
            {
                return Open(request) is { IsOwnGame: true } ? Success() : NotTheGroup();
            }
        }

        /// <summary>
        /// migrateInfo (2072/490, R-051 row 10): the setup moves from its group into the game's own
        /// game, which is the open group from now on. Answered with the attribute version; with an
        /// empty success the game waits for ever (R-050).
        /// </summary>
        internal BlazeReply Migrate(TdfStruct request)
        {
            if (Integer(request, "UID") != User)
            {
                return Refuse("the setup of another user");
            }

            lock (gate)
            {
                if (own is null || current is null || setup is null
                    || Integer(request, "DGID") != own.Number || Integer(request, "SGID") != current.Number)
                {
                    return NotTheGroup();
                }

                setup.Apply(new SetupChange(Game: own.Added));
                current = own;
                own = null;
                return new BlazeReply(
                    GameGroupReplies.AttributeVersion(current.Number, setup.Version),
                    Note: "the game setup moved into the Rivals game (R-051, T-150)",
                    Notifications:
                    [
                        Notify(
                            NotifyPlayerAttribChange,
                            nameof(NotifyPlayerAttribChange),
                            GameGroupReplies.PlayerAttributes(User, current.Number, setup.Player)),
                        Notify(
                            NotifyGameAttribChange,
                            nameof(NotifyGameAttribChange),
                            GameGroupReplies.GameAttributes(current.Number, setup.Game)),
                    ]);
            }
        }

        /// <summary>
        /// The match in the open Rivals game is over (the game sent its cards): the removal is now
        /// due. Does nothing without such a game.
        /// </summary>
        public void MatchIsOver()
        {
            lock (gate)
            {
                if (current is { IsOwnGame: true })
                {
                    matchOver ??= clock.GetUtcNow();
                }
            }
        }

        /// <summary>
        /// The removal, if it is due: the game asks for its end screens (ContentReporter 2089/4),
        /// which it does a few seconds after the match. Given once; the game is then gone.
        /// </summary>
        public BlazeNotification? RemovalForEndScreens() => Removal(TimeSpan.Zero);

        /// <summary>
        /// The same for a keep-alive ping, in case the game never asks for the end screens: only
        /// when the match has been over for that long.
        /// </summary>
        public BlazeNotification? RemovalOnKeepAlive(TimeSpan after) => Removal(after);

        private BlazeNotification? Removal(TimeSpan after)
        {
            lock (gate)
            {
                if (matchOver is not { } since || clock.GetUtcNow() - since < after || current is not { IsOwnGame: true })
                {
                    return null;
                }

                var game = current.Number;
                End(game);
                // Reason and context 0, as in the runs that reached the end screens (R-055).
                return Notify(
                    NotifyPlayerRemoved,
                    nameof(NotifyPlayerRemoved),
                    GameGroupReplies.PlayerRemoved(User, game, 0, 0));
            }
        }

        /// <summary>Whether the open group's setup is of a Rivals match.</summary>
        public bool InRivalsSetup
        {
            get
            {
                lock (gate)
                {
                    return setup?.IsRivals ?? false;
                }
            }
        }

        /// <summary>Whether the game's own Rivals game is made or open.</summary>
        public bool HasOwnGame
        {
            get
            {
                lock (gate)
                {
                    return own is not null || current is { IsOwnGame: true };
                }
            }
        }

        /// <summary>
        /// The CPU opponent of the match in the game of that number: the Rivals game the setup moved
        /// into. Null for any other number, and if the setup was not of the asked mode: Champions or
        /// Rivals (T-178).
        /// </summary>
        public Opponent? RivalsOpponentOf(long game, bool champions = false)
        {
            lock (gate)
            {
                return current is { IsOwnGame: true } && current.Number == game && setup?.IsChampions == champions
                    ? setup.Opponent
                    : null;
            }
        }

        /// <summary>Whether the open group's match is being prepared or runs (T-131).</summary>
        public bool PreparingMatch
        {
            get
            {
                lock (gate)
                {
                    return setup?.PreparingMatch ?? false;
                }
            }
        }

        // A question about the open group that changes nothing (T-131).
        internal BlazeReply Ask(long? number, Func<GameGroup, SetupAttributes, BlazeReply> answer)
        {
            lock (gate)
            {
                return current is null || setup is null || number != current.Number
                    ? NotTheGroup()
                    : answer(current, setup);
            }
        }

        // A setup request (GameSetup, T-129): its change to the open group's attributes, answered
        // with the new version; the notifications publish the player's attributes, if one was
        // written, and the game's.
        internal BlazeReply Change(long? number, Func<GameGroup, SetupAttributes, SetupChange> change)
        {
            lock (gate)
            {
                if (current is null || setup is null || number != current.Number)
                {
                    return NotTheGroup();
                }

                var wanted = change(current, setup);
                if (wanted.Refusal is { } why)
                {
                    return new BlazeReply(ErrorCode: config.MatchSetup.RefusalErrorCode, Note: $"refused: {why}");
                }

                List<BlazeNotification> after = [];
                if (setup.Apply(wanted))
                {
                    after.Add(Notify(
                        NotifyPlayerAttribChange,
                        nameof(NotifyPlayerAttribChange),
                        GameGroupReplies.PlayerAttributes(User, current.Number, setup.Player)));
                }

                after.Add(Notify(
                    NotifyGameAttribChange,
                    nameof(NotifyGameAttribChange),
                    GameGroupReplies.GameAttributes(current.Number, setup.Game)));
                return new BlazeReply(
                    GameGroupReplies.AttributeVersion(current.Number, setup.Version),
                    Note: "a change of the game setup under a new attribute version (R-039, T-129)",
                    Notifications: after);
            }
        }

        public BlazeReply Connected(TdfStruct request)
        {
            lock (gate)
            {
                return Open(request) is not { } group ? NotTheGroup()
                    : Field(request, "TCG") is not TdfObjectId { Component: UserSessions, Type: ConnectionGroup } target || target.Id != User
                        ? Refuse("a link to anything but the user's own connection")
                        : Success(Notify(NotifyPlayerJoinCompleted, "NotifyPlayerJoinCompleted", GameGroupReplies.JoinCompleted(User, group)));
            }
        }

        public BlazeReply Finalize(TdfStruct request)
        {
            lock (gate)
            {
                if (Open(request) is not { } group)
                {
                    return NotTheGroup();
                }

                var host = Notify(NotifyPlatformHostInitialized, "NotifyPlatformHostInitialized", GameGroupReplies.HostInitialized(User, group.Number));
                var joined = Notify(NotifyPlayerJoinCompleted, "NotifyPlayerJoinCompleted", GameGroupReplies.JoinCompleted(User, group));
                // The game's own game is not told it is ready: that starts its 30 second setup timer,
                // after which it leaves with "Lost connection" (R-051).
                return group.IsOwnGame
                    ? Success(host, joined)
                    : Success(
                        host,
                        Notify(NotifyGameStateChange, "NotifyGameStateChange", GameGroupReplies.ReadyForSetup(group.Number)),
                        joined);
            }
        }

        public BlazeReply ExternalSession(TdfStruct request)
        {
            lock (gate)
            {
                return !Known(Field(request, "CGAM") as TdfStruct, out _) ? NotTheGroup()
                    : Integer(Field(request, "USER") as TdfStruct, "ID") != User ? Refuse("a session of another user")
                    : Success();
            }
        }

        public BlazeReply Leave(TdfStruct request)
        {
            lock (gate)
            {
                if (!Known(request, out var group))
                {
                    return NotTheGroup();
                }

                if (Integer(request, "PID") != User)
                {
                    return Refuse("the removal of another player");
                }

                End(group);
                return Success(Notify(
                    NotifyPlayerRemoved,
                    "NotifyPlayerRemoved",
                    GameGroupReplies.PlayerRemoved(User, group, Integer(request, "REAS") ?? 0, Integer(request, "CNTX") ?? 0)));
            }
        }

        public BlazeReply Disconnected(TdfStruct request)
        {
            lock (gate)
            {
                // The game names the connection group 0 here (R-039's runs).
                return !Known(request, out _) ? NotTheGroup()
                    : Field(request, "TCG") is TdfObjectId target && target.Id != 0 && target.Id != User
                        ? Refuse("a link to another user's connection")
                        : Success();
            }
        }

        public BlazeReply Destroy(TdfStruct request)
        {
            lock (gate)
            {
                if (!Known(request, out var group))
                {
                    return NotTheGroup();
                }

                End(group);
                return new BlazeReply(new TdfStruct([Number("GID", group)]), Note: "the game group is destroyed (R-039)");
            }
        }

        private BlazeReply NotTheGroup() => Refuse("not a game group this server has open");

        // The open group, or the game being made from it, that the request names.
        private GameGroup? Open(TdfStruct request)
        {
            var number = Integer(request, "GID");
            return current is not null && number == current.Number ? current
                : own is not null && number == own.Number ? own
                : null;
        }

        private long Microseconds() => (clock.GetUtcNow() - DateTimeOffset.UnixEpoch).Ticks / TimeSpan.TicksPerMicrosecond;

        private bool Known(TdfStruct? holder, out long group)
        {
            group = Integer(holder, "GID") ?? 0;
            return made.Contains(group);
        }

        private void End(long group)
        {
            if (own?.Number == group)
            {
                own = null;
            }

            if (current?.Number == group)
            {
                current = null;
                setup = null;
                own = null;
                matchOver = null;
            }
        }

        // The group the request asks for, without number and time; null and why if it is not the
        // game setup of the one user, or lacks what the group setup sends back.
        private GameGroup? Read(TdfStruct request, out string why)
        {
            if (Field(request, "TMPN") is not TdfText template || template.Value != config.MatchSetup.TemplateName)
            {
                why = "not the template of the setup configuration";
                return null;
            }

            if (!config.PreAuth.Config.TryGetValue(ModeKeySetting, out var modeKey))
            {
                why = $"the settings send no {ModeKeySetting}, without which the game leaves the group (R-039)";
                return null;
            }

            var attributes = Attributes(Field(request, "TMPA") as TdfMap);
            var mode = attributes.FirstOrDefault(a => a.Name == modeKey).Value;
            if (!config.MatchSetup.SetupModes.Any(m => mode == string.Create(CultureInfo.InvariantCulture, $"OnlineGameSetup_{m}")))
            {
                why = $"the attribute {modeKey} does not name a game setup of a mode in the settings";
                return null;
            }

            if (attributes.Any(a => a.Name == "PLAYER_CAPACITY" && a.Value != "1"))
            {
                why = "a group for more than one player";
                return null;
            }

            var join = Field(request, "PJD") as TdfStruct;
            if (Field(join, "PLDL") is not TdfList { Items: [TdfStruct player] }
                || Field(player, "USID") is not TdfStruct user
                || Integer(user, "ID") != User)
            {
                why = "the players are not the one local user";
                return null;
            }

            var common = Field(request, "CGD") as TdfStruct;
            var platform = Field(user, "AIDS") as TdfStruct;
            var persisted = attributes.FirstOrDefault(a => a.Name == "PERSISTED_GAME_ID").Value;
            if (Field(common, "GVER") is not TdfText version
                || Field(common, "PNET") is not { } address
                || platform is null
                || Integer(Field(platform, "EXID") as TdfStruct, "PSID") is not { } consoleUser
                || Field(user, "NAME") is not TdfText name
                || persisted is null)
            {
                why = "the request lacks a value that the group setup sends back";
                return null;
            }

            why = "";
            return new GameGroup(0, 0, attributes, persisted, version.Value, platform, consoleUser, name.Value, address);
        }

        // The group's attributes: the request's template attributes that are a text or a number,
        // numbers written out, in name order with letter case ignored (R-039 section 1).
        private static List<(string Name, string Value)> Attributes(TdfMap? template) =>
        [
            .. (template?.Entries ?? [])
                .Select(e => (
                    Name: (e.Key as TdfText)?.Value,
                    Value: (e.Value is TdfGeneric generic ? generic.Value : e.Value) switch
                    {
                        TdfText text => text.Value,
                        TdfInteger number => number.Value.ToString(CultureInfo.InvariantCulture),
                        _ => null,
                    }))
                .Where(a => a.Name is not null && a.Value is not null)
                .Select(a => (Name: a.Name!, Value: a.Value!))
                .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase),
        ];

        private static BlazeReply Success(params BlazeNotification[] after) =>
            new(Note: "the game group (R-039, T-128)", Notifications: after);

        private static BlazeNotification Notify(ushort number, string name, TdfStruct body) => new(Component, number, name, body);

        private static TdfValue? Field(TdfStruct? message, string tag) => message?.Fields.FirstOrDefault(f => f.Tag == tag)?.Value;

        private static long? Integer(TdfStruct? message, string tag) => (Field(message, tag) as TdfInteger)?.Value;

        private static TdfField Number(string tag, long value) => new(tag, new TdfInteger(value));
    }
}
