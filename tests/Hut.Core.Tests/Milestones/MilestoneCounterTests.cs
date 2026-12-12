using Hut.Core.Matches;
using Hut.Core.Milestones;

namespace Hut.Core.Tests.Milestones;

/// <summary>The counting rules of the milestones (T-166, REQ-026).</summary>
public class MilestoneCounterTests
{
    private static Milestone M(int id, MilestoneEvent e, int mode = 0, int goal = 10) => new(id, "x", e, mode, goal, 100, [], "");

    private static readonly MilestoneConfig Config = new([new MilestoneGroup(1, "G", 1,
    [
        M(1, MilestoneEvent.GamesPlayed),
        M(2, MilestoneEvent.Wins),
        M(3, MilestoneEvent.OvertimeWins),
        M(4, MilestoneEvent.Goals),
        M(5, MilestoneEvent.Assists),
        M(6, MilestoneEvent.Shutouts),
        M(7, MilestoneEvent.Wins, 73),
        M(8, MilestoneEvent.GamesPlayed, 72),
    ])]);

    private static Dictionary<int, int> Count(int mode, int forGoals, int against, bool overtime = false, bool shootout = false, int assists = 0) =>
        MilestoneCounter.Count(Config, new MatchFacts(mode, new MatchScore(forGoals, against, overtime, shootout), assists))
            .ToDictionary(i => i.MilestoneId, i => i.Amount);

    [Fact]
    public void A_regulation_win_counts_games_wins_goals_and_a_shutout()
    {
        Assert.Equal(new Dictionary<int, int> { [1] = 1, [2] = 1, [4] = 3, [6] = 1, [8] = 1 }, Count(72, 3, 0));
    }

    [Fact]
    public void An_overtime_or_shootout_win_counts_as_an_overtime_win()
    {
        Assert.Equal(new Dictionary<int, int> { [1] = 1, [2] = 1, [3] = 1, [4] = 3, [7] = 1 }, Count(73, 3, 2, overtime: true));
        Assert.Equal(1, Count(73, 1, 0, overtime: true, shootout: true)[3]);
    }

    [Fact]
    public void A_loss_counts_games_and_goals_only()
    {
        Assert.Equal(new Dictionary<int, int> { [1] = 1, [4] = 2, [8] = 1 }, Count(72, 2, 5));
        Assert.Equal(new Dictionary<int, int> { [1] = 1, [4] = 1 }, Count(73, 1, 2, overtime: true));
    }

    [Fact]
    public void A_mode_filter_counts_only_its_own_mode()
    {
        Assert.DoesNotContain(7, Count(72, 4, 1).Keys);
        Assert.Contains(7, Count(73, 4, 1).Keys);
        Assert.DoesNotContain(8, Count(73, 4, 1).Keys);
    }

    [Fact]
    public void Assists_are_counted_when_the_match_has_them()
    {
        Assert.Equal(4, Count(73, 3, 1, assists: 4)[5]);
        Assert.DoesNotContain(5, Count(72, 3, 1).Keys);
    }

    [Fact]
    public void A_level_score_adds_nothing_and_no_amount_is_zero()
    {
        Assert.Empty(MilestoneCounter.Count(Config, new MatchFacts(73, new MatchScore(2, 2, false, false))));
        Assert.DoesNotContain(4, Count(72, 0, 3).Keys);
    }

    [Fact]
    public void The_goal_travels_with_the_increment()
    {
        var one = new MilestoneConfig([new MilestoneGroup(1, "G", 1, [M(9, MilestoneEvent.Wins, goal: 42)])]);

        var add = Assert.Single(MilestoneCounter.Count(one, new MatchFacts(72, new MatchScore(1, 0, false, false))));

        Assert.Equal(new MilestoneIncrement(9, 1, 42), add);
    }

    // Property: over many random matches, the total of each milestone does not depend on the order,
    // and each equals a count made straight from the definition.
    [Fact]
    public void Totals_follow_the_definitions_in_any_order()
    {
        var random = new Random(166);
        var matches = Enumerable.Range(0, 300).Select(_ =>
        {
            var f = random.Next(0, 8);
            var a = random.Next(0, 8);
            var level = f == a;
            return new MatchFacts(
                random.Next(2) == 0 ? 72 : 73,
                new MatchScore(level ? f + 1 : f, a, random.Next(4) == 0, random.Next(10) == 0),
                random.Next(0, 6));
        }).ToList();

        Dictionary<int, long> Total(IEnumerable<MatchFacts> list)
        {
            var total = new Dictionary<int, long>();
            foreach (var increment in list.SelectMany(m => MilestoneCounter.Count(Config, m)))
            {
                Assert.True(increment.Amount > 0);
                total[increment.MilestoneId] = total.GetValueOrDefault(increment.MilestoneId) + increment.Amount;
            }

            return total;
        }

        var forward = Total(matches);
        var shuffled = Total(matches.OrderBy(_ => random.Next()));
        Assert.Equal(forward.OrderBy(p => p.Key), shuffled.OrderBy(p => p.Key));
        Assert.Equal(matches.Count, forward[1]);
        Assert.Equal(matches.Count(m => m.Score.For > m.Score.Against), forward[2]);
        Assert.Equal(matches.Sum(m => (long)m.Score.For), forward[4]);
        Assert.Equal(matches.Count(m => m.Score.For > m.Score.Against && m.Score.Against == 0), forward.GetValueOrDefault(6));
        Assert.Equal(matches.Count(m => m.Mode == 73 && m.Score.For > m.Score.Against), forward[7]);
        Assert.Equal(matches.Count(m => m.Mode == 72), forward[8]);
    }

    [Fact]
    public void Assists_of_the_cards_are_the_skaters_third_number()
    {
        CardNumbers[] cards =
        [
            new(1, [1, 2, 3, 0, 0]),
            new(2, [1, 0, 2, 0, 0]),
            new(5, [1, 1, 3600, 2, 20]),
        ];

        Assert.Equal(5, RivalsResult.Assists(cards));
    }
}
