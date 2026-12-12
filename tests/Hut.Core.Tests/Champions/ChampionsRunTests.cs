using Hut.Core.Champions;
using Hut.Core.Rivals;

namespace Hut.Core.Tests.Champions;

/// <summary>The rules of a Champions run (T-176, ADR-0012, REQ-051). Every number here is made up.</summary>
public class ChampionsRunTests
{
    private static readonly ChampionsConfig Rules = ChampionsConfig.Default;

    private static readonly LadderResult[] Results = Enum.GetValues<LadderResult>();

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void A_run_is_earned_at_the_third_qualifying_win(int wins, bool earned) =>
        Assert.Equal(earned, Rules.Earns(wins));

    [Fact]
    public void A_new_run_has_the_length_and_rewards_of_the_settings()
    {
        var run = ChampionsRun.Open(4, Rules);

        Assert.Equal((4, 5, 0, 0, 0, false), (run.Number, run.Length, run.Wins, run.Losses, run.Played, run.Over));
        Assert.Null(run.Reward);
        Assert.Equal(6, run.Rewards.Count);
    }

    [Theory]
    [InlineData(LadderResult.Win, 1, 0)]
    [InlineData(LadderResult.RegulationLoss, 0, 1)]
    [InlineData(LadderResult.OvertimeLoss, 0, 1)]
    [InlineData(LadderResult.Abandoned, 0, 1)]
    public void Every_match_is_a_win_or_a_loss(LadderResult result, int wins, int losses)
    {
        var run = ChampionsRun.Open(1, Rules).Count(result);

        Assert.Equal((wins, losses, 1), (run.Wins, run.Losses, run.Played));
    }

    [Theory]
    [InlineData(0, 500)]
    [InlineData(1, 750, 11)]
    [InlineData(2, 1000, 11)]
    [InlineData(3, 2000, 12)]
    [InlineData(4, 4000, 13)]
    [InlineData(5, 6000, 13, 31)]
    public void The_reward_is_that_of_the_number_of_wins(int wins, int coins, params int[] packs)
    {
        var run = ChampionsRun.Open(1, Rules);
        for (var match = 0; match < 5; match++)
        {
            run = run.Count(match < wins ? LadderResult.Win : LadderResult.RegulationLoss);
        }

        Assert.True(run.Over);
        Assert.Equal(coins, run.Reward!.Coins);
        Assert.Equal(packs, run.Reward.Packs);
    }

    [Fact]
    public void Property_the_record_adds_up_and_the_run_ends_exactly_at_its_length()
    {
        var random = new Random(176);
        for (var trial = 0; trial < 500; trial++)
        {
            var length = random.Next(1, 12);
            var run = ChampionsRun.Open(1, Rules with { RunMatches = length, Rewards = Table(length) });
            var wins = 0;
            for (var match = 1; match <= length; match++)
            {
                Assert.False(run.Over);
                Assert.Null(run.Reward);
                var result = Results[random.Next(Results.Length)];
                wins += result == LadderResult.Win ? 1 : 0;

                run = run.Count(result);

                Assert.Equal((wins, match - wins, match), (run.Wins, run.Losses, run.Played));
            }

            Assert.True(run.Over);
            Assert.Equal(wins, run.Reward!.Coins);
            Assert.Throws<InvalidOperationException>(() => run.Count(LadderResult.Win));
        }
    }

    [Theory]
    [InlineData(0, 1.5)]
    [InlineData(1, 2.0)]
    [InlineData(4, 3.5)]
    public void The_opponent_grows_with_the_wins_of_the_run(int wins, double bonus) =>
        Assert.Equal(bonus, Rules.OpponentBonusAfter(wins));

    // A table whose coins are the number of wins.
    private static List<ChampionsReward> Table(int length) =>
        Enumerable.Range(0, length + 1).Select(wins => new ChampionsReward(wins, [])).ToList();
}
