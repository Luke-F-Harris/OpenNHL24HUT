using Hut.Core.Rivals;

namespace Hut.Core.Champions;

/// <summary>
/// One run (ADR-0012, REQ-051). Its length and reward table are those of the settings when it
/// opened. Every match of the run is played; anything but a win is a loss. Pure: no input or output.
/// </summary>
/// <param name="Number">The run's number, from 1.</param>
public sealed record ChampionsRun(
    int Number, int Length, int Wins, int Losses, IReadOnlyList<ChampionsReward> Rewards)
{
    public int Played => Wins + Losses;

    /// <summary>The last match is recorded.</summary>
    public bool Over => Played >= Length;

    /// <summary>What the run pays, once it is over; null before.</summary>
    public ChampionsReward? Reward => Over ? Rewards[Wins] : null;

    public static ChampionsRun Open(int number, ChampionsConfig rules) =>
        new(number, rules.RunMatches, 0, 0, rules.Rewards);

    /// <summary>The run after one more match.</summary>
    /// <exception cref="InvalidOperationException">The run is over.</exception>
    public ChampionsRun Count(LadderResult result) =>
        Over ? throw new InvalidOperationException("The run is over.")
        : result == LadderResult.Win ? this with { Wins = Wins + 1 }
        : this with { Losses = Losses + 1 };
}
