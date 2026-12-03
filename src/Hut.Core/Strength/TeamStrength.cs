namespace Hut.Core.Strength;

/// <summary>
/// How much each place of the lineup counts towards the team's strength (design 3.7, REQ-040;
/// config\hut.jsonc, section strength.weights). A weight is that of each player of the line or
/// pair, or of the one goalie.
/// </summary>
/// <param name="ForwardLines">Forward lines 1 to 4.</param>
/// <param name="DefensePairs">Defense pairs 1 to 3.</param>
/// <param name="Goalies">The starting goalie, then the backup.</param>
public sealed record StrengthWeights(
    IReadOnlyList<double> ForwardLines,
    IReadOnlyList<double> DefensePairs,
    IReadOnlyList<double> Goalies)
{
    /// <summary>The defaults of design 3.7, and of the shipped config file (a test checks that).</summary>
    public static StrengthWeights Default { get; } = new([1.5, 1.2, 1.0, 0.8], [1.5, 1.1, 0.9], [3.0, 0.3]);
}

/// <summary>
/// The team's strength (design 3.7, REQ-040): the weighted mean of the overall ratings of the
/// lineup's cards. Pure rules, no input or output.
/// </summary>
public static class TeamStrength
{
    // Positions (R-009): 0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 goalie.
    private const int FirstDefense = 3;
    private const int Goalie = 5;

    /// <summary>
    /// The weighted mean; 0 when nothing in the lineup counts. The lineup is in slot order: the
    /// nth player of a position plays in line, pair or goalie place n, and players beyond the
    /// places of their position do not count.
    /// </summary>
    public static double Of(IEnumerable<(int Position, int Overall)> lineup, StrengthWeights weights)
    {
        var taken = new int[Goalie + 1];
        var sum = 0.0;
        var total = 0.0;
        foreach (var (position, overall) in lineup)
        {
            var places = position < FirstDefense ? weights.ForwardLines
                : position < Goalie ? weights.DefensePairs
                : weights.Goalies;
            var place = taken[position]++;
            if (place < places.Count)
            {
                sum += places[place] * overall;
                total += places[place];
            }
        }

        return total > 0 ? sum / total : 0;
    }

    /// <summary>The strength as a whole number, halves rounded up: the team's overall rating.</summary>
    public static int Overall(IEnumerable<(int Position, int Overall)> lineup, StrengthWeights weights) =>
        // The mean of equal values can fall a hair below a half in binary arithmetic.
        (int)Math.Round(Math.Round(Of(lineup, weights), 6), MidpointRounding.AwayFromZero);
}
