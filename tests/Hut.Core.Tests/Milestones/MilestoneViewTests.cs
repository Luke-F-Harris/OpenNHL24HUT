using Hut.Core.Milestones;
using Hut.Core.Packs;

namespace Hut.Core.Tests.Milestones;

/// <summary>What the Objectives screen shows of a milestone (T-167, REQ-026).</summary>
public class MilestoneViewTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private static MilestoneConfig Config(int goal = 10) => new([new MilestoneGroup(1, "G", 1,
    [
        new Milestone(1, "Win", MilestoneEvent.Wins, 0, goal, 500, [], ""),
        new Milestone(2, "Play", MilestoneEvent.GamesPlayed, 0, 5, 0, [11], ""),
    ])]);

    private static SavedMilestone Saved(int id, long progress, MilestoneState state) =>
        new(id, progress, state, At, state == MilestoneState.Collected ? At : null);

    [Fact]
    public void A_milestone_without_a_saved_row_has_a_count_of_zero()
    {
        var views = MilestoneView.All(Config(), []);

        Assert.All(views, v => Assert.Equal((0L, MilestoneState.InProgress, 0), (v.Count, v.State, v.Shown)));
        Assert.Equal([1, 2], views.Select(v => v.Milestone.Id));
    }

    [Fact]
    public void The_shown_count_stops_at_the_goal_and_the_state_follows_the_config_goal()
    {
        var views = MilestoneView.All(Config(goal: 10), [Saved(1, 14, MilestoneState.Complete)]);
        Assert.Equal((14L, 10, MilestoneState.Complete), (views[0].Count, views[0].Shown, views[0].State));

        var raised = MilestoneView.All(Config(goal: 20), [Saved(1, 14, MilestoneState.Complete)]);
        Assert.Equal((14, MilestoneState.InProgress), (raised[0].Shown, raised[0].State));
    }

    [Fact]
    public void A_collected_milestone_stays_collected_and_a_removed_one_is_left_out()
    {
        var views = MilestoneView.All(Config(goal: 99), [Saved(1, 3, MilestoneState.Collected), Saved(77, 5, MilestoneState.Complete)]);

        Assert.Equal(MilestoneState.Collected, views[0].State);
        Assert.Equal(2, views.Count);
    }

    [Fact]
    public void The_reward_text_is_made_from_the_reward_unless_the_settings_give_one()
    {
        var packs = PackConfig.Default;
        var pack = packs.Find(11)!;

        Assert.Equal("+500 COINS", MilestoneView.RewardText(Config().All.First(), packs));
        Assert.Equal(pack.Name.ToUpperInvariant(), MilestoneView.RewardText(Config().All.Last(), packs));
        Assert.Equal(
            $"+1,500 COINS, {pack.Name.ToUpperInvariant()}",
            MilestoneView.RewardText(new Milestone(3, "x", MilestoneEvent.Wins, 0, 1, 1500, [11], ""), packs));
        Assert.Equal("Free!", MilestoneView.RewardText(new Milestone(3, "x", MilestoneEvent.Wins, 0, 1, 1500, [11], "Free!"), packs));
        Assert.Equal("+5 COINS", MilestoneView.RewardText(new Milestone(3, "x", MilestoneEvent.Wins, 0, 1, 5, [9999], ""), packs));
    }
}
