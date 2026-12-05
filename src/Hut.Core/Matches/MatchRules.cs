namespace Hut.Core.Matches;

/// <summary>How a finished match ended for the club.</summary>
public enum MatchOutcome
{
    Win,
    Loss,

    /// <summary>A loss after overtime or a shootout (owner, 2026-12-04: a shootout counts as overtime).</summary>
    OvertimeLoss,
}

/// <summary>A finished match's score as the game reports it (R-040 section 3).</summary>
/// <param name="For">The club's goals; a shootout counts one goal for its winner.</param>
/// <param name="Against">The opponent's goals.</param>
/// <param name="Overtime">Overtime was played.</param>
/// <param name="Shootout">A shootout was played.</param>
public sealed record MatchScore(int For, int Against, bool Overtime, bool Shootout)
{
    /// <summary>
    /// More goals: a win. Fewer: a loss, or an overtime loss when overtime or a shootout was
    /// played.
    /// </summary>
    /// <exception cref="InvalidOperationException">The score is level: no match ends so (R-040).</exception>
    public MatchOutcome Outcome =>
        For > Against ? MatchOutcome.Win
        : For < Against ? (Overtime || Shootout ? MatchOutcome.OvertimeLoss : MatchOutcome.Loss)
        : throw new InvalidOperationException("A level score has no outcome.");
}

/// <summary>The coins a finished match credits, by its outcome (REQ-020). An abandoned match gets none.</summary>
public sealed record MatchRewards(int Win, int OvertimeLoss, int Loss)
{
    public int For(MatchOutcome outcome) => outcome switch
    {
        MatchOutcome.Win => Win,
        MatchOutcome.OvertimeLoss => OvertimeLoss,
        MatchOutcome.Loss => Loss,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
    };
}
