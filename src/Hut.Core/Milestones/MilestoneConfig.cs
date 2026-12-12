namespace Hut.Core.Milestones;

/// <summary>What a milestone counts (REQ-026, R-059 section 4: all of it is read from a recorded match).</summary>
public enum MilestoneEvent
{
    /// <summary>One for every match played.</summary>
    GamesPlayed,

    /// <summary>One for every win, in regulation, overtime or a shootout.</summary>
    Wins,

    /// <summary>One for every win in overtime or a shootout.</summary>
    OvertimeWins,

    /// <summary>The goals scored by the player's team.</summary>
    Goals,

    /// <summary>The assists of the player's cards (known for Rivals matches only).</summary>
    Assists,

    /// <summary>One for every match won without a goal against.</summary>
    Shutouts,
}

/// <summary>One milestone: a goal on one counted event, with a reward (config section milestones).</summary>
/// <param name="Id">A stable number the game sees; never reused.</param>
/// <param name="Description">The text on the line.</param>
/// <param name="Event">What is counted.</param>
/// <param name="Mode">Only matches of this game mode count; 0 for every mode.</param>
/// <param name="Goal">The count that completes it.</param>
/// <param name="Coins">Coins granted on collect.</param>
/// <param name="Packs">Numbers of packs.definitions granted unopened on collect.</param>
/// <param name="RewardText">The reward as shown on the line; empty means made from the reward.</param>
public sealed record Milestone(
    int Id,
    string Description,
    MilestoneEvent Event,
    int Mode,
    int Goal,
    int Coins,
    IReadOnlyList<int> Packs,
    string RewardText);

/// <summary>A group of milestones as the Objectives screen lists them.</summary>
/// <param name="Id">A stable number the game sees; never reused.</param>
/// <param name="Name">The group's name.</param>
/// <param name="Category">The game's category: 1 milestones, 4 milestones 1, 5 milestones 2 (R-059 section 2).</param>
/// <param name="Milestones">In the order shown.</param>
public sealed record MilestoneGroup(int Id, string Name, int Category, IReadOnlyList<Milestone> Milestones);

/// <summary>The milestone list (REQ-026; config section milestones).</summary>
/// <param name="Groups">In the order shown; none when the section is absent.</param>
public sealed record MilestoneConfig(IReadOnlyList<MilestoneGroup> Groups)
{
    /// <summary>
    /// The number of a group's own objective (its header on the screen) is this plus the group's
    /// number; group and milestone numbers stay below it.
    /// </summary>
    public const int HeaderIdBase = 1_000_000_000;

    /// <summary>No milestones.</summary>
    public static MilestoneConfig None { get; } = new([]);

    /// <summary>Every milestone of every group.</summary>
    public IEnumerable<Milestone> All => Groups.SelectMany(g => g.Milestones);

    /// <summary>The milestone with the number, or null.</summary>
    public Milestone? Find(int id) => All.FirstOrDefault(m => m.Id == id);
}
