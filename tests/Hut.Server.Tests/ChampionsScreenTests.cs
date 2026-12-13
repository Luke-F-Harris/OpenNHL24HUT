using Hut.Blaze;
using Hut.Core.Champions;
using Hut.Core.Config;
using Hut.Core.Matches;
using Hut.Core.Starter;
using Hut.Data;

namespace Hut.Server.Tests;

/// <summary>
/// The Champions screens from the stored run (T-177; R-063 to R-065, ADR-0012). The requests are
/// made up, with the fields of logged ones.
/// </summary>
public sealed class ChampionsScreenTests : IDisposable
{
    private const ushort CardHouse = 2148;
    private const ushort Seasons = 2155;
    private const ushort Util = 9;

    private readonly CatalogWorld world = new();
    private int reports;

    public void Dispose() => world.Dispose();

    [Theory]
    [InlineData(Seasons, 2)]
    [InlineData(Seasons, 4)]
    [InlineData(Seasons, 5)]
    [InlineData(Seasons, 6)]
    [InlineData(Seasons, 12)]
    [InlineData(Seasons, 14)]
    [InlineData(CardHouse, 1017)]
    [InlineData(CardHouse, 1018)]
    [InlineData(Util, 12)]
    public void Without_a_club_the_request_is_refused_as_before(ushort component, ushort command)
    {
        var reply = Assert.IsType<Frame>(Send(component, command).Reply);

        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
    }

    [Fact]
    public void Without_a_club_the_season_list_and_qualifier_state_stay_empty()
    {
        Assert.Equal(0, Number(Body(Seasons, 13), "LIVS"));
        Assert.Empty(Items(Body(CardHouse, 1021), "CSQS"));
    }

    [Fact]
    public void A_club_without_a_run_sees_the_season_but_is_not_qualified()
    {
        world.Created();
        SquadBattlesWin();

        Assert.Equal(1, Number(Body(Seasons, 13), "LIVS"));
        Assert.Empty(Items(Body(CardHouse, 1021), "CSQS"));
        Assert.Contains("1 of 3", Text(Season(), "MIEB"));
        var round = Body(Seasons, 6);
        Assert.Equal((0, 0, 0), (Number(round, "SSWI"), Number(round, "SSLO"), Number(round, "SSOL")));
        Assert.Equal(5, Number(Assert.Single(Items(Season(), "SROL")), "MXGM"));
    }

    [Fact]
    public void One_qualifying_win_is_worded_as_one_match()
    {
        var replies = new ChampionsReplies(ChampionsConfig.Default with { QualifyWins = 1 });

        var reply = replies.SeasonConfig(new ChampionsStanding(null, 0, []), DateTimeOffset.UnixEpoch);

        Assert.Contains("Win 1 Squad Battles match to open a run: 0 of 1 so far.", Text(Struct(reply, "SCSN"), "MIEB"));
    }

    [Fact]
    public void An_open_run_qualifies_and_shows_its_length_and_record()
    {
        world.Created();
        Qualify();
        Play(won: true);
        Play(won: false);
        Play(won: true);

        var qualified = Assert.Single(Items(Body(CardHouse, 1021), "CSQS"));
        Assert.Equal((1, 1), (Number(qualified, "SID"), Number(qualified, "QV")));
        var state = Struct(Body(Seasons, 4), "SSSS");
        Assert.Equal((2, 1, 5), (Number(state, "SSST"), Number(state, "SCRI"), Number(state, "NMGP")));
        var round = Assert.Single(Items(Season(), "SROL"));
        Assert.Equal((1, 5, 5), (Number(round, "ROID"), Number(round, "MXGM"), Number(round, "SNPG")));
        foreach (var body in new[] { Body(Seasons, 5), Body(Seasons, 6), Assert.Single(Items(Body(Seasons, 12), "SSLI")) })
        {
            Assert.Equal((2, 1, 0), (Number(body, "SSWI"), Number(body, "SSLO"), Number(body, "SSOL")));
        }

        Assert.Contains("2 won, 1 lost, 2 to play", Text(Season(), "MIEB"));
    }

    [Fact]
    public void A_match_stored_as_ended_is_in_the_next_reply()
    {
        world.Created();
        Qualify();
        var runs = Runs();
        var id = Start(51, ranked: true);
        runs.Enter(id);

        // The result is in the match table, and nothing has counted it on the run yet (R-065).
        world.Store.RecordResult(Result(won: true), new MatchRewards(600, 400, 300));

        Assert.Equal(1, Number(Body(Seasons, 6), "SSWI"));
    }

    [Fact]
    public void An_ended_run_keeps_its_record_and_is_no_longer_qualified()
    {
        world.Created();
        Qualify();
        for (var i = 0; i < 5; i++)
        {
            Play(won: i < 2);
        }

        var round = Body(Seasons, 6);
        Assert.Equal((2, 3), (Number(round, "SSWI"), Number(round, "SSLO")));
        Assert.Empty(Items(Body(CardHouse, 1021), "CSQS"));
        Assert.Contains("0 of 3", Text(Season(), "MIEB"));
    }

    [Fact]
    public void The_eligibility_list_has_one_entry_for_each_asked_season()
    {
        world.Created();
        var asked = new TdfList(TdfType.Message,
        [
            new TdfStruct([Field("RID", -1), Field("SID", 1), Field("TID", 0)]),
            new TdfStruct([Field("RID", 2), Field("SID", 7), Field("TID", 3)]),
        ]);

        var entries = Items(Body(CardHouse, 1018, Field("GMOD", 51), new TdfField("TPRS", asked)), "ELBL");

        Assert.Equal(
            [(-1, 1, 0), (2, 7, 3)],
            entries.Select(e => (Number(e, "RID"), Number(e, "SID"), Number(e, "TID"))));
        Assert.All(entries, e => Assert.Equal(["CARD", "PACK", "RID", "SID", "TID", "TPRS"], e.Fields.Select(f => f.Tag)));
    }

    [Fact]
    public void The_eligibility_list_is_never_empty_and_is_for_champions_only()
    {
        world.Created();

        Assert.Single(Items(Body(CardHouse, 1018, Field("GMOD", 51)), "ELBL"));
        var other = Send(CardHouse, 1018, Field("GMOD", 72));
        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(other.Reply).Kind);
    }

    [Fact]
    public void The_other_screen_requests_are_answered_for_a_club()
    {
        world.Created();

        Assert.Equal(1, Number(Body(Seasons, 14), "TLSE"));
        Assert.Single(Items(Body(Seasons, 14), "LVSL"));
        Assert.Empty(Items(Body(CardHouse, 1017), "INFO"));
    }

    [Fact]
    public void The_user_settings_say_that_the_round_summary_was_seen()
    {
        // Without it the game opens the season summary once a match is played, and crashes (T-177).
        world.Created();

        var (key, value) = Assert.Single(Assert.IsType<TdfMap>(Value(Body(Util, 12), "SMAP")).Entries);

        Assert.Equal(("compseason1", "1"), (((TdfText)key).Value, ((TdfText)value).Value));
    }

    private ChampionsRuns Runs() => new(
        world.Store, world.CatalogPath, ChampionsConfig.Default with { Rewards = Coins() },
        HutConfig.Parse("{}", Path.GetTempPath()).Packs, StarterSquadConfig.Default);

    // No packs, so that no reward needs a draw.
    private static List<ChampionsReward> Coins() =>
        Enumerable.Range(0, ChampionsConfig.Default.RunMatches + 1).Select(_ => new ChampionsReward(100, [])).ToList();

    private long Start(int mode, bool ranked) => world.Store.StartMatch(new NewMatch(
        mode, ranked, new MatchOpponent(0, 2000000100, "Local Owls", "LOW", 79, [11, 12, 13]), 7, -1, 2, false));

    private MatchResult Result(bool won) => new(
        $"made-up-{++reports}", 0, won ? new MatchScore(3, 1, false, false) : new MatchScore(1, 3, false, false));

    private void SquadBattlesWin()
    {
        Start(72, ranked: false);
        world.Store.RecordResult(Result(won: true), new MatchRewards(600, 400, 300));
    }

    private void Qualify()
    {
        for (var i = 0; i < ChampionsConfig.Default.QualifyWins; i++)
        {
            SquadBattlesWin();
        }

        Runs().Standing();
    }

    private void Play(bool won)
    {
        var id = Start(51, ranked: true);
        Runs().Enter(id);
        world.Store.RecordResult(Result(won), new MatchRewards(600, 400, 300));
        Runs().Standing();
    }

    private Dispatched Send(ushort component, ushort command, params TdfField[] fields)
    {
        var config = HutConfig.Parse("{}", Path.GetTempPath());
        var handlers = CardHouseHandlers.Create(
                config.Blaze, config.StarterClub, world.CatalogPath, world.Store, packs: config.Packs)
            .Concat(CompetitiveSeasonsHandlers.Create(config.Blaze))
            .ToDictionary();
        CompetitiveSeasonsHandlers.AddScreens(
            handlers, world.Store, Runs(), ChampionsConfig.Default, TimeProvider.System);
        return new Dispatcher(config.Blaze, handlers).Dispatch(new Frame(component, command, 9, FrameKind.Request)
        {
            Body = TdfEncoder.Encode(new TdfStruct(fields)),
        });
    }

    private TdfStruct Body(ushort component, ushort command, params TdfField[] fields)
    {
        var result = Send(component, command, fields);
        Assert.Equal(FrameKind.Reply, Assert.IsType<Frame>(result.Reply).Kind);
        return result.Body();
    }

    private TdfStruct Season() => Struct(Body(Seasons, 2), "SCSN");

    private static TdfField Field(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static TdfStruct Struct(TdfStruct message, string tag) => Assert.IsType<TdfStruct>(Value(message, tag));

    private static List<TdfStruct> Items(TdfStruct message, string tag) =>
        Assert.IsType<TdfList>(Value(message, tag)).Items.Cast<TdfStruct>().ToList();
}
