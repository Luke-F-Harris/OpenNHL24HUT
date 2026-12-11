using Hut.Blaze;

namespace Hut.Server.Tests;

/// <summary>
/// The content of the two mode screens (T-112, R-036 sections 1 to 3 and 8): the Squad Battles
/// season and user state and ranks (4000, 4001, 4005), the Rivals user state (4103), the tutorial
/// flag (2006) and the two Rivals reward requests (4100, 4102). Each reply holds the fields R-036
/// reports as sent in the working runs. Every value is made up.
/// </summary>
public sealed class ModeScreenTests : IDisposable
{
    private const ushort SeasonsState = 4000;
    private const ushort UserState = 4001;
    private const ushort Ranks = 4005;
    private const ushort RivalsDivisions = 4100;
    private const ushort RivalsTiers = 4102;
    private const ushort RivalsState = 4103;
    private const ushort TutorialViewed = 2006;

    private static readonly DateTimeOffset Now = new(2031, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Fact]
    public void The_season_state_holds_the_fields_of_the_working_runs()
    {
        var body = Start().Send(SeasonsState).Body();

        AssertTags(body, "LBFP", "NSST", "PSID", "RPCS", "SCRB", "SEND", "SID", "SNAM", "TERS");
        Assert.Equal(1, Number(body, "SID"));
        Assert.Equal("Local season", Text(body, "SNAM"));
        Assert.All(["LBFP", "PSID", "RPCS", "SCRB"], tag => Assert.Equal(0, Number(body, tag)));
        var tiers = Messages(body, "TERS");
        Assert.Equal(5, tiers.Count);
        Assert.All(tiers, tier => AssertTags(tier, "ASST", "DESC", "ID", "NAME"));
        Assert.Equal([1L, 2, 3, 4, 5], tiers.Select(t => Number(t, "ID")));
        Assert.All(tiers, tier => Assert.NotEqual("", Text(tier, "NAME")));
    }

    [Fact]
    public void The_user_state_holds_the_fields_of_the_working_runs()
    {
        var body = Start().Send(UserState, Refresh()).Body();

        AssertTags(
            body, "DIFF", "FRST", "HIPT", "HITR", "LOSS", "LPRI", "MYBT", "OTLS", "PNTS", "RANK", "REFR", "RTYP",
            "SID", "SNAM", "TDSC", "TIER", "TPTH", "WINS");
        Assert.Equal(1, Number(body, "SID"));
        Assert.Equal("Local season", Text(body, "SNAM"));
        Assert.Equal((1, 1, 1), (Number(body, "TIER"), Number(body, "RANK"), Number(body, "REFR")));
        Assert.Equal((2, 5), (Number(body, "DIFF"), Number(body, "LPRI")));
        // No match is recorded yet: nothing played.
        Assert.All(["FRST", "HIPT", "LOSS", "OTLS", "PNTS", "RTYP", "WINS"], tag => Assert.Equal(0, Number(body, tag)));
    }

    [Fact]
    public void The_user_state_lists_the_opponents_with_the_fields_of_the_working_runs()
    {
        var opponents = Messages(Start().Send(UserState, Refresh()).Body(), "MYBT");

        Assert.Equal(4, opponents.Count);
        Assert.All(opponents, opponent =>
        {
            AssertTags(
                opponent, "ABBR", "ACTV", "BTPT", "LOGO", "MPTS", "MTDF", "NAME", "OPID", "OPPO", "OVRL", "POOL",
                "REPL", "RIDX", "RSLT", "SID", "STGY", "SYNS", "TMDF", "TNME");
            Assert.NotEqual("", Text(opponent, "NAME"));
            Assert.Equal(Text(opponent, "NAME"), Text(opponent, "TNME"));
            Assert.InRange(Text(opponent, "ABBR").Length, 1, 4);
            Assert.InRange(Number(opponent, "OVRL"), 1, 99);
            Assert.Equal(1, Number(opponent, "SID"));
            Assert.Equal(1, Number(opponent, "ACTV"));
            Assert.All(["BTPT", "REPL", "RIDX", "RSLT"], tag => Assert.Equal(0, Number(opponent, tag)));
            var points = Assert.IsType<TdfList>(Value(opponent, "MPTS"));
            Assert.Equal(TdfType.Integer, points.ElementType);
            Assert.Equal(25, points.Items.Count);
            Assert.Empty(Assert.IsType<TdfList>(Value(opponent, "STGY")).Items);
        });
        Assert.Equal([1L, 2, 3, 4], opponents.Select(o => Number(o, "OPID")));
        Assert.Equal([2000000101L, 2000000102, 2000000103, 2000000104], opponents.Select(o => Number(o, "OPPO")));
        Assert.Equal([11L, 12, 13, 14], opponents.Select(o => Number(o, "POOL")));
    }

    [Fact]
    public void The_squad_battles_settings_flow_into_the_replies()
    {
        var session = Start(SquadBattles("""
            "season_id": 7, "season_name": "Made-up season", "replay_cost": 30,
            "tiers": [ { "name": "Low", "description": "Lowest", "battle_points": 0 },
                       { "name": "High", "description": "Highest", "battle_points": 900 } ],
            "tier": 2, "rank": 12, "rank_type": 1, "refreshes_left": 3, "difficulty": 4, "period_length": 6,
            "first_opponent_user_id": 55, "first_pool_id": 9,
            "opponents": [ { "name": "Made-up Moles", "abbreviation": "MMO", "logo": 3, "difficulty": 1 } ]
            """));

        var seasons = session.Send(SeasonsState).Body();
        var user = session.Send(UserState, Refresh()).Body();
        var ranks = session.Send(Ranks, Season(7)).Body();

        Assert.Equal((7, 30), (Number(seasons, "SID"), Number(seasons, "RPCS")));
        Assert.Equal("Made-up season", Text(user, "SNAM"));
        Assert.Equal(["Low", "High"], Messages(seasons, "TERS").Select(t => Text(t, "NAME")));
        Assert.Equal(["Lowest", "Highest"], Messages(seasons, "TERS").Select(t => Text(t, "DESC")));
        Assert.Equal((2, 2, 12, 1), (Number(user, "TIER"), Number(user, "HITR"), Number(user, "RANK"), Number(user, "RTYP")));
        Assert.Equal("Highest", Text(user, "TDSC"));
        Assert.Equal((3, 4, 6), (Number(user, "REFR"), Number(user, "DIFF"), Number(user, "LPRI")));
        var opponent = Assert.Single(Messages(user, "MYBT"));
        Assert.Equal(("Made-up Moles", "MMO"), (Text(opponent, "NAME"), Text(opponent, "ABBR")));
        Assert.Equal(3, Number(opponent, "LOGO"));
        Assert.Equal((1, 1), (Number(opponent, "MTDF"), Number(opponent, "TMDF")));
        Assert.Equal((55, 9, 7), (Number(opponent, "OPPO"), Number(opponent, "POOL"), Number(opponent, "SID")));
        Assert.Equal([0L, 900], Messages(ranks, "LIST").Select(r => Number(r, "BPS")));
    }

    [Fact]
    public void The_ranks_hold_the_asked_season_and_the_fields_of_the_working_runs()
    {
        var body = Start().Send(Ranks, Season(3)).Body();

        AssertTags(body, "LIST", "SEAS");
        Assert.Equal(3, Number(body, "SEAS"));
        var ranks = Messages(body, "LIST");
        Assert.Equal(5, ranks.Count);
        Assert.All(ranks, rank => AssertTags(rank, "ASST", "BPS", "TIER", "TNAM"));
        Assert.Equal([1L, 2, 3, 4, 5], ranks.Select(r => Number(r, "TIER")));
        Assert.Equal([0L, 1000, 2000, 3000, 4000], ranks.Select(r => Number(r, "BPS")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1L)]
    [InlineData(70000L)]
    public void The_ranks_of_a_request_without_a_usable_season_carry_the_configured_one(long? asked)
    {
        var body = Start(SquadBattles("\"season_id\": 9")).Send(Ranks, asked is { } n ? Season(n) : null).Body();

        Assert.Equal(9, Number(body, "SEAS"));
    }

    public static TheoryData<string, string> EveryRankWorld()
    {
        var data = new TheoryData<string, string>();
        foreach (var settings in new[]
        {
            "{}",
            """{ "blaze": { "card_house": { "squad_battles": {} } } }""",
            """{ "blaze": { "card_house": { "squad_battles": { "tiers": [ { "name": "Only" } ], "tier": 1 } } } }""",
            """{ "blaze": { "card_house": { "open_saved_club": false } } }""",
        })
        {
            foreach (var club in new[] { "none", "created", "no catalog", "no database" })
            {
                data.Add(settings, club);
            }
        }

        return data;
    }

    // R-036 section 8: an empty success to 4005 crashes the game, and so would an empty list.
    [Theory]
    [MemberData(nameof(EveryRankWorld))]
    public void The_ranks_always_carry_at_least_one_entry(string settings, string club)
    {
        if (club == "created")
        {
            world.Created();
        }

        var session = club == "no database"
            ? new CatalogWorld.Session(settings, null, null)
            : world.Start(settings, withCatalog: club != "no catalog");

        var ranks = Messages(session.Send(Ranks, Season(1)).Body(), "LIST");

        Assert.NotEmpty(ranks);
        // The game's rank list reads one entry for each tier of the season state (likely, R-036 section 8).
        Assert.Equal(Messages(session.Send(SeasonsState).Body(), "TERS").Count, ranks.Count);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "blaze": { "card_house": { "squad_battles": { "season_ends_in_seconds": 1, "next_season_starts_in_seconds": 1 }, "rivals": { "season_ends_in_seconds": 1 } } } }""")]
    public void Every_date_sent_lies_after_the_servers_clock(string settings)
    {
        foreach (var now in new[] { Now, Now.AddYears(5) })
        {
            var session = world.Start(settings, clock: new Clock(now));
            var seconds = now.ToUnixTimeSeconds();

            var seasons = session.Send(SeasonsState).Body();
            var rivals = session.Send(RivalsState).Body();

            Assert.True(Number(seasons, "SEND") > seconds);
            Assert.True(Number(seasons, "NSST") >= Number(seasons, "SEND"));
            Assert.True(Number(rivals, "SEND") > seconds);
        }
    }

    [Fact]
    public void The_dates_are_the_clock_plus_the_configured_seconds()
    {
        var session = world.Start(
            """{ "blaze": { "card_house": { "squad_battles": { "season_ends_in_seconds": 100, "next_season_starts_in_seconds": 250 }, "rivals": { "season_ends_in_seconds": 400 } } } }""",
            clock: new Clock(Now));
        var seconds = Now.ToUnixTimeSeconds();

        var seasons = session.Send(SeasonsState).Body();

        Assert.Equal((seconds + 100, seconds + 250), (Number(seasons, "SEND"), Number(seasons, "NSST")));
        Assert.Equal(seconds + 400, Number(session.Send(RivalsState).Body(), "SEND"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_rivals_state_holds_the_fields_of_the_working_runs(long checkForWinRewards)
    {
        var body = Start().Send(RivalsState, new TdfStruct([new TdfField("CWBR", new TdfInteger(checkForWinRewards))])).Body();

        AssertTags(
            body, "CDAS", "CUDV", "CUTR", "DVAS", "GMST", "GRBT", "GRDC", "NMGP", "NXTR", "PLGM", "REMN", "RVDV",
            "SCID", "SEND", "SKRT", "STAT", "THME", "TMAI", "VLSC");
        // R-036 section 1: the Rivals tile is inactive unless the schedule number is above 0.
        Assert.Equal((1, 1), (Number(body, "SCID"), Number(body, "VLSC")));
        Assert.Equal((0, 0), (Number(body, "STAT"), Number(body, "NMGP")));
        Assert.Equal((1, 1, 1, 1), (Number(body, "RVDV"), Number(body, "CUDV"), Number(body, "DVAS"), Number(body, "CDAS")));
        Assert.Equal((500, 10), (Number(body, "SKRT"), Number(body, "REMN")));
        var placement = Assert.IsType<TdfList>(Value(body, "PLGM"));
        Assert.Equal(TdfType.Integer, placement.ElementType);
        Assert.Empty(placement.Items);

        var match = Assert.IsType<TdfStruct>(Value(body, "GMST"));
        AssertTags(match, "GMTP", "GPST", "ICNG", "LNSZ", "OFFS", "PENS", "PRCT", "PRLN", "SKLV");
        // 5v5 and 5 minutes as the screen of the run showed; the style and the rules are R-056.
        Assert.Equal(
            (0, 2, 5, 3, 5, 2),
            (Number(match, "GMTP"), Number(match, "GPST"), Number(match, "LNSZ"), Number(match, "PRCT"),
                Number(match, "PRLN"), Number(match, "SKLV")));

        foreach (var tag in new[] { "CUTR", "NXTR" })
        {
            AssertTags(Assert.IsType<TdfStruct>(Value(body, tag)), "ASST", "MNPT", "MXPT", "TIER", "TNAM");
        }
    }

    [Fact]
    public void The_rivals_settings_flow_into_the_reply()
    {
        var body = Start("""
            { "blaze": { "card_house": { "rivals": {
                "schedule_id": 4, "division": 6, "division_asset": 7, "skill_rating": 1234, "games_remaining": 8,
                "current_tier": { "tier": 3, "asset": 4, "name": "Made-up now", "min_points": 10, "max_points": 20 },
                "next_tier": { "tier": 5, "asset": 6, "name": "Made-up next", "min_points": 20, "max_points": 40 },
                "match": { "skill_level": 3, "period_length": 4, "period_count": 1, "lineup_size": 3,
                           "game_type": 1, "gameplay_style": 2,
                           "icing": 2, "offsides": 2, "penalties": 4 },
                "theme": 11, "theme_asset": 12, "rules_text": "Made-up rules", "rules_button_text": "Made-up button"
            } } } }
            """).Send(RivalsState).Body();

        Assert.Equal((4, 1234, 8), (Number(body, "SCID"), Number(body, "SKRT"), Number(body, "REMN")));
        Assert.Equal((6, 6, 7, 7), (Number(body, "RVDV"), Number(body, "CUDV"), Number(body, "DVAS"), Number(body, "CDAS")));
        Assert.Equal((11, 12), (Number(body, "THME"), Number(body, "TMAI")));
        Assert.Equal(("Made-up rules", "Made-up button"), (Text(body, "GRDC"), Text(body, "GRBT")));
        var next = Assert.IsType<TdfStruct>(Value(body, "NXTR"));
        Assert.Equal("Made-up next", Text(next, "TNAM"));
        Assert.Equal((5, 6, 20, 40), (Number(next, "TIER"), Number(next, "ASST"), Number(next, "MNPT"), Number(next, "MXPT")));
        var current = Assert.IsType<TdfStruct>(Value(body, "CUTR"));
        Assert.Equal((3, 10), (Number(current, "TIER"), Number(current, "MNPT")));
        var match = Assert.IsType<TdfStruct>(Value(body, "GMST"));
        Assert.Equal(
            (1, 2, 3, 1, 4, 3),
            (Number(match, "GMTP"), Number(match, "GPST"), Number(match, "LNSZ"), Number(match, "PRCT"),
                Number(match, "PRLN"), Number(match, "SKLV")));
        // The rules of the match (R-056).
        Assert.Equal((2, 2, 4), (Number(match, "ICNG"), Number(match, "OFFS"), Number(match, "PENS")));
    }

    [Fact]
    public void The_shipped_rivals_rules_call_icing_offsides_and_penalties()
    {
        // R-056: the first Rivals matches sent none of the three rules, which the game reads as off.
        var body = Start().Send(RivalsState).Body();

        var match = Assert.IsType<TdfStruct>(Value(body, "GMST"));
        Assert.Equal(2, Number(match, "GPST"));
        Assert.NotEqual(0, Number(match, "ICNG"));
        Assert.NotEqual(0, Number(match, "OFFS"));
        Assert.NotEqual(0, Number(match, "PENS"));
    }

    [Theory]
    [InlineData(270)]
    [InlineData(284)]
    [InlineData(1)]
    public void The_tutorial_flag_gets_an_empty_success(long number)
    {
        var result = Start().Send(TutorialViewed, new TdfStruct([new TdfField("NUM", new TdfInteger(number))]));

        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.Reply, reply.Kind);
        Assert.Equal(0, reply.Body.Length);
    }

    [Theory]
    [InlineData(RivalsDivisions, "{}", 1)]
    [InlineData(RivalsTiers, "{}", 1)]
    [InlineData(RivalsDivisions, """{ "blaze": { "card_house": { "rivals": { "rewards_error_code": 25 } } } }""", 25)]
    [InlineData(RivalsTiers, """{ "blaze": { "card_house": { "rivals": { "rewards_error_code": 25 } } } }""", 25)]
    // The refusal is the handler's decision, whatever the default for the component says.
    [InlineData(RivalsTiers, """{ "blaze": { "component_reply_error_codes": { "2148": 0 } } }""", 1)]
    public void The_rivals_reward_requests_are_refused_by_a_handler(ushort command, string settings, int code)
    {
        var result = Start(settings).Send(command);

        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
        Assert.Equal(0, reply.Body.Length);
        Assert.Equal(code, Number(TdfDecoder.Decode(reply.Metadata.Span), "ERRC"));
    }

    private CatalogWorld.Session Start(string settings = "{}") => world.Start(settings, clock: new Clock(Now));

    private static TdfStruct Refresh() => new([new TdfField("REFR", new TdfInteger(1))]);

    private static TdfStruct Season(long id) => new([new TdfField("SEAS", new TdfInteger(id))]);

    private static string SquadBattles(string settings) =>
        $$"""{ "blaze": { "card_house": { "squad_battles": { {{settings}} } } } }""";

    private static void AssertTags(TdfStruct message, params string[] tags) =>
        Assert.Equal(tags.Order(StringComparer.Ordinal), message.Fields.Select(f => f.Tag).Order(StringComparer.Ordinal));

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static List<TdfStruct> Messages(TdfStruct message, string tag)
    {
        var list = Assert.IsType<TdfList>(Value(message, tag));
        Assert.Equal(TdfType.Message, list.ElementType);
        return list.Items.Select(Assert.IsType<TdfStruct>).ToList();
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
