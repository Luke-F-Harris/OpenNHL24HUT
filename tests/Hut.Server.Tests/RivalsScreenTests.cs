using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Matches;
using Hut.Core.Rivals;
using Hut.Data;

namespace Hut.Server.Tests;

/// <summary>
/// What the Rivals screens show (T-153, REQ-050, REQ-043): the user state (4103), the tiers and
/// rewards (4102), the divisions (4100), the post-match information (4101) and the rivals info
/// (4114), each built from a stored ladder state. Every club and opponent is made up.
/// </summary>
public sealed class RivalsScreenTests : IDisposable
{
    private const ushort Divisions = 4100;
    private const ushort PostMatch = 4101;
    private const ushort Tiers = 4102;
    private const ushort State = 4103;

    private readonly CatalogWorld world = new();

    public RivalsScreenTests() => world.Created();

    public void Dispose() => world.Dispose();

    [Fact]
    public void A_new_club_stands_in_the_lowest_division_with_a_whole_period_ahead()
    {
        var body = Send(State);

        Assert.Equal((6, 6, 6, 6), (Number(body, "CUDV"), Number(body, "RVDV"), Number(body, "DVAS"), Number(body, "CDAS")));
        Assert.Equal((0, 0, 10, 1), (Number(body, "RVPT"), Number(body, "NMGP"), Number(body, "REMN"), Number(body, "SKRT")));
        Assert.Equal((1, 1), (Number(body, "SCID"), Number(body, "VLSC")));
        Assert.Contains("Wins 0, losses 0, overtime losses 0.", Text(body, "GRDC"));
        Assert.Contains("Points to move up: 20.", Text(body, "GRDC"));
        // Nobody moves down from the lowest division.
        Assert.DoesNotContain("move down", Text(body, "GRDC"));
    }

    // R-047 and T-153: "qualified for rewards" is what gives the screen its four tabs. No reward
    // set to choose from is sent, or the game would open its reward picking screen.
    [Fact]
    public void The_state_opens_all_the_tabs_and_offers_no_reward_to_pick()
    {
        var body = Send(State);

        Assert.Equal(1, Number(body, "QFRW"));
        Assert.Empty(Assert.IsType<TdfList>(Value(body, "PLGM")).Items);
        Assert.DoesNotContain(body.Fields, f => f.Tag is "RWDS" or "WNGR");
    }

    [Fact]
    public void Points_record_and_tiers_of_the_state_come_from_the_stored_ladder()
    {
        Play(LadderResult.Win, LadderResult.Win, LadderResult.Win, LadderResult.OvertimeLoss, LadderResult.RegulationLoss);

        var body = Send(State);

        Assert.Equal((10, 5, 5), (Number(body, "RVPT"), Number(body, "NMGP"), Number(body, "REMN")));
        Assert.Equal(RivalsBoard.Rating(LadderConfig.Default, 6, 10), Number(body, "SKRT"));
        Assert.Contains("Matches played: 5 of 10. Wins 3, losses 1, overtime losses 1.", Text(body, "GRDC"));
        var current = Message(body, "CUTR");
        var next = Message(body, "NXTR");
        Assert.Equal((2, "Holding", 9, 15), (Number(current, "TIER"), Text(current, "TNAM"), Number(current, "MNPT"), Number(current, "MXPT")));
        Assert.Equal((3, "Strong"), (Number(next, "TIER"), Text(next, "TNAM")));
        Assert.NotEqual(Number(current, "ASST"), Number(next, "ASST"));
    }

    // The screen takes "next tier is this tier" for the top.
    [Fact]
    public void In_the_top_tier_the_next_tier_is_the_same()
    {
        Play([.. Enumerable.Repeat(LadderResult.Win, 7)]);

        var body = Send(State);

        Assert.Equal((4, 4), (Number(Message(body, "CUTR"), "TIER"), Number(Message(body, "NXTR"), "TIER")));
        Assert.Equal(Text(Message(body, "CUTR"), "TNAM"), Text(Message(body, "NXTR"), "TNAM"));
    }

    // REQ-043.
    [Fact]
    public void The_match_settings_carry_the_difficulty_of_the_division()
    {
        var settings = """{ "rivals": { "cpu_difficulty": { "6": 1, "5": 2, "4": 3, "3": 3, "2": 4, "1": 4 } } }""";

        Assert.Equal(1, Number(Message(Send(State, settings: settings), "GMST"), "SKLV"));
        Assert.Equal(2, Number(Message(Send(State), "GMST"), "SKLV"));
    }

    // R-056: the game reads a rule the reply leaves out as off.
    [Fact]
    public void The_match_settings_carry_the_rules_so_that_offsides_icing_and_penalties_are_called()
    {
        var match = Message(Send(State), "GMST");

        Assert.NotEqual(0, Number(match, "ICNG"));
        Assert.NotEqual(0, Number(match, "OFFS"));
        Assert.NotEqual(0, Number(match, "PENS"));
    }

    // The game picks the badge by the first tier, from the top, whose lowest points are reached.
    [Fact]
    public void The_tiers_list_the_four_of_the_division_highest_first_and_mark_the_current_one()
    {
        Play(LadderResult.Win, LadderResult.Win, LadderResult.Win);

        var body = Send(Tiers, Asked(current: true));

        AssertTags(body, "DIVS", "RVPT", "SCID", "TRLS", "USTR");
        Assert.Equal((6, 9, 2), (Number(body, "DIVS"), Number(body, "RVPT"), Number(body, "USTR")));
        var tiers = Messages(body, "TRLS");
        Assert.Equal([4L, 3, 2, 1], tiers.Select(t => Number(t, "TIER")));
        Assert.Equal([20L, 15, 9, 0], tiers.Select(t => Number(t, "MNPT")));
        Assert.All(tiers, t => AssertTags(t, "ASST", "MNPT", "MXPT", "RWST", "TDSC", "TIER", "TNAM"));
        Assert.Contains("2000 coins", Text(tiers[0], "TDSC"));
    }

    // The rank tab of the game stops with an error on a tier without a reward option, and Play now
    // then does nothing (R-047 section 5, found in T-153).
    [Fact]
    public void Every_tier_sent_anywhere_has_a_reward_option()
    {
        var lists = new[]
        {
            Messages(Send(Tiers, Asked(current: true)), "TRLS"),
            Messages(Send(PostMatch, User()), "RVLT"),
        }.Concat(Messages(Send(Divisions), "DIVS").Select(d => Messages(d, "TIER")));

        Assert.All(lists, tiers =>
        {
            Assert.Equal(4, tiers.Count);
            Assert.All(tiers, tier => Assert.NotEmpty(Messages(tier, "RWST")));
        });
    }

    [Fact]
    public void The_packs_of_a_tiers_reward_are_listed_with_their_pack_data()
    {
        // Division 6: every tier pays a pack (R-057): the two upper ones pack 12, the two lower ones pack 11.
        var tiers = Messages(Send(Tiers, Asked(current: true)), "TRLS");

        var rewards = tiers.Select(t => Assert.Single(Messages(Assert.Single(Messages(t, "RWST")), "RWLS"))).ToList();
        Assert.Equal([1, 1, 1, 1], rewards.Select(r => Messages(r, "RWDS").Count));
        var reward = Assert.Single(Messages(rewards[0], "RWDS"));
        // Type 2 is what the game shows as a card pack.
        Assert.Equal((2, 12, 1), (Number(reward, "TYPE"), Number(reward, "VALU"), Number(reward, "QUAN")));
        var packs = Assert.IsType<TdfMap>(Value(rewards[0], "PACK"));
        var (key, pack) = Assert.Single(packs.Entries);
        Assert.Equal(12, Assert.IsType<TdfInteger>(key).Value);
        Assert.Equal(12, Number(Assert.IsType<TdfStruct>(pack), "ID"));
        Assert.Equal(11, Number(Assert.IsType<TdfStruct>(Assert.Single(Assert.IsType<TdfMap>(Value(rewards[3], "PACK")).Entries).Value), "ID"));
        // Option numbers count from 1.
        Assert.Equal(1, Number(Assert.Single(Messages(tiers[0], "RWST")), "OPID"));
    }

    [Fact]
    public void Before_a_period_has_ended_the_previous_one_is_empty()
    {
        var body = Send(Tiers, Asked(current: false));

        Assert.Empty(Messages(body, "TRLS"));
        Assert.Equal(0, Number(Send(State), "PPRV"));
    }

    [Fact]
    public void After_a_period_the_previous_one_shows_how_it_ended()
    {
        // Seven wins and three losses: 21 points, promoted from division 6.
        Play([.. Enumerable.Repeat(LadderResult.Win, 7), .. Enumerable.Repeat(LadderResult.RegulationLoss, 3)]);

        var previous = Send(Tiers, Asked(current: false));
        var state = Send(State);

        Assert.Equal((6, 21, 4), (Number(previous, "DIVS"), Number(previous, "RVPT"), Number(previous, "USTR")));
        Assert.Equal(4, Messages(previous, "TRLS").Count);
        Assert.Equal((5, 0, 10), (Number(state, "CUDV"), Number(state, "RVPT"), Number(state, "REMN")));
        Assert.Equal((1, 6, 21), (Number(state, "PPRV"), Number(state, "LSDV"), Number(state, "RVPP")));
    }

    [Fact]
    public void The_divisions_run_from_the_lowest_to_the_highest()
    {
        var body = Send(Divisions);

        AssertTags(body, "DIVS", "SCID");
        var divisions = Messages(body, "DIVS");
        Assert.All(divisions, d => AssertTags(d, "ASST", "DDSC", "DIVN", "DNAM", "MULT", "SKRL", "SKRT", "TIER"));
        Assert.Equal([6L, 5, 4, 3, 2, 1], divisions.Select(d => Number(d, "DIVN")));
        Assert.Equal([6L, 5, 4, 3, 2, 1], divisions.Select(d => Number(d, "ASST")));
        Assert.Equal([0L, 100, 200, 300, 400, 500], divisions.Select(d => Number(d, "SKRT")));
        Assert.Equal("Division 6", Text(divisions[0], "DNAM"));
    }

    [Fact]
    public void After_a_match_the_post_match_information_shows_before_and_after()
    {
        Play(LadderResult.Win, LadderResult.OvertimeLoss);

        var body = Send(PostMatch, User());

        AssertTags(
            body, "CDVA", "CUDV", "CUHC", "CURD", "CURV", "CUSK", "ERGL", "ERRS", "MHCP", "PDVA", "PLGM", "PLMT",
            "PRDV", "PRHC", "PROC", "PRRV", "PRSK", "RCDN", "RELG", "REMN", "RPDN", "RVLT");
        Assert.Equal((3, 4, 1), (Number(body, "PRRV"), Number(body, "CURV"), Number(body, "ERRS")));
        Assert.Equal((6, 6, 8), (Number(body, "PRDV"), Number(body, "CUDV"), Number(body, "REMN")));
        Assert.Equal(("Division 6", "Division 6"), (Text(body, "RPDN"), Text(body, "RCDN")));
        // Not negative: the game then shows no division change screen, which was never tried.
        Assert.Equal((0, 1), (Number(body, "PLMT"), Number(body, "PROC")));
    }

    // The game asks it at every pause too (R-055): the match then running has changed nothing.
    [Fact]
    public void While_a_match_is_open_before_and_after_are_the_same()
    {
        Play(LadderResult.Win);
        world.Store.StartMatch(Rivals());

        var body = Send(PostMatch, User());

        Assert.Equal((3, 3, 0), (Number(body, "PRRV"), Number(body, "CURV"), Number(body, "ERRS")));
    }

    [Fact]
    public void The_match_that_ends_a_period_shows_the_division_before_and_after()
    {
        Play([.. Enumerable.Repeat(LadderResult.Win, 10)]);

        var body = Send(PostMatch, User());

        Assert.Equal((6, 27, 5, 0, 3), (Number(body, "PRDV"), Number(body, "PRRV"), Number(body, "CUDV"), Number(body, "CURV"), Number(body, "ERRS")));
    }

    private TdfStruct Send(ushort command, TdfStruct? body = null, string settings = "{}") =>
        world.Start(settings, ladder: true).Send(command, body).Body();

    private static TdfStruct User() => new([new TdfField(
        "USER", new TdfInteger(HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Login.BlazeId))]);

    private static TdfStruct Asked(bool current) => new([new TdfField("CSCH", new TdfInteger(current ? 1 : 0))]);

    private static NewMatch Rivals() =>
        new(73, true, new MatchOpponent(0, 2100000001, "Made-up Moles", "MMO", 80, []), 1, 2, 5, true);

    private void Play(params LadderResult[] results)
    {
        var config = HutConfig.Parse("{}", Path.GetTempPath());
        // Coins only: the made-up catalog is too small to fill a reward pack.
        var coins = config.Ladder with
        {
            Rewards = [.. config.Ladder.Rewards.Select(d => d.Select(r => r with { Packs = [] }).ToList())],
        };
        var ladder = new RivalsLadder(world.Store, world.CatalogPath, coins, config.Packs, config.StarterClub);
        foreach (var result in results)
        {
            Assert.Equal(LadderApplicationKind.Applied, ladder.Apply(world.Store.StartMatch(Rivals()), result).Kind);
        }
    }

    private static void AssertTags(TdfStruct message, params string[] tags) =>
        Assert.Equal(tags.Order(StringComparer.Ordinal), message.Fields.Select(f => f.Tag).Order(StringComparer.Ordinal));

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static TdfStruct Message(TdfStruct message, string tag) => Assert.IsType<TdfStruct>(Value(message, tag));

    private static List<TdfStruct> Messages(TdfStruct message, string tag) =>
        Assert.IsType<TdfList>(Value(message, tag)).Items.Select(Assert.IsType<TdfStruct>).ToList();
}
