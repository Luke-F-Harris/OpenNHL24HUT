using System.Globalization;
using Hut.Core.Packs;

namespace Hut.Core.Milestones;

/// <summary>A milestone as the Objectives screen shows it now: its definition with the saved count.</summary>
/// <param name="Milestone">The definition (the config file's, so a changed goal applies at once).</param>
/// <param name="Count">The saved count; it may pass the goal.</param>
/// <param name="State">In progress, complete (reward waiting) or collected.</param>
public sealed record MilestoneView(Milestone Milestone, long Count, MilestoneState State)
{
    /// <summary>The count the screen shows: never above the goal.</summary>
    public int Shown => (int)Math.Min(Count, Milestone.Goal);

    /// <summary>
    /// Every milestone of the config with its saved count. A collected one stays collected whatever
    /// the goal is now; otherwise it is complete when the count reaches the goal in the config. A
    /// saved row of a milestone that is no longer in the config is left out.
    /// </summary>
    public static IReadOnlyList<MilestoneView> All(MilestoneConfig config, IReadOnlyList<SavedMilestone> saved)
    {
        var byId = saved.ToDictionary(s => s.MilestoneId);
        return config.All.Select(m =>
        {
            var row = byId.GetValueOrDefault(m.Id);
            var count = row?.Progress ?? 0;
            var state = row?.State == MilestoneState.Collected ? MilestoneState.Collected
                : count >= m.Goal ? MilestoneState.Complete
                : MilestoneState.InProgress;
            return new MilestoneView(m, count, state);
        }).ToList();
    }

    /// <summary>
    /// The reward as the line shows it: the config's text, or one made from the coins and the packs
    /// (for example "+500 COINS, GOLD PACK"). A pack that the settings do not define is left out.
    /// </summary>
    public static string RewardText(Milestone milestone, PackConfig packs)
    {
        if (milestone.RewardText.Length > 0)
        {
            return milestone.RewardText;
        }

        var parts = new List<string>();
        if (milestone.Coins > 0)
        {
            parts.Add($"+{milestone.Coins.ToString("N0", CultureInfo.InvariantCulture)} COINS");
        }

        parts.AddRange(milestone.Packs.Select(id => packs.Find(id)?.Name).OfType<string>().Select(n => n.ToUpperInvariant()));
        return string.Join(", ", parts);
    }
}
