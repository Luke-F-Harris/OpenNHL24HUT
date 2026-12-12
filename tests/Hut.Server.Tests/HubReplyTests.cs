using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server.Tests;

/// <summary>
/// The replies of the hub start (T-101, R-034): the config numbers, the daily reward, the
/// requests answered with empty lists and the objectives request.
/// </summary>
public sealed class HubReplyTests : IDisposable
{
    private const ushort DeckInfo = 301;
    private const ushort GetConfig = 106;
    private const ushort GetDailyRewardsInfo = 817;
    private const ushort QualifierStatus = 1021;
    private const ushort TournamentRequirements = 918;
    private const ushort GetOffers = 705;
    private const ushort Search = 702;

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Fact]
    public void The_config_reply_holds_160_numbers_all_zero_but_number_144()
    {
        // R-034 section 3: the key of a number is its place in the list; 144 is read unchecked.
        var body = world.Start().Send(GetConfig).Body();

        var numbers = Numbers(body, "CFGL");
        Assert.Equal(160, numbers.Count);
        Assert.Equal(86400, numbers[144]);
        Assert.All(numbers.Where((_, at) => at != 144), n => Assert.Equal(0, n));
        Assert.Equal(0, Number(body, "FAVT"));
        Assert.Equal(0, Number(body, "RUSH"));
        Assert.Equal(0, Number(body, "RVAL"));
        Assert.Equal(0, Number(body, "SQBT"));
        Assert.Equal(["CFGL", "FAVT", "RUSH", "RVAL", "SQBT"], Tags(body));
    }

    [Fact]
    public void The_config_reply_sends_the_configured_numbers_and_ids()
    {
        var table = string.Join(", ", Enumerable.Range(0, 145).Select(i => i * 2));
        var body = world.Start(Hub(
            $$"""
            "config_numbers": [{{table}}], "favorite_team": 3, "hut_rush_season": 4,
            "rivals_season": 5, "squad_battles_season": 6
            """)).Send(GetConfig).Body();

        Assert.Equal(Enumerable.Range(0, 145).Select(i => (long)i * 2), Numbers(body, "CFGL"));
        Assert.Equal(3, Number(body, "FAVT"));
        Assert.Equal(4, Number(body, "RUSH"));
        Assert.Equal(5, Number(body, "RVAL"));
        Assert.Equal(6, Number(body, "SQBT"));
    }

    [Fact]
    public void No_daily_reward_is_due()
    {
        var body = world.Start().Send(GetDailyRewardsInfo).Body();

        Assert.Equal(["DRAN", "DRAS", "DREI", "DRPI", "DRTR", "HADR", "PCHC", "RWDS"], Tags(body));
        Assert.Equal("", Text(body, "DRAN"));
        Assert.Equal("", Text(body, "DRAS"));
        Assert.Equal(0, Number(body, "DREI"));
        Assert.Equal(0, Number(body, "DRPI"));
        Assert.Equal(86400, Number(body, "DRTR"));
        Assert.Equal(0, Number(body, "HADR"));
        Assert.Equal(0, Number(body, "PCHC"));
        Assert.Equal([0, 0, 0, 0, 0, 0, 0], Numbers(body, "RWDS"));
    }

    [Fact]
    public void The_daily_reward_time_and_days_come_from_the_settings()
    {
        var body = world.Start(Hub("""
            "daily_reward_seconds_left": 1234, "daily_reward_days": [100, 200]
            """)).Send(GetDailyRewardsInfo).Body();

        Assert.Equal(1234, Number(body, "DRTR"));
        Assert.Equal([100, 200], Numbers(body, "RWDS"));
    }

    [Fact]
    public void The_team_info_has_the_same_time_until_the_daily_reward()
    {
        // R-034 section 4: a time of 0 or less is "a reward is available".
        Assert.Equal(86400, Number(world.Created().Send(DeckInfo).Body(), "DRTR"));
        Assert.Equal(
            1234,
            Number(world.Created(Hub("\"daily_reward_seconds_left\": 1234")).Send(DeckInfo).Body(), "DRTR"));
    }

    [Theory]
    [InlineData(QualifierStatus, "CSQS")]
    [InlineData(TournamentRequirements, "TPRS")]
    public void The_status_and_tournament_replies_hold_an_empty_list(ushort command, string tag)
    {
        var body = world.Start().Send(command).Body();

        Assert.Equal([tag], Tags(body));
        AssertNoMessages(body, tag);
    }

    [Fact]
    public void The_offers_reply_holds_no_offer_and_zero_counts()
    {
        var body = world.Start().Send(GetOffers).Body();

        Assert.Equal(["CRED", "LIST", "NOAC", "OTRD", "TOAC", "TOTC"], Tags(body));
        AssertNoMessages(body, "LIST");
        Assert.All(["CRED", "NOAC", "OTRD", "TOAC", "TOTC"], tag => Assert.Equal(0, Number(body, tag)));
    }

    [Fact]
    public void The_offers_reply_has_the_saved_clubs_coins()
    {
        var body = world.Created("""{ "blaze": { "card_house": { "starting_coins": 4321 } } }""")
            .Send(GetOffers).Body();

        Assert.Equal(4321, Number(body, "CRED"));
    }

    [Fact]
    public void The_search_reply_holds_no_result_and_zero_counts()
    {
        var body = world.Start().Send(Search).Body();

        Assert.Equal(["AHST", "EDES", "SDES", "SRES", "TOAC", "TOEC", "TOSC", "TOTC"], Tags(body));
        Assert.All(["AHST", "EDES", "SDES", "SRES"], tag => AssertNoMessages(body, tag));
        Assert.All(["TOAC", "TOEC", "TOSC", "TOTC"], tag => Assert.Equal(0, Number(body, tag)));
    }

    [Fact]
    public void The_objectives_request_gets_an_empty_success()
    {
        var config = HutConfig.Parse("{}", Path.GetTempPath()).Blaze;

        var result = new Dispatcher(config, ObjectivesHandlers.Create())
            .Dispatch(new Frame(2168, 4, 9, FrameKind.Request));

        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.Reply, reply.Kind);
        Assert.Equal((2168, 4, 9), (reply.Component, reply.Command, (int)reply.MessageNumber));
        Assert.Equal(0, reply.Body.Length);
        Assert.Equal(0, reply.Metadata.Length);
    }

    [Fact]
    public void Other_objectives_requests_are_not_handled() =>
        Assert.Equal([((ushort)2168, (ushort)4), ((ushort)2168, (ushort)6)], ObjectivesHandlers.Create().Keys);

    [Fact]
    public void The_hub_requests_are_answered_before_a_team_exists_and_the_entry_still_finds_none()
    {
        var session = world.Start();

        Assert.All(
            new[] { GetConfig, GetDailyRewardsInfo, QualifierStatus, TournamentRequirements, GetOffers, Search },
            command => Assert.True(session.Send(command).Handled));
        Assert.False(session.Send(DeckInfo).Handled);
        var entry = session.Send(CardHouseHandlers.Login, CatalogWorld.Login(0, "", ""));
        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(entry.Reply).Kind);
    }

    private static string Hub(string settings) =>
        $$"""{ "blaze": { "card_house": { "hub": { {{settings}} } } } }""";

    private static IEnumerable<string> Tags(TdfStruct body) => body.Fields.Select(f => f.Tag);

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static List<long> Numbers(TdfStruct message, string tag)
    {
        var list = Assert.IsType<TdfList>(Value(message, tag));
        Assert.Equal(TdfType.Integer, list.ElementType);
        return list.Items.Select(i => Assert.IsType<TdfInteger>(i).Value).ToList();
    }

    private static void AssertNoMessages(TdfStruct message, string tag)
    {
        var list = Assert.IsType<TdfList>(Value(message, tag));
        Assert.Equal(TdfType.Message, list.ElementType);
        Assert.Empty(list.Items);
    }
}
