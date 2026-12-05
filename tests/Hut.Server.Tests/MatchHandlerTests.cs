using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Matches;
using Hut.Core.Opponents;
using Hut.Data;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Server.Tests;

/// <summary>
/// A played match (T-119, R-040, design 3.6, REQ-011, 020, 031): its registration, the result from
/// the offline game report recorded once with its reward, the end without a result by quitting, the
/// next match or the next session, and the replies of the post-game screens. The requests are made
/// up, with the fields R-040 names.
/// </summary>
public sealed class MatchHandlerTests : IDisposable
{
    private const ushort CardHouse = 2148;
    private const ushort GameModes = 2188;
    private const ushort Reporting = 28;
    private const ushort Authentication = 1;
    private const long Number = 3;
    private const long SquadBattles = 72;

    private const string Ranked = """{ "matches": { "mode_kinds": { "72": "ranked" } } }""";

    private readonly CatalogWorld world = new();

    public MatchHandlerTests() => world.Created();

    public void Dispose() => world.Dispose();

    private static long User => HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Login.BlazeId;

    private long Coins => world.Store.Load()!.Coins;

    private IReadOnlyList<SavedMatch> Matches => world.Store.Load()!.Matches;

    [Fact]
    public void Registering_a_match_stores_it_open_with_the_listed_opponent_and_gives_its_number()
    {
        var server = Server();

        var reply = server.Send(GameModes, 8, Start(place: 2, difficulty: 3, period: 4, home: 1)).Body();

        var match = Assert.Single(Matches);
        Assert.Equal(["ID"], reply.Fields.Select(f => f.Tag));
        Assert.Equal(match.Id, Value(reply, "ID"));
        var config = HutConfig.Parse("{}", Path.GetTempPath());
        var listed = OpponentSquads.Generate(
            CatalogReader.Open(world.CatalogPath).Players(), config.StarterClub, config.Blaze.SquadBattles, config.Strength)[1];
        var started = match.Started;
        Assert.Equal(MatchState.Started, match.State);
        Assert.Equal((72, false, listed.Seed), (started.Mode, started.Ranked, started.Seed));
        Assert.Equal((3L, 4L, true), (started.Difficulty, started.PeriodLength, started.Home));
        Assert.Equal(
            (2, listed.UserId, listed.Club.Name, listed.Club.Abbreviation, listed.Overall),
            (started.Opponent.Place, started.Opponent.UserId, started.Opponent.Name, started.Opponent.Abbreviation, started.Opponent.Overall));
        Assert.Equal(listed.Cards.Select(c => c.Player.GameId), started.Opponent.Players);
    }

    [Theory]
    [InlineData(2, 1, false, false, MatchOutcome.Win, 600)]
    [InlineData(0, 5, false, false, MatchOutcome.Loss, 300)]
    [InlineData(0, 1, true, false, MatchOutcome.OvertimeLoss, 400)]
    [InlineData(0, 1, true, true, MatchOutcome.OvertimeLoss, 400)]
    [InlineData(1, 0, true, true, MatchOutcome.Win, 600)]
    public void The_offline_game_report_records_the_result_and_credits_its_reward(
        int goals, int against, bool overtime, bool shootout, MatchOutcome outcome, int reward)
    {
        var server = Server();
        var id = Register(server, 1);
        var before = Coins;

        var result = server.Send(Reporting, 2, MadeUpReport.Of(User, 1, goals, against, overtime, shootout, number: 5));

        AssertEmptySuccess(result);
        var notification = Assert.Single(result.Notifications!);
        Assert.Equal((Reporting, (ushort)114), (notification.Frame.Component, notification.Frame.Command));
        var told = TdfDecoder.Decode(notification.Frame.Body.Span);
        Assert.Equal(["EROR", "FNL", "GHID", "GRID"], told.Fields.Select(f => f.Tag));
        Assert.Equal((0L, 1L, id, 5L), (Value(told, "EROR"), Value(told, "FNL"), Value(told, "GHID"), Value(told, "GRID")));
        var match = Assert.Single(Matches);
        Assert.Equal((MatchState.Finished, new MatchScore(goals, against, overtime, shootout)), (match.State, match.Score));
        Assert.Equal((outcome, (long)reward), (match.Outcome, match.Reward));
        Assert.NotNull(match.FinishedAt);
        Assert.Equal(before + reward, Coins);
        world.Store.Verify();
    }

    [Fact]
    public void The_rewards_come_from_the_settings()
    {
        var server = Server("""{ "matches": { "rewards": { "win": 41 } } }""");
        Register(server, 1);
        var before = Coins;

        server.Send(Reporting, 2, MadeUpReport.Of(User, 1, 3, 0));

        Assert.Equal(before + 41, Coins);
    }

    [Fact]
    public void The_same_report_sent_twice_is_answered_again_and_changes_nothing()
    {
        var server = Server();
        var id = Register(server, 1);
        var report = MadeUpReport.Of(User, 1, 2, 1);
        server.Send(Reporting, 2, report);
        var before = Dump();

        var again = server.Send(Reporting, 2, report);

        AssertEmptySuccess(again);
        Assert.Equal(id, Value(TdfDecoder.Decode(Assert.Single(again.Notifications!).Frame.Body.Span), "GHID"));
        Assert.Equal(before, Dump());

        // Also when the next match against the same opponent has started meanwhile.
        Register(server, 1);
        before = Dump();
        AssertEmptySuccess(server.Send(Reporting, 2, report));
        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_report_while_no_match_is_open_is_answered_with_success_and_changes_nothing()
    {
        var server = Server();
        var before = Dump();

        AssertEmptySuccess(server.Send(Reporting, 2, MadeUpReport.Of(User, 1, 2, 1)));

        Assert.Equal(before, Dump());
    }

    [Theory]
    [InlineData("another opponent")]
    [InlineData("a level score")]
    [InlineData("another user")]
    [InlineData("CHAL")]
    [InlineData("SCOR")]
    [InlineData("OSCO")]
    [InlineData("OVRT")]
    [InlineData("SHOO")]
    [InlineData("no fields")]
    public void A_report_that_cannot_be_recorded_is_refused_and_changes_nothing(string wrong)
    {
        var server = Server();
        Register(server, 2);
        var before = Dump();
        var report = wrong switch
        {
            "another opponent" => MadeUpReport.Of(User, 1, 2, 1),
            "a level score" => MadeUpReport.Of(User, 2, 2, 2),
            "another user" => MadeUpReport.Of(User + 1, 2, 2, 1),
            "no fields" => [],
            _ => MadeUpReport.Of(User, 2, 2, 1, leftOut: wrong),
        };

        var result = server.Send(Reporting, 2, report);

        Assert.True(result.Handled);
        Assert.Equal(FrameKind.ErrorReply, result.Reply!.Kind);
        Assert.Null(result.Notifications);
        Assert.Equal(before, Dump());
    }

    [Theory]
    [InlineData("INSERT ON ledger")]
    [InlineData("UPDATE ON club")]
    public void A_failure_part_way_answers_with_an_error_and_changes_nothing(string at)
    {
        var server = Server();
        Register(server, 1);
        Execute($"CREATE TRIGGER stop BEFORE {at} BEGIN SELECT RAISE(ABORT, 'made to fail'); END");
        var before = Dump();

        var result = server.Send(Reporting, 2, MadeUpReport.Of(User, 1, 2, 1));

        Assert.Equal(FrameKind.ErrorReply, result.Reply!.Kind);
        Assert.Equal(before, Dump());
    }

    [Theory]
    [InlineData(305)]
    [InlineData(406)]
    public void The_start_of_play_and_the_cards_after_the_match_get_empty_successes_and_record_nothing(int command)
    {
        var server = Server();
        Register(server, 1);
        var before = Dump();

        AssertEmptySuccess(server.Send(CardHouse, (ushort)command, Body(("UID", User))));

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void Quitting_an_unranked_match_records_no_result()
    {
        var server = Server();
        var id = Register(server, 1);
        var coins = Coins;

        AssertEmptySuccess(server.Send(GameModes, 9, Finish(id)));

        Assert.Empty(Matches);
        Assert.Equal(coins, Coins);
        // A report that came after all would find no open match.
        server.Send(Reporting, 2, MadeUpReport.Of(User, 1, 2, 1));
        Assert.Empty(Matches);
        Assert.Equal(coins, Coins);
    }

    [Fact]
    public void Quitting_a_ranked_match_records_an_abandoned_loss_with_no_reward()
    {
        var server = Server(Ranked);
        var id = Register(server, 1);
        var coins = Coins;

        AssertEmptySuccess(server.Send(GameModes, 9, Finish(id)));

        AssertAbandoned(Assert.Single(Matches), id);
        Assert.Equal(coins, Coins);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_finish_message_of_a_recorded_or_unknown_number_changes_nothing(bool ranked)
    {
        var server = Server(ranked ? Ranked : "{}");
        var recorded = Register(server, 1);
        server.Send(Reporting, 2, MadeUpReport.Of(User, 1, 2, 1));
        var open = Register(server, 2);
        var before = Dump();

        AssertEmptySuccess(server.Send(GameModes, 9, Finish(recorded)));
        AssertEmptySuccess(server.Send(GameModes, 9, Finish(open + 1000)));
        AssertEmptySuccess(server.Send(GameModes, 9, Body(("STAT", 3))));

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_ranked_match_left_without_a_report_is_abandoned_when_the_next_match_starts()
    {
        var server = Server(Ranked);
        var first = Register(server, 1);
        var coins = Coins;

        var second = Register(server, 2);

        Assert.Equal(2, Matches.Count);
        AssertAbandoned(Matches[0], first);
        Assert.Equal((second, MatchState.Started), (Matches[1].Id, Matches[1].State));
        Assert.Equal(coins, Coins);
    }

    [Fact]
    public void A_ranked_match_left_without_a_report_is_abandoned_at_the_next_session_after_a_restart()
    {
        var id = Register(Server(Ranked), 1);
        var coins = Coins;

        // A new server on the same files, and the game signs in again.
        var again = Server(Ranked, ClubStore.Open(world.ClubPath));
        var login = again.Send(Authentication, 10, Body());

        Assert.Equal(FrameKind.Reply, login.Reply!.Kind);
        Assert.Contains("abandoned", login.ReplyNote);
        AssertAbandoned(Assert.Single(Matches), id);
        Assert.Equal(coins, Coins);
    }

    [Fact]
    public void An_unranked_match_left_without_a_report_records_no_result_at_the_next_match()
    {
        var server = Server();
        var first = Register(server, 1);
        var coins = Coins;

        var second = Register(server, 2);

        Assert.True(second > first);
        Assert.Equal([second], Matches.Select(m => m.Id));
        Assert.Equal(coins, Coins);
    }

    [Fact]
    public void An_unranked_match_stays_open_over_a_restart_and_a_new_session_and_its_report_is_then_recorded()
    {
        var id = Register(Server(), 1);

        var again = Server(store: ClubStore.Open(world.ClubPath));
        again.Send(Authentication, 10, Body());

        Assert.Equal((id, MatchState.Started), (Assert.Single(Matches).Id, Matches[0].State));
        again.Send(Reporting, 2, MadeUpReport.Of(User, 1, 2, 1));
        Assert.Equal(MatchState.Finished, Assert.Single(Matches).State);
    }

    [Fact]
    public void A_recorded_result_and_the_coins_are_there_after_a_restart()
    {
        var server = Server();
        Register(server, 1);
        server.Send(Reporting, 2, MadeUpReport.Of(User, 1, 2, 1));
        var coins = Coins;

        var store = ClubStore.Open(world.ClubPath);
        Server(store: store).Send(Authentication, 10, Body());

        store.Verify();
        Assert.Equal(coins, store.Load()!.Coins);
        Assert.Equal(MatchState.Finished, Assert.Single(store.Load()!.Matches).State);
    }

    [Theory]
    // A mode the settings do not name, and a place no opponent is listed at.
    [InlineData(5L, 1L)]
    [InlineData(SquadBattles, 0L)]
    [InlineData(SquadBattles, 5L)]
    public void A_match_that_cannot_be_stored_is_refused_and_still_ends_the_open_one(long mode, long place)
    {
        var server = Server(Ranked);
        var open = Register(server, 1);

        var result = server.Send(GameModes, 8, Start(place: place, mode: mode));

        Assert.Equal(FrameKind.ErrorReply, result.Reply!.Kind);
        AssertAbandoned(Assert.Single(Matches), open);
    }

    [Fact]
    public void Without_a_club_a_match_is_left_to_the_default_reply()
    {
        using var empty = new CatalogWorld();

        var result = Server(store: empty.Store, catalog: empty.CatalogPath).Send(GameModes, 8, Start(place: 1));

        Assert.False(result.Handled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_match_info_is_always_a_success_with_the_ranks_and_no_battle_points(bool played)
    {
        var server = Server();
        if (played)
        {
            Register(server, 2);
            server.Send(Reporting, 2, MadeUpReport.Of(User, 2, 2, 1));
        }

        var reply = server.Send(CardHouse, 4004, Body(("BID", 2), ("UID", User))).Body();

        Assert.Equal(
            ["DIFF", "FNBP", "GOAL", "ID", "MCMP", "MODI", "MRST", "PNTS", "PRBP", "RNKS", "SEAS", "SKIL"],
            reply.Fields.Select(f => f.Tag));
        Assert.Equal(2, Value(reply, "ID"));
        Assert.All(["FNBP", "GOAL", "MCMP", "MRST", "PNTS", "PRBP", "SKIL"], tag => Assert.Equal(0, Value(reply, tag)));
        var battles = HutConfig.Parse("{}", Path.GetTempPath()).Blaze.SquadBattles;
        var ranks = Assert.IsType<TdfList>(reply.Fields.Single(f => f.Tag == "RNKS").Value);
        Assert.Equal(battles.Tiers.Count, ranks.Items.Count);
        Assert.All(ranks.Items, r => Assert.Equal(["ASST", "BPS", "TIER", "TNAM"], ((TdfStruct)r).Fields.Select(f => f.Tag)));
    }

    [Fact]
    public void The_rewards_of_a_recorded_match_are_the_coins_it_credited()
    {
        var server = Server();
        var id = Register(server, 1);
        server.Send(Reporting, 2, MadeUpReport.Of(User, 1, 2, 1));

        var reply = server.Send(CardHouse, 1101, Body(("GMID", id), ("UID", User))).Body();

        Assert.Equal(
            ["BONU", "COML", "CONS", "FANA", "GMDF", "GMID", "HHIS", "HHMO", "PKID", "SKIL", "TTLC", "WONG"],
            reply.Fields.Select(f => f.Tag));
        Assert.Equal((id, 600L, 600L, Coins), (Value(reply, "GMID"), Value(reply, "COML"), Value(reply, "CONS"), Value(reply, "TTLC")));
        Assert.Equal((0L, 0L, 0L), (Value(reply, "SKIL"), Value(reply, "FANA"), Value(reply, "WONG")));
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("open")]
    [InlineData("abandoned")]
    [InlineData("no club database")]
    public void The_rewards_of_a_match_without_a_result_are_a_success_with_nothing(string match)
    {
        var server = Server(Ranked);
        var id = Register(server, 1);
        if (match == "abandoned")
        {
            Register(server, 2);
        }

        if (match == "no club database")
        {
            server = Server(store: null, withStore: false);
        }

        var asked = match == "unknown" ? id + 50 : id;
        var reply = server.Send(CardHouse, 1101, Body(("GMID", asked), ("UID", User))).Body();

        Assert.Equal(asked, Value(reply, "GMID"));
        Assert.All(["COML", "CONS", "TTLC", "WONG"], tag => Assert.Equal(0, Value(reply, tag)));
    }

    private static void AssertAbandoned(SavedMatch match, long id)
    {
        Assert.Equal((id, MatchState.Abandoned, MatchOutcome.Loss, 0L), (match.Id, match.State, match.Outcome, match.Reward));
        Assert.Null(match.Score);
    }

    private static void AssertEmptySuccess(Dispatched result)
    {
        Assert.True(result.Handled);
        Assert.Equal(FrameKind.Reply, result.Reply!.Kind);
        Assert.Equal(0, result.Reply.Body.Length);
    }

    private static long Value(TdfStruct body, string tag) =>
        Assert.IsType<TdfInteger>(body.Fields.Single(f => f.Tag == tag).Value).Value;

    private static byte[] Body(params (string Tag, long Value)[] fields) =>
        TdfEncoder.Encode(new TdfStruct([.. fields.Select(f => new TdfField(f.Tag, new TdfInteger(f.Value)))]));

    private static byte[] Start(long place, long difficulty = 2, long period = 2, long home = 0, long mode = SquadBattles) =>
        Body(
            ("CLNT", 0), ("DIFF", difficulty), ("EVID", place), ("GMID", 0), ("GMOD", mode), ("PDLN", period),
            ("TID", place), ("UID", User), ("USHM", home));

    private static byte[] Finish(long id) => Body(("GMTM", 216), ("ID", id), ("STAT", Number), ("UID", User));

    private static long Register(TestServer server, long place) =>
        Value(server.Send(GameModes, 8, Start(place)).Body(), "ID");

    private TestServer Server(string settings = "{}", ClubStore? store = null, string? catalog = null, bool withStore = true)
    {
        var config = HutConfig.Parse(settings, Path.GetTempPath());
        var club = withStore ? store ?? world.Store : null;
        var handlers = LoginHandlers.Create(config.Blaze, sessionBegins: () => MatchHandlers.SessionBegins(club))
            .Concat(MatchHandlers.Create(
                config.Blaze, config.Matches, config.StarterClub, catalog ?? world.CatalogPath, club, config.Strength))
            .ToDictionary();
        return new TestServer(new Dispatcher(config.Blaze, handlers));
    }

    private string Dump() => ClubOfVersion1.Dump(world.ClubPath);

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={world.ClubPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed class TestServer(Dispatcher dispatcher)
    {
        public Dispatched Send(ushort component, ushort command, byte[] body) =>
            dispatcher.Dispatch(new Frame(component, command, 4, FrameKind.Request) { Body = body });
    }
}
