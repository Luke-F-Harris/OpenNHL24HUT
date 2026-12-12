namespace Hut.Core.Milestones;

/// <summary>The state of a milestone, the number the game's Objectives screen takes (R-059 section 2).</summary>
public enum MilestoneState
{
    /// <summary>The goal is not reached.</summary>
    InProgress = 0,

    /// <summary>The goal is reached and the reward waits to be collected.</summary>
    Complete = 1,

    /// <summary>The reward was collected.</summary>
    Collected = 2,
}

/// <summary>What one recorded match adds to one milestone.</summary>
/// <param name="MilestoneId">The milestone's number.</param>
/// <param name="Amount">How much the match adds, 1 or more.</param>
/// <param name="Goal">The milestone's goal now; reaching it makes the milestone complete.</param>
public sealed record MilestoneIncrement(int MilestoneId, int Amount, int Goal);

/// <summary>The saved progress of one milestone.</summary>
/// <param name="MilestoneId">The milestone's number.</param>
/// <param name="Progress">The count so far; it may pass the goal.</param>
/// <param name="State">See <see cref="MilestoneState"/>.</param>
/// <param name="UpdatedAt">When a match last added to it.</param>
/// <param name="CollectedAt">When its reward was collected; null before.</param>
public sealed record SavedMilestone(int MilestoneId, long Progress, MilestoneState State, DateTimeOffset UpdatedAt, DateTimeOffset? CollectedAt);

/// <summary>What collecting milestone rewards did.</summary>
/// <param name="Collected">The milestones whose rewards were granted now; none when there was nothing to collect.</param>
/// <param name="Coins">The club's coins afterwards.</param>
public sealed record MilestoneCollection(IReadOnlyList<Milestone> Collected, long Coins);
