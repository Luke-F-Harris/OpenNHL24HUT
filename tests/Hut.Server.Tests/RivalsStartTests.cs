using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Matches;
using Hut.Data;

namespace Hut.Server.Tests;

/// <summary>
/// The start of a Rivals match (T-150; R-050, R-051): the CPU side the server writes into the
/// Rivals setup, the game's own create-game chain answered with a game of the one user, and the
/// match stored as ranked. The requests are made up, with the fields of logged ones, against a
/// made-up catalog and club.
/// </summary>
public sealed partial class GameGroupTests
{
    private const ushort CreateGame = 1;
    private const ushort AdvanceGameState = 3;
    private const ushort SetupConfiguration = 10;
    private const ushort SetGameType = 340;
    private const ushort Migrate = 490;
    private const ushort SquadLoad = 707;
    private const ushort PostMatch = 4101;
    private const ushort GameModes = 2188;
    private const ushort RegisterStart = 8;
    private const long RivalsSetup = 67;
    private const long RivalsMode = 73;
    private const long FirstRivalsOpponent = 2100000000;
    private const string RosterCheck = "Made-up roster check";

    [Fact]
    public void The_cpu_side_of_a_rivals_setup_gets_a_generated_opponent_with_its_lines_and_strategies()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        var group = RivalsGroup(server);

        var team = server.Send(GameSetup, SetTeam, Side(group, User, 1, Team(0, 0)));

        var game = Map(Published(team, GameAttributes));
        var opponent = OpponentIn(game["teaminfo_1"]);
        Assert.InRange(opponent, FirstRivalsOpponent, FirstRivalsOpponent + 99999);
        Assert.Equal($"-1,0,{opponent},-1,0,-1,0,-1", game["teaminfo_1"]);
        // Without the starting lines the game crashes (R-047).
        Assert.Equal("4,0", game["startinglinesinfo_1"]);
        Assert.Equal("1", game["challengeinfo"]);

        var strategies = server.Send(GameSetup, Strategies, StrategyList(group, 0, (96, 2), (127, 1)));

        var after = Map(Published(strategies, GameAttributes));
        Assert.Equal(("{96,2},{127,1}", "{96,2},{127,1}"), (after["strategiesinfo_0"], after["strategiesinfo_1"]));
        // Asked again for the same setup, the same opponent.
        var again = server.Send(GameSetup, SetTeam, Side(group, User, 1, Team(0, 0)));
        Assert.Equal(opponent, OpponentIn(Map(Published(again, GameAttributes))["teaminfo_1"]));
    }

    [Fact]
    public void A_new_rivals_setup_gets_a_new_opponent()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);

        var first = CpuSide(server, RivalsGroup(server));
        var second = CpuSide(server, RivalsGroup(server));

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void A_squad_battles_setup_keeps_the_team_the_game_sends()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        var group = server.CreateGroup();
        server.Send(GameSetup, JoinGroup, Join(group));
        server.Send(GameSetup, AddController, Controller(group, User, 0));

        var team = server.Send(GameSetup, SetTeam, Side(group, User, 1, Team(0, 0)));
        var strategies = server.Send(GameSetup, Strategies, StrategyList(group, 0, (96, 2)));

        Assert.Equal(NoTeamInfo, Map(Published(team, GameAttributes))["teaminfo_1"]);
        Assert.False(Map(Published(strategies, GameAttributes)).ContainsKey("strategiesinfo_1"));
        Assert.False(Map(Published(strategies, GameAttributes)).ContainsKey("startinglinesinfo_1"));
        AssertRefused(server.Send(GameSetup, SetGameType, GameTypeOf(group, 1)));
        AssertRefused(server.Send(GameManager, CreateGame, OwnGame(User)));
    }

    // R-051, "Replies and notifications needed, in order", rows 2 to 14.
    [Fact]
    public void The_create_game_chain_is_answered_in_order_up_to_a_stored_ranked_match()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        var sent = new List<Dispatched>();
        Dispatched Send(ushort component, ushort command, byte[] body)
        {
            var result = server.Send(component, command, body);
            sent.Add(result);
            return result;
        }

        var setupGroup = RivalsGroup(server);
        var opponent = CpuSide(server, setupGroup);
        Send(GameSetup, Strategies, StrategyList(setupGroup, 0, (96, 2)));
        Send(GameSetup, Ready, ReadyFlag(setupGroup, 0, 1));
        Send(GameSetup, Ready, ReadyFlag(setupGroup, 1, 1));
        Send(GameSetup, Preview, PreviewRequest(1));
        Send(GameSetup, GameSettings, Settings(setupGroup, "1", 0));

        // Row 2: not a local game yet, so the game makes its own.
        var first = Send(GameSetup, MatchType, WhatKind(setupGroup, User, "cpu")).Body();
        Assert.Equal([16L], Numbers(first, "MMRL"));
        AssertPeriodLength(first);

        // Row 3.
        AssertVersion(Send(GameSetup, SetTeam, Side(setupGroup, User, 1, Team(0, 0))), setupGroup);
        AssertVersion(Send(GameSetup, SetGameType, GameTypeOf(setupGroup, 1)), setupGroup);

        // Row 4: a game of the one user without a network, whatever the request asks for.
        var created = Send(GameManager, CreateGame, OwnGame(User));
        var reply = created.Body();
        AssertTags(reply, "GID", "JGS");
        var game = Number(reply, "GID");
        Assert.NotEqual(setupGroup, game);
        Assert.Equal(0, Number(reply, "JGS"));
        var (number, setup) = Assert.Single(Notifications(created));
        Assert.Equal(20, number);
        var made = Message(setup, "GAME");
        Assert.Equal((game, 0L, 255L), (Number(made, "GID"), Number(made, "GGTY"), Number(made, "NTOP")));
        Assert.Equal((1L, 0L), (Number(made, "MCAP"), Number(made, "VOIP")));
        var attributes = Attributes(created);
        Assert.Equal("OnlineGameSetup_67", attributes["NHL_GAMETYPE"]);
        Assert.Equal("5", attributes["NHL_PeriodLength"]);
        Assert.Equal(RosterCheck, attributes["SA_DESIRED_ROSTERCRC"]);
        Assert.Equal(RosterCheck, attributes["NHL_RosterCRC"]);
        Assert.Equal("0", attributes["SA_DESIRED_TUNERSETCRC"]);
        Assert.Equal("0", attributes["NHL_TunerCRC"]);
        Assert.Equal("", attributes["SA_MODE_TYPE"]);
        Assert.Single(Assert.IsType<TdfList>(Value(setup, "PROS")).Items);

        // Row 5.
        var configuration = Send(GameSetup, SetupConfiguration, Encode(Field("GSGT", 0))).Body();
        Assert.Equal("HUTLOCAL", Text(configuration, "OTMP"));

        // Row 6: no state change, which would start the game's 30 second setup timer.
        var advanced = Send(GameManager, AdvanceGameState, Encode(Field("GID", game), Field("GSTA", 130)));
        AssertEmptySuccess(advanced);
        Assert.Empty(Notifications(advanced));

        // Rows 7 to 9.
        var linked = Send(GameManager, MeshConnected, Mesh(game, User));
        AssertEmptySuccess(linked);
        Assert.Equal([(ushort)30], Notifications(linked).Select(n => n.Number));
        var finalized = Send(GameManager, Finalize, FinalizeRequest(game));
        AssertEmptySuccess(finalized);
        Assert.Equal([(ushort)71, (ushort)30], Notifications(finalized).Select(n => n.Number));
        for (var i = 0; i < 3; i++)
        {
            AssertEmptySuccess(Send(GameManager, ExternalSession, SessionUpdate(game, User)));
        }

        // Row 10: the setup moves into the new game.
        var migrated = Send(GameSetup, Migrate, MigrateRequest(game, setupGroup, User));
        AssertVersion(migrated, game);
        Assert.Equal([PlayerAttributes, GameAttributes], Notifications(migrated).Select(n => n.Number));
        var moved = Map(Published(migrated, GameAttributes));
        Assert.Equal(game, Number(Published(migrated, GameAttributes), "GID"));
        Assert.Equal(game, Number(Published(migrated, PlayerAttributes), "GID"));
        Assert.Equal(opponent, OpponentIn(moved["teaminfo_1"]));
        Assert.Equal("4,0", moved["startinglinesinfo_1"]);
        Assert.Equal(RosterCheck, moved["NHL_RosterCRC"]);

        // Row 11: leaving the setup group leaves the new game open.
        AssertEmptySuccess(Send(GameManager, Leave, LeaveRequest(setupGroup, User, 8, 0)));
        AssertEmptySuccess(Send(GameManager, MeshDisconnected, Mesh(setupGroup, 0)));

        // Row 12: now a local game.
        var second = Send(GameSetup, MatchType, WhatKind(game, User, "cpu")).Body();
        Assert.Equal([17L], Numbers(second, "MMRL"));
        AssertPeriodLength(second);

        // Row 13.
        AssertVersion(Send(GameSetup, SoloSettings, Solo(game)), game);
        AssertVersion(Send(GameSetup, GameStateSet, SetState(game, 8)), game);
        var squad = Send(CardHouse, SquadLoad, SquadOf(opponent)).Body();
        Assert.Equal(opponent, Number(squad, "UID"));
        Assert.Equal(20, Assert.IsType<TdfList>(Value(squad, "PLRS")).Items.Count);
        Assert.NotEqual("", Text(squad, "NAME"));
        foreach (var user in new[] { User, opponent })
        {
            var info = Send(CardHouse, RivalsInfo, Encode(Field("USER", user))).Body();
            Assert.Equal((user, 1L), (Number(info, "USER"), Number(info, "DVID")));
        }

        AssertVersion(Send(GameSetup, Presence, SetPresence(game, User, 4)), game);

        // Row 14.
        var registered = Send(GameModes, RegisterStart, Registration(game));
        var match = Assert.Single(world.Store.Load()!.Matches);
        Assert.Equal(match.Id, Number(registered.Body(), "ID"));
        Assert.Equal(MatchState.Started, match.State);
        var started = match.Started;
        Assert.Equal((73, true), (started.Mode, started.Ranked));
        Assert.Equal((-1L, 2L, false), (started.Difficulty, started.PeriodLength, started.Home));
        Assert.Equal(
            (opponent, Text(squad, "NAME"), Text(squad, "TMAB"), (int)Number(squad, "RTNG")),
            (started.Opponent.UserId, started.Opponent.Name, started.Opponent.Abbreviation, started.Opponent.Overall));
        Assert.Equal(20, started.Opponent.Players.Distinct().Count());

        // REQ-054: no peer-to-peer setting and nobody else's connection in anything sent.
        var bodies = sent
            .SelectMany(r => (r.Notifications ?? []).Select(n => TdfDecoder.Decode(n.Frame.Body.Span)))
            .ToList();
        Assert.All(
            bodies.Where(b => b.Fields.Any(f => f.Tag == "GAME")),
            b => Assert.Equal(255, Number(Message(b, "GAME"), "NTOP")));
        Assert.All(
            bodies.SelectMany(b => Under(b, "ADMN", "CONG", "HPID", "HSES", "PHID", "PID", "UID")),
            n => Assert.Equal(User, n));
    }

    // REQ-043 (T-153): the game takes the difficulty from the attributes of 2072/50 (R-042).
    [Fact]
    public void The_match_type_carries_the_cpu_difficulty_of_the_division()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world, fromLadder: true);
        var group = RivalsGroup(server);
        CpuSide(server, group);

        var reply = server.Send(GameSetup, MatchType, WhatKind(group, User, "cpu")).Body();

        var attributes = Assert.IsType<TdfList>(Value(reply, "ATRL")).Items.Cast<TdfStruct>()
            .ToDictionary(a => Text(a, "NAME"), a => Text(a, "VALU"));
        // A new club is in division 6, which plays at Pro (2).
        Assert.Equal("2", attributes["NHL_SkillLevel"]);
        Assert.Equal("5", attributes["NHL_PeriodLength"]);
    }

    [Fact]
    public void In_a_rivals_setup_the_rivals_info_is_the_ladders()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world, fromLadder: true);
        var group = RivalsGroup(server);
        var opponent = CpuSide(server, group);

        foreach (var user in new[] { User, opponent })
        {
            var info = server.Send(CardHouse, RivalsInfo, Encode(Field("USER", user))).Body();

            Assert.Equal((6L, user), (Number(info, "DVID"), Number(info, "USER")));
            Assert.All(["WINS", "LOSS", "OTLS"], tag => Assert.Equal(0, Number(info, tag)));
        }
    }

    // R-055: the game asks it at every pause and period break.
    [Fact]
    public void The_post_match_information_of_the_one_user_is_answered()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);

        var reply = server.Send(CardHouse, PostMatch, Encode(Field("USER", User))).Body();

        AssertTags(
            reply, "CDVA", "CUDV", "CUHC", "CURD", "CURV", "CUSK", "ERGL", "ERRS", "MHCP", "PDVA", "PLGM", "PLMT",
            "PRDV", "PRHC", "PROC", "PRRV", "PRSK", "RCDN", "RELG", "REMN", "RPDN", "RVLT");
        Assert.Equal((1L, 1L, 500L), (Number(reply, "CUDV"), Number(reply, "PRDV"), Number(reply, "CUSK")));
        Assert.Empty(Assert.IsType<TdfList>(Value(reply, "PLGM")).Items);
        Assert.NotEmpty(Assert.IsType<TdfList>(Value(reply, "RVLT")).Items);
        AssertRefused(server.Send(CardHouse, PostMatch, Encode(Field("USER", Other))));
    }

    // REQ-054.
    [Theory]
    [InlineData("two players")]
    [InlineData("another user")]
    [InlineData("no player")]
    [InlineData("no roster check")]
    [InlineData("no game data")]
    public void A_game_that_is_not_the_one_users_is_refused(string what)
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        var group = RivalsGroup(server);
        CpuSide(server, group);

        var result = server.Send(GameManager, CreateGame, what switch
        {
            "two players" => OwnGame(User, Other),
            "another user" => OwnGame(Other),
            "no player" => OwnGame(),
            "no roster check" => OwnGame([User], withRosterCheck: false),
            _ => Encode(),
        });

        AssertRefused(result);
        // Nothing was made: no setup configuration for a game of its own, and no number was used.
        Assert.False(server.Send(GameSetup, SetupConfiguration, Encode(Field("GSGT", 0))).Handled);
        Assert.Equal(group + 1, server.CreateGroup());
    }

    [Fact]
    public void A_game_is_only_made_for_a_rivals_setup_with_a_cpu_side()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);

        AssertRefused(server.Send(GameManager, CreateGame, OwnGame(User)));
        RivalsGroup(server);
        AssertRefused(server.Send(GameManager, CreateGame, OwnGame(User)));
        Assert.False(server.Send(GameSetup, SetupConfiguration, Encode(Field("GSGT", 0))).Handled);
    }

    // REQ-054.
    [Theory]
    [InlineData("another user's move")]
    [InlineData("a game never made")]
    [InlineData("another group moved")]
    [InlineData("a state of another game")]
    [InlineData("a link to another user")]
    [InlineData("another kind of game")]
    [InlineData("the squad of nobody")]
    public void A_request_of_the_chain_that_does_not_fit_is_refused(string what)
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        var group = RivalsGroup(server);
        var opponent = CpuSide(server, group);
        var game = Number(server.Send(GameManager, CreateGame, OwnGame(User)).Body(), "GID");

        var result = what switch
        {
            "another user's move" => server.Send(GameSetup, Migrate, MigrateRequest(game, group, Other)),
            "a game never made" => server.Send(GameSetup, Migrate, MigrateRequest(game + 7, group, User)),
            "another group moved" => server.Send(GameSetup, Migrate, MigrateRequest(game, group + 7, User)),
            "a state of another game" => server.Send(GameManager, AdvanceGameState, Encode(Field("GID", group), Field("GSTA", 130))),
            "a link to another user" => server.Send(GameManager, MeshConnected, Mesh(game, Other)),
            "another kind of game" => server.Send(GameSetup, SetGameType, GameTypeOf(group, 2)),
            _ => server.Send(CardHouse, RivalsInfo, Encode(Field("USER", opponent + 7))),
        };

        AssertRefused(result);
    }

    [Theory]
    [InlineData("the setup group")]
    [InlineData("a game not yet moved into")]
    [InlineData("another number")]
    public void A_rivals_match_of_any_other_game_is_not_stored(string what)
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        var group = RivalsGroup(server);
        CpuSide(server, group);
        var game = Number(server.Send(GameManager, CreateGame, OwnGame(User)).Body(), "GID");
        if (what == "another number")
        {
            server.Send(GameSetup, Migrate, MigrateRequest(game, group, User));
        }

        var result = server.Send(GameModes, RegisterStart, Registration(what switch
        {
            "the setup group" => group,
            "a game not yet moved into" => game,
            _ => game + 7,
        }));

        AssertRefused(result);
        Assert.Empty(world.Store.Load()!.Matches);
    }

    // ADR-0006: an abandoned ranked match counts as a loss.
    [Fact]
    public void A_rivals_match_left_without_a_result_is_an_abandoned_loss_at_the_next_sign_in()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        var group = RivalsGroup(server);
        CpuSide(server, group);
        var game = Number(server.Send(GameManager, CreateGame, OwnGame(User)).Body(), "GID");
        server.Send(GameSetup, Migrate, MigrateRequest(game, group, User));
        server.Send(GameModes, RegisterStart, Registration(game));

        MatchHandlers.SessionBegins(world.Store);

        var match = Assert.Single(world.Store.Load()!.Matches);
        Assert.Equal((MatchState.Abandoned, MatchOutcome.Loss), (match.State, match.Outcome));
    }

    // A server with a saved made-up club. With the ladder, the Rivals screens and the CPU
    // difficulty come from the stored ladder, as in the real server (T-153).
    private TestServer RivalsServer(
        CatalogWorld world, bool fromLadder = false, Hut.Core.Milestones.MilestoneConfig? milestones = null,
        Hut.Core.Champions.ChampionsConfig? champions = null)
    {
        world.Created();
        var config = Setup("");
        var whole = HutConfig.Parse("{}", Path.GetTempPath());
        var numbers = new GroupNumbers(GroupNumbers.PathIn(root), config.MatchSetup.FirstGroupNumber);
        var clock = new Clock();
        var groups = new GameManagerHandlers.Groups(config, numbers.Next, clock);
        var ladder = new RivalsLadder(world.Store, world.CatalogPath, whole.Ladder, whole.Packs, whole.StarterClub);
        var rules = champions ?? whole.Champions;
        var runs = new ChampionsRuns(world.Store, world.CatalogPath, rules, whole.Packs, whole.StarterClub);
        var seed = 0;
        var rivals = new RivalsOpponents(
            config, whole.StarterClub, whole.Strength, world.CatalogPath, world.Store, () => ++seed,
            () => ladder.ForOpponent().Bonus, runs.OpponentBonus);
        return new TestServer(
            new Dispatcher(
                config,
                LoginHandlers.Create(config, groups)
                    .Concat(CardHouseHandlers.Create(
                        config, whole.StarterClub, world.CatalogPath, world.Store, new Clock(), whole.Strength, whole.Packs,
                        rivals, groups, fromLadder ? whole.Ladder : null))
                    .Concat(MatchHandlers.Create(
                        config, whole.Matches, whole.StarterClub, world.CatalogPath, world.Store, whole.Strength,
                        groups, ladder, milestones, runs))
                    .Concat(GameSetupHandlers.Create(
                        config, groups, rivals,
                        fromLadder ? () => whole.Ladder.Difficulty(ladder.Standing().Division) : null, rules))
                    .Concat(GameManagerHandlers.Create(groups))
                    .ToDictionary(),
                () => groups.RemovalOnKeepAlive(TimeSpan.FromSeconds(whole.Matches.RivalsRemovalAfterSeconds))),
            clock,
            ladder,
            runs);
    }

    // A joined Rivals setup group with the player on side 0.
    private static long RivalsGroup(TestServer server) => CpuMatchGroup(server, RivalsSetup);

    // The same for any setup mode in which the CPU gets a generated opponent.
    private static long CpuMatchGroup(TestServer server, long mode)
    {
        var group = Number(server.Create(new Template { Mode = (int)mode }).Body(), "GID");
        server.Send(GameSetup, JoinGroup, Join(group, mode: (int)mode));
        server.Send(GameSetup, AddController, Controller(group, User, 0));
        server.Send(GameSetup, JoinSide, Side(group, User, 0, Team(User, 0)));
        return group;
    }

    // The team the game sends for the other side, without a team; the opponent's user number.
    private static long CpuSide(TestServer server, long group) => OpponentIn(
        Map(Published(server.Send(GameSetup, SetTeam, Side(group, User, 1, Team(0, 0))), GameAttributes))["teaminfo_1"]);

    // CTID is the third value of TeamInfo.
    private static long OpponentIn(string teamInfo) =>
        long.Parse(teamInfo.Split(',')[2], System.Globalization.CultureInfo.InvariantCulture);

    private static byte[] GameTypeOf(long group, long type) => Encode(Field("GMTY", type), Field("GRUP", group));

    private static byte[] OwnGame(params long[] users) => OwnGame(users, withRosterCheck: true);

    private static byte[] OwnGame(long[] users, bool withRosterCheck)
    {
        List<(string Name, string Value)> attributes =
            [("NHL_PeriodLength", "5"), ("SA_DESIRED_TUNERSETCRC", "0"), ("SA_MODE_TYPE", "")];
        if (withRosterCheck)
        {
            attributes.Insert(1, ("SA_DESIRED_ROSTERCRC", RosterCheck));
        }

        return Encode(
            new TdfField("CMGD", new TdfStruct([Field("GGTY", 0)])),
            new TdfField("GMCD", new TdfStruct(
            [
                new TdfField("ATTR", new TdfMap(
                    TdfType.Text,
                    TdfType.Text,
                    [.. attributes.Select(a => ((TdfValue)new TdfText(a.Name), (TdfValue)new TdfText(a.Value)))])),
                // The peer-to-peer topology the game asks for.
                Field("NTOP", 130),
            ])),
            new TdfField("PLJD", new TdfStruct(
            [
                new TdfField("PLDL", new TdfList(
                    TdfType.Message,
                    [.. users.Select(id => (TdfValue)new TdfStruct([new TdfField("USID", new TdfStruct([Field("ID", id)]))]))])),
            ])));
    }

    private static byte[] MigrateRequest(long game, long group, long user) => Encode(
        Field("DGID", game), Field("MGI", 0), Field("PRST", 0), Field("SGID", group), Field("SSID", 0), Field("UID", user));

    private static byte[] SquadOf(long user) => Encode(Field("SQID", 0), Field("TYPE", 0), Field("UID", user));

    private static byte[] Registration(long game, long mode = RivalsMode) => Encode(
        Field("DIFF", -1), Field("EVID", 0), Field("GMID", game), Field("GMOD", mode), Field("PDLN", 2),
        Field("UID", User), Field("USHM", 0));

    private static void AssertVersion(Dispatched result, long group)
    {
        var entry = Assert.IsType<TdfStruct>(Assert.Single(Assert.IsType<TdfList>(Value(result.Body(), "GIVL")).Items));
        Assert.Equal(group, Number(entry, "GRUP"));
        Assert.True(Number(Message(entry, "VINF"), "VNUM") > 0);
    }

    // The period length of the Rivals settings, in the attributes of the 2072/50 reply.
    private static void AssertPeriodLength(TdfStruct reply)
    {
        var attribute = Assert.IsType<TdfStruct>(Assert.Single(Assert.IsType<TdfList>(Value(reply, "ATRL")).Items));
        Assert.Equal(("NHL_PeriodLength", "5"), (Text(attribute, "NAME"), Text(attribute, "VALU")));
    }
}
