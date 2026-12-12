using Hut.Core.Config;

namespace Hut.Core.Champions;

/// <summary>What the end of a run pays for its number of wins.</summary>
/// <param name="Packs">Pack numbers of the config section packs; one may be named more than once.</param>
public sealed record ChampionsReward(int Coins, IReadOnlyList<int> Packs);

/// <summary>
/// The rules of local Champions (ADR-0012; config section champions). The rules and numbers are our
/// own design, not NHL 24's.
/// </summary>
/// <param name="QualifyModes">The game's mode numbers whose wins qualify for a run.</param>
/// <param name="QualifyWins">The wins in those modes that open a run.</param>
/// <param name="RunMatches">The matches of a run that opens from now on.</param>
/// <param name="Rewards">By the run's number of wins, 0 to <paramref name="RunMatches"/>: one entry each.</param>
/// <param name="OpponentBonus">Added to the player's strength for the opponent's target strength.</param>
/// <param name="WinStep">Added to it for each win already in the run.</param>
/// <param name="CpuDifficulty">In the game's numbers: Rookie 0 to Superstar 4 (REQ-043).</param>
/// <param name="Match">The match's settings; its skill level is replaced by <paramref name="CpuDifficulty"/>.</param>
public sealed record ChampionsConfig(
    IReadOnlyList<int> QualifyModes,
    int QualifyWins,
    int RunMatches,
    IReadOnlyList<ChampionsReward> Rewards,
    double OpponentBonus,
    double WinStep,
    int CpuDifficulty,
    RivalsMatchConfig Match)
{
    /// <summary>The same values as the shipped config file (a test checks that).</summary>
    public static ChampionsConfig Default { get; } = new(
        [MatchConfig.SquadBattlesMode],
        3,
        5,
        [Pays(500), Pays(750, 11), Pays(1000, 11), Pays(2000, 12), Pays(4000, 13), Pays(6000, 13, 31)],
        1.5,
        0.5,
        3,
        RivalsConfig.Default.Match);

    /// <summary>Whether this many qualifying wins open a run.</summary>
    public bool Earns(int qualifyingWins) => qualifyingWins >= QualifyWins;

    /// <summary>The opponent's strength bonus after so many wins in the run (REQ-040, 041).</summary>
    public double OpponentBonusAfter(int wins) => OpponentBonus + (wins * WinStep);

    private static ChampionsReward Pays(int coins, params int[] packs) => new(coins, packs);
}
