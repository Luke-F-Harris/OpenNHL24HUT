using Hut.Core.Rivals;

namespace Hut.Core.Tests.Rivals;

/// <summary>The ladder rules of ADR-0006 (T-152, REQ-050, REQ-041), on plain values.</summary>
public class LadderTests
{
    private static readonly LadderConfig Rules = LadderConfig.Default;

    private static LadderState At(int division, int points, int played, int streak = 0) =>
        new(division, points, streak, 1, 0, played, 0);

    // The state after the period's last match, which is a regulation loss (no points).
    private static PeriodClose Close(int division, int points, LadderConfig? rules = null)
    {
        var used = rules ?? Rules;
        return Ladder.Apply(At(division, points, used.PeriodMatches - 1), LadderResult.RegulationLoss, used).Closed!;
    }

    [Fact]
    public void A_new_player_starts_in_division_6_with_nothing()
    {
        var start = LadderState.Start;

        Assert.Equal((6, 0, 0, 1, 0), (start.Division, start.Points, start.Streak, start.Period, start.MatchesPlayed));
    }

    [Theory]
    [InlineData(LadderResult.Win, 3, 1, 0, 0)]
    [InlineData(LadderResult.OvertimeLoss, 1, 0, 0, 1)]
    [InlineData(LadderResult.RegulationLoss, 0, 0, 1, 0)]
    [InlineData(LadderResult.Abandoned, 0, 0, 1, 0)]
    public void Each_result_gives_its_points_and_counts_in_the_record(
        LadderResult result, int points, int wins, int losses, int overtimeLosses)
    {
        var step = Ladder.Apply(LadderState.Start, result, Rules);

        Assert.Equal(points, step.Points);
        Assert.Equal(
            (points, wins, losses, overtimeLosses, 1),
            (step.State.Points, step.State.Wins, step.State.Losses, step.State.OvertimeLosses, step.State.MatchesPlayed));
        Assert.Null(step.Closed);
    }

    [Theory]
    [InlineData(LadderResult.OvertimeLoss)]
    [InlineData(LadderResult.RegulationLoss)]
    [InlineData(LadderResult.Abandoned)]
    public void Wins_in_a_row_build_a_streak_and_any_loss_ends_it(LadderResult loss)
    {
        var state = LadderState.Start;
        for (var win = 1; win <= 7; win++)
        {
            state = Ladder.Apply(state, LadderResult.Win, Rules).State;
            Assert.Equal(win, state.Streak);
        }

        Assert.Equal(0, Ladder.Apply(state, loss, Rules).State.Streak);
    }

    [Fact]
    public void The_streak_goes_on_into_the_next_period()
    {
        var step = Ladder.Apply(At(6, 27, 9, streak: 9), LadderResult.Win, Rules);

        Assert.NotNull(step.Closed);
        Assert.Equal(10, step.State.Streak);
    }

    [Fact]
    public void A_period_closes_with_the_tenth_match_and_a_new_one_starts_empty()
    {
        var state = LadderState.Start;
        for (var match = 1; match <= 9; match++)
        {
            var step = Ladder.Apply(state, LadderResult.OvertimeLoss, Rules);
            Assert.Null(step.Closed);
            state = step.State;
        }

        var last = Ladder.Apply(state, LadderResult.Win, Rules);

        var closed = last.Closed!;
        Assert.Equal(
            (1, 6, 12, 1, 0, 9),
            (closed.Period, closed.Division, closed.Points, closed.Wins, closed.Losses, closed.OvertimeLosses));
        Assert.Equal(new LadderState(6, 0, 1, 2, 0, 0, 0), last.State);
    }

    [Theory]
    [InlineData(20, 3, Movement.Promoted)]
    [InlineData(30, 3, Movement.Promoted)]
    [InlineData(19, 4, Movement.Stayed)]
    [InlineData(9, 4, Movement.Stayed)]
    [InlineData(8, 5, Movement.Relegated)]
    [InlineData(0, 5, Movement.Relegated)]
    public void At_ten_matches_20_points_promote_and_8_or_fewer_relegate(int points, int after, Movement movement)
    {
        var closed = Close(4, points);

        Assert.Equal((4, after, movement), (closed.Division, closed.NewDivision, closed.Movement));
    }

    [Fact]
    public void Nobody_goes_above_division_1_or_below_division_6()
    {
        Assert.Equal((1, Movement.Stayed), (Close(1, 30).NewDivision, Close(1, 30).Movement));
        Assert.Equal((6, Movement.Stayed), (Close(6, 0).NewDivision, Close(6, 0).Movement));
    }

    [Theory]
    // Period length, most points that relegate, fewest that promote. Maximum: 3 per match.
    [InlineData(1, 0, 2)]
    [InlineData(5, 4, 10)]
    [InlineData(10, 8, 20)]
    [InlineData(20, 16, 40)]
    [InlineData(50, 40, 100)]
    public void The_thresholds_follow_the_period_length(int matches, int relegated, int promoted)
    {
        var rules = Rules with { PeriodMatches = matches };

        Assert.Equal((matches * 3, relegated, promoted), (rules.PeriodMaximum, rules.RelegationPoints, rules.PromotionPoints));
        Assert.Equal(Movement.Relegated, Close(3, relegated, rules).Movement);
        Assert.Equal(Movement.Stayed, Close(3, relegated + 1, rules).Movement);
        Assert.Equal(Movement.Stayed, Close(3, promoted - 1, rules).Movement);
        Assert.Equal(Movement.Promoted, Close(3, promoted, rules).Movement);
    }

    [Fact]
    public void A_period_shortened_below_the_matches_played_closes_with_the_next_one()
    {
        var rules = Rules with { PeriodMatches = 4 };

        var step = Ladder.Apply(At(6, 3, 7), LadderResult.Win, rules);

        Assert.Equal((8, 6), (step.Closed!.Matches, step.Closed.Points));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(8, 1)]
    [InlineData(9, 2)]
    [InlineData(14, 2)]
    [InlineData(15, 3)]
    [InlineData(19, 3)]
    [InlineData(20, 4)]
    [InlineData(30, 4)]
    public void The_reward_comes_from_the_division_played_in_and_the_points_tier(int points, int tier)
    {
        var rules = Rules with
        {
            Rewards = Enumerable.Range(1, 6)
                .Select(d => (IReadOnlyList<PeriodReward>)Enumerable.Range(1, 4)
                    .Select(t => new PeriodReward((d * 10) + t, [d, t]))
                    .ToList())
                .ToList(),
        };

        var closed = Close(2, points, rules);

        Assert.Equal((tier, 20 + tier), (closed.Tier, closed.Reward.Coins));
        Assert.Equal([2, tier], closed.Reward.Packs);
    }

    [Theory]
    [InlineData(6, 0, 0.0)]
    [InlineData(5, 0, 0.5)]
    [InlineData(4, 0, 1.0)]
    [InlineData(3, 0, 1.5)]
    [InlineData(2, 0, 2.0)]
    [InlineData(1, 0, 2.5)]
    [InlineData(6, 1, 0.4)]
    [InlineData(6, 4, 1.6)]
    [InlineData(6, 5, 2.0)]
    [InlineData(6, 6, 2.0)]
    [InlineData(1, 40, 4.5)]
    public void The_opponent_bonus_adds_the_division_and_the_capped_streak(int division, int streak, double bonus) =>
        Assert.Equal(bonus, Rules.OpponentBonus(division, streak), 9);
}
