using System.Globalization;

namespace Hut.Core.Rivals;

/// <summary>One of the four reward tiers of a division, as the Rivals screens show it.</summary>
/// <param name="Number">1 (lowest) to 4.</param>
/// <param name="MinPoints">The period points it starts at.</param>
/// <param name="MaxPoints">Where the next tier starts; for the top tier the period maximum.</param>
/// <param name="Reward">What a period ending in it pays.</param>
/// <param name="Description">What it does to the division and what it pays, in words.</param>
public sealed record BoardTier(
    int Number, string Name, int MinPoints, int MaxPoints, PeriodReward Reward, string Description);

/// <summary>
/// What the Rivals screens say about the ladder (T-153, REQ-050, ADR-0006). Pure: no input or
/// output. The game's screens are made for a points ladder with tiers, which ours maps onto, and for
/// a "skill rating" that places the divisions on one scale, which ours does not have: it is made
/// from the division and the points (<see cref="Rating"/>).
/// </summary>
public static class RivalsBoard
{
    /// <summary>The width of one division on the skill rating scale.</summary>
    public const int RatingPerDivision = 100;

    private static readonly string[] Difficulties = ["Rookie", "Semi-Pro", "Pro", "All-Star", "Superstar"];

    /// <summary>The four tiers of a division, lowest first.</summary>
    public static IReadOnlyList<BoardTier> Tiers(LadderConfig rules, int division)
    {
        // A very short period can leave a tier without points of its own; it then starts where the
        // next one does.
        var second = Math.Max(rules.RelegationPoints + 1, 0);
        var third = Math.Max(rules.UpperTierPoints, second);
        var fourth = Math.Max(rules.PromotionPoints, third);
        int[] starts = [0, second, third, fourth, Math.Max(rules.PeriodMaximum, fourth + 1)];

        var down = division < LadderState.LowestDivision;
        var up = division > LadderState.HighestDivision;
        string[] names = [down ? "Relegation" : "Starting", "Holding", "Strong", up ? "Promotion" : "Champion"];
        var stay = Text($"Stay in Division {division}");
        string[] moves =
        [
            down ? Text($"Down to Division {division + 1}") : stay,
            stay,
            stay,
            up ? Text($"Up to Division {division - 1}") : stay,
        ];

        return Enumerable.Range(0, LadderConfig.Tiers).Select(at =>
        {
            var reward = rules.Reward(division, at + 1);
            return new BoardTier(
                at + 1, names[at], starts[at], starts[at + 1], reward, $"{moves[at]}. {Pays(reward)}");
        }).ToList();
    }

    /// <summary>The skill rating a division starts at: 0 for the lowest, a hundred more for each above.</summary>
    public static int RatingNeeded(int division) => (LadderState.LowestDivision - division) * RatingPerDivision;

    /// <summary>
    /// The skill rating shown: where the division starts, plus 1 to 99 for the period's way to
    /// promotion.
    /// </summary>
    public static int Rating(LadderConfig rules, int division, int points)
    {
        var promotion = Math.Max(rules.PromotionPoints, 1);
        return RatingNeeded(division) + 1 + (Math.Clamp(points, 0, promotion) * (RatingPerDivision - 2) / promotion);
    }

    /// <summary>The game's name of a difficulty number (R-008: Rookie 0 to Superstar 4).</summary>
    public static string DifficultyName(int level) => Difficulties[level];

    private static string Pays(PeriodReward reward)
    {
        var coins = Text($"{reward.Coins} coins");
        return reward.Packs.Count switch
        {
            0 => coins,
            1 => $"{coins} + 1 pack",
            var packs => Text($"{coins} + {packs} packs"),
        };
    }

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
