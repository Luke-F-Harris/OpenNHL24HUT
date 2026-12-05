using Hut.Core.Matches;

namespace Hut.Core.Tests.Matches;

/// <summary>The outcomes and rewards of a finished match (T-119, REQ-020, REQ-031).</summary>
public class MatchRulesTests
{
    [Theory]
    [InlineData(1, 0, false, false, MatchOutcome.Win)]
    [InlineData(3, 2, true, false, MatchOutcome.Win)]
    [InlineData(1, 0, true, true, MatchOutcome.Win)]
    [InlineData(0, 5, false, false, MatchOutcome.Loss)]
    [InlineData(0, 1, true, false, MatchOutcome.OvertimeLoss)]
    // A shootout counts as overtime (owner, 2026-12-04), also if the overtime flag were not set.
    [InlineData(0, 1, true, true, MatchOutcome.OvertimeLoss)]
    [InlineData(0, 1, false, true, MatchOutcome.OvertimeLoss)]
    public void The_outcome_follows_the_goals_and_how_the_match_ended(
        int goals, int against, bool overtime, bool shootout, MatchOutcome outcome) =>
        Assert.Equal(outcome, new MatchScore(goals, against, overtime, shootout).Outcome);

    [Fact]
    public void A_level_score_has_no_outcome() =>
        Assert.Throws<InvalidOperationException>(() => new MatchScore(2, 2, true, true).Outcome);

    [Theory]
    [InlineData(MatchOutcome.Win, 11)]
    [InlineData(MatchOutcome.OvertimeLoss, 22)]
    [InlineData(MatchOutcome.Loss, 33)]
    public void Each_outcome_has_its_own_reward(MatchOutcome outcome, int coins) =>
        Assert.Equal(coins, new MatchRewards(11, 22, 33).For(outcome));
}
