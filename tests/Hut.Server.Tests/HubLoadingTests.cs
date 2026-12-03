using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server.Tests;

/// <summary>
/// The replies of the rest of the hub loading (T-104, R-035 "Consequences"): the auction house
/// user state, the Squad Battles and Rivals states and the competitive seasons requests.
/// </summary>
public sealed class HubLoadingTests : IDisposable
{
    private const ushort CardHouse = 2148;
    private const ushort CompetitiveSeasons = 2155;
    private const ushort UserState = 777;
    private const ushort SeasonsState = 4000;
    private const ushort SquadBattlesState = 4001;
    private const ushort RivalsState = 4103;
    private const ushort SeasonConfig = 2;
    private const ushort SeasonState = 4;
    private const ushort SeasonSummaryList = 13;

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Fact]
    public void The_auction_house_state_says_only_that_the_auction_house_is_disabled()
    {
        // R-035 section 4: with DISA true the game reads only CTXT and DMSG besides; none is required.
        var body = world.Start().Send(UserState).Body();

        var field = Assert.Single(body.Fields);
        Assert.Equal("DISA", field.Tag);
        Assert.Equal(1, Assert.IsType<TdfInteger>(field.Value).Value);
    }

    [Fact]
    public void The_auction_house_state_can_be_set_back_to_the_plain_empty_success()
    {
        // R-035 "Consequences": the fallback is the empty success that was run.
        var result = world.Start(Hub("\"auction_house_disabled\": false")).Send(UserState);

        AssertEmptySuccess(result);
    }

    [Theory]
    [InlineData(SeasonsState)]
    [InlineData(SquadBattlesState)]
    [InlineData(RivalsState)]
    public void The_squad_battles_and_rivals_states_get_an_empty_success(ushort command) =>
        AssertEmptySuccess(world.Start().Send(command));

    [Fact]
    public void The_hub_loading_requests_are_answered_with_a_saved_club_too()
    {
        var session = world.Created();

        Assert.All(
            new[] { UserState, SeasonsState, SquadBattlesState, RivalsState },
            command => Assert.Equal(FrameKind.Reply, Assert.IsType<Frame>(session.Send(command).Reply).Kind));
    }

    [Fact]
    public void The_season_summary_list_holds_zero_counts_and_empty_lists()
    {
        var body = Send(SeasonSummaryList).Body();

        Assert.Equal(["LIVS", "LVSL", "RFIS", "RFSL", "UPCS", "UPSL"], body.Fields.Select(f => f.Tag));
        Assert.All(
            ["LIVS", "RFIS", "UPCS"],
            tag => Assert.Equal(0, Assert.IsType<TdfInteger>(Value(body, tag)).Value));
        Assert.All(["LVSL", "RFSL", "UPSL"], tag =>
        {
            var list = Assert.IsType<TdfList>(Value(body, tag));
            Assert.Equal(TdfType.Message, list.ElementType);
            Assert.Empty(list.Items);
        });
    }

    [Theory]
    [InlineData("{}", 1)]
    [InlineData("""{ "blaze": { "card_house": { "hub": { "season_config_error_code": 25 } } } }""", 25)]
    // The error is a decision of the handler, whatever the default for the component says.
    [InlineData("""{ "blaze": { "component_reply_error_codes": { "2155": 0 } } }""", 1)]
    public void The_season_config_is_refused_by_a_handler_with_the_configured_number(string settings, int code)
    {
        var result = Send(SeasonConfig, settings);

        Assert.True(result.Handled);
        AssertError(result, code);
    }

    [Fact]
    public void The_season_state_stays_unhandled_and_refused()
    {
        var result = Send(SeasonState);

        Assert.False(result.Handled);
        AssertError(result, 1);
    }

    [Theory]
    [InlineData("""{ "blaze": { "default_reply_error_code": 0 } }""")]
    [InlineData("""{ "blaze": { "component_reply_error_codes": { "2155": 0 } } }""")]
    public void The_season_state_is_never_answered_with_success(string settings)
    {
        // R-035 section 4: an empty success crashes the game.
        AssertError(Send(SeasonState, settings), 1);
    }

    [Fact]
    public void Only_these_competitive_season_requests_have_a_handler()
    {
        var keys = CompetitiveSeasonsHandlers.Create(HutConfig.Parse("{}", Path.GetTempPath()).Blaze).Keys;

        Assert.Equal(
            [(CompetitiveSeasons, SeasonConfig), (CompetitiveSeasons, SeasonState), (CompetitiveSeasons, SeasonSummaryList)],
            keys.Order());
    }

    private static Dispatched Send(ushort command, string settings = "{}")
    {
        var config = HutConfig.Parse(settings, Path.GetTempPath()).Blaze;
        return new Dispatcher(config, CompetitiveSeasonsHandlers.Create(config))
            .Dispatch(new Frame(CompetitiveSeasons, command, 9, FrameKind.Request));
    }

    private static void AssertEmptySuccess(Dispatched result)
    {
        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.Reply, reply.Kind);
        Assert.Equal(CardHouse, reply.Component);
        Assert.Equal(0, reply.Body.Length);
        Assert.Equal(0, reply.Metadata.Length);
    }

    private static void AssertError(Dispatched result, int code)
    {
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
        Assert.Equal(0, reply.Body.Length);
        var metadata = TdfDecoder.Decode(reply.Metadata.Span);
        Assert.Equal(code, Assert.IsType<TdfInteger>(Value(metadata, "ERRC")).Value);
    }

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static string Hub(string settings) =>
        $$"""{ "blaze": { "card_house": { "hub": { {{settings}} } } } }""";
}
