namespace Hut.Core.Rivals;

/// <summary>How a ranked match ended, as the ladder counts it (ADR-0006).</summary>
public enum LadderResult
{
    /// <summary>A win in regulation, overtime or a shootout.</summary>
    Win,

    RegulationLoss,

    /// <summary>A loss in overtime or a shootout.</summary>
    OvertimeLoss,

    /// <summary>Quit or crash: counts as a regulation loss.</summary>
    Abandoned,
}

/// <summary>What the end of a period did to the division.</summary>
public enum Movement
{
    Stayed,
    Promoted,
    Relegated,
}

/// <summary>Where the player stands on the ladder: the division, the streak and the running period.</summary>
/// <param name="Division">6 (lowest, where everyone starts) to 1 (highest).</param>
/// <param name="Points">The points of the running period.</param>
/// <param name="Streak">Wins in a row, across periods; any loss ends it.</param>
/// <param name="Period">The running period's number, from 1.</param>
/// <param name="Wins">Matches of the running period that were won.</param>
/// <param name="Losses">Those lost in regulation or abandoned.</param>
/// <param name="OvertimeLosses">Those lost in overtime or a shootout.</param>
public sealed record LadderState(
    int Division, int Points, int Streak, int Period, int Wins, int Losses, int OvertimeLosses)
{
    public const int LowestDivision = 6;
    public const int HighestDivision = 1;

    /// <summary>Before the first ranked match.</summary>
    public static LadderState Start { get; } = new(LowestDivision, 0, 0, 1, 0, 0, 0);

    /// <summary>The matches recorded in the running period.</summary>
    public int MatchesPlayed => Wins + Losses + OvertimeLosses;
}

/// <summary>What the end of a period pays.</summary>
/// <param name="Packs">Pack numbers of the config section packs; one may be named more than once.</param>
public sealed record PeriodReward(int Coins, IReadOnlyList<int> Packs);

/// <summary>A period that has ended.</summary>
/// <param name="Division">The division it was played in.</param>
/// <param name="NewDivision">The division of the next period.</param>
/// <param name="Tier">The reward tier its points reached, 1 (lowest) to 4.</param>
public sealed record PeriodClose(
    int Period,
    int Division,
    int NewDivision,
    int Points,
    int Wins,
    int Losses,
    int OvertimeLosses,
    int Tier,
    PeriodReward Reward)
{
    public int Matches => Wins + Losses + OvertimeLosses;

    public Movement Movement =>
        NewDivision < Division ? Movement.Promoted
        : NewDivision > Division ? Movement.Relegated
        : Movement.Stayed;
}

/// <summary>What one match did.</summary>
/// <param name="State">The standing afterwards; if the period closed, that of the new one.</param>
/// <param name="Points">The points the match gave.</param>
/// <param name="Closed">The period the match ended, or null.</param>
public sealed record LadderStep(LadderState State, int Points, PeriodClose? Closed);

/// <summary>The ladder rules of ADR-0006 (REQ-050). Pure: no input or output.</summary>
public static class Ladder
{
    /// <summary>
    /// Counts one match: its points and the streak, and, when the period has its number of matches,
    /// the end of the period with its reward and the move up or down.
    /// </summary>
    public static LadderStep Apply(LadderState state, LadderResult result, LadderConfig rules)
    {
        var points = result switch
        {
            LadderResult.Win => rules.WinPoints,
            LadderResult.OvertimeLoss => rules.OvertimeLossPoints,
            LadderResult.RegulationLoss or LadderResult.Abandoned => rules.LossPoints,
            _ => throw new ArgumentOutOfRangeException(nameof(result)),
        };
        var won = result == LadderResult.Win;
        var overtime = result == LadderResult.OvertimeLoss;
        var next = state with
        {
            Points = state.Points + points,
            Streak = won ? state.Streak + 1 : 0,
            Wins = state.Wins + (won ? 1 : 0),
            Losses = state.Losses + (won || overtime ? 0 : 1),
            OvertimeLosses = state.OvertimeLosses + (overtime ? 1 : 0),
        };

        // "At or above", so that a period shortened in the settings closes with its next match.
        if (next.MatchesPlayed < rules.PeriodMatches)
        {
            return new LadderStep(next, points, null);
        }

        var division =
            next.Points >= rules.PromotionPoints ? Math.Max(next.Division - 1, LadderState.HighestDivision)
            : next.Points <= rules.RelegationPoints ? Math.Min(next.Division + 1, LadderState.LowestDivision)
            : next.Division;
        var tier = rules.Tier(next.Points);
        var closed = new PeriodClose(
            next.Period,
            next.Division,
            division,
            next.Points,
            next.Wins,
            next.Losses,
            next.OvertimeLosses,
            tier,
            rules.Reward(next.Division, tier));
        return new LadderStep(
            new LadderState(division, 0, next.Streak, next.Period + 1, 0, 0, 0), points, closed);
    }
}
