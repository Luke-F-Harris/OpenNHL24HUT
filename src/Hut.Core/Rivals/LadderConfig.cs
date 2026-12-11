namespace Hut.Core.Rivals;

/// <summary>
/// The rules of the local Rivals ladder (ADR-0006; config section rivals). The rewards are
/// placeholders until the economy is tuned.
/// </summary>
/// <param name="GameMode">The game's mode number of a Rivals match; only such ranked matches count.</param>
/// <param name="PeriodMatches">Matches per period (requirements section 2.1).</param>
/// <param name="PromotionFraction">This share of the period maximum or more promotes.</param>
/// <param name="RelegationFraction">This share of the period maximum or less relegates.</param>
/// <param name="UpperTierFraction">From this share, a period that does not promote pays the third tier, not the second.</param>
/// <param name="Rewards">By division (the first entry is division 1), then by tier, lowest first.</param>
/// <param name="DivisionBonus">Added to the opponent's target strength, by division (the first entry is division 1).</param>
/// <param name="StreakStep">Added to the target for each win in a row.</param>
/// <param name="StreakCap">The most wins in a row that add to it.</param>
public sealed record LadderConfig(
    int GameMode,
    int PeriodMatches,
    int WinPoints,
    int OvertimeLossPoints,
    int LossPoints,
    double PromotionFraction,
    double RelegationFraction,
    double UpperTierFraction,
    IReadOnlyList<IReadOnlyList<PeriodReward>> Rewards,
    IReadOnlyList<double> DivisionBonus,
    double StreakStep,
    int StreakCap)
{
    public const int Divisions = 6;
    public const int Tiers = 4;

    // GameMode HUT_RIVALS (R-051, seen in the match registration).
    private const int RivalsMode = 73;

    // Room for a fraction written with ten places, such as two thirds.
    private const double Rounding = 1e-6;

    /// <summary>The same values as the shipped config file (a test checks that).</summary>
    public static LadderConfig Default { get; } = new(
        RivalsMode,
        10,
        3,
        1,
        0,
        0.6666666667,
        0.27,
        0.5,
        [
            [Pays(2500, 12), Pays(4000, 13), Pays(6000, 13, 31), Pays(8000, 13, 13, 31)],
            [Pays(2000, 12), Pays(3000, 12, 12), Pays(5000, 13), Pays(6500, 13, 12, 31)],
            [Pays(1500, 12), Pays(2500, 12), Pays(4000, 12, 12), Pays(5000, 13, 31)],
            [Pays(1000, 11), Pays(2000, 12), Pays(3000, 12), Pays(4000, 12, 12)],
            [Pays(750, 11), Pays(1500, 11), Pays(2000, 12), Pays(3000, 12, 11)],
            [Pays(500, 11), Pays(1000, 11), Pays(1500, 12), Pays(2000, 12)],
        ],
        [2.5, 2.0, 1.5, 1.0, 0.5, 0.0],
        0.4,
        5);

    /// <summary>
    /// The CPU difficulty of a match, by division (the first entry is division 1), in the game's
    /// numbers: Rookie 0 to Superstar 4 (REQ-043, ADR-0006).
    /// </summary>
    public IReadOnlyList<int> CpuDifficulty { get; init; } = [4, 4, 3, 3, 2, 2];

    public const int HighestDifficulty = 4;

    /// <summary>The CPU difficulty of a match played in a division.</summary>
    public int Difficulty(int division) => CpuDifficulty[division - 1];

    /// <summary>The most points a period can bring.</summary>
    public int PeriodMaximum => WinPoints * PeriodMatches;

    /// <summary>The fewest points that promote.</summary>
    public int PromotionPoints => AtLeast(PromotionFraction);

    /// <summary>The most points that relegate.</summary>
    public int RelegationPoints => (int)Math.Floor((RelegationFraction * PeriodMaximum) + Rounding);

    /// <summary>The fewest points of the third reward tier.</summary>
    public int UpperTierPoints => AtLeast(UpperTierFraction);

    /// <summary>
    /// The reward tier of a period's points: 4 when they promote, 1 when they relegate, else 3 from
    /// <see cref="UpperTierPoints"/> and 2 below.
    /// </summary>
    public int Tier(int points) =>
        points >= PromotionPoints ? 4
        : points <= RelegationPoints ? 1
        : points >= UpperTierPoints ? 3
        : 2;

    public PeriodReward Reward(int division, int tier) => Rewards[division - 1][tier - 1];

    /// <summary>
    /// What is added to the player's strength for the opponent's target (REQ-041, design 3.7): the
    /// division's bonus and the streak's.
    /// </summary>
    public double OpponentBonus(int division, int streak) =>
        DivisionBonus[division - 1] + (Math.Min(streak, StreakCap) * StreakStep);

    private int AtLeast(double fraction) => (int)Math.Ceiling((fraction * PeriodMaximum) - Rounding);

    private static PeriodReward Pays(int coins, params int[] packs) => new(coins, packs);
}
