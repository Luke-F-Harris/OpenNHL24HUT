namespace Hut.Core.Starter;

/// <summary>
/// A player of the catalog, as the rules need him. T-100 fills it from catalog.db: the columns of
/// player, and the player_attribute rows as a name and value map.
/// </summary>
/// <param name="Position">0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 goalie (R-009).</param>
/// <param name="Team">The roster's team number; -1 means none.</param>
/// <param name="Overall">Null when the player has no rating record.</param>
public sealed record CatalogPlayer(
    int GameId,
    int ArtId,
    string FirstName,
    string LastName,
    int Position,
    int Team,
    int? Overall,
    bool HasPortrait,
    IReadOnlyDictionary<string, int> Attributes);

/// <summary>One card of the starter club.</summary>
/// <param name="Ratings">The five card ratings, 0 to 99: skating, shooting, hands, checking, defense.</param>
/// <param name="InPack">Whether the starter pack shows this card.</param>
public sealed record StarterCard(CatalogPlayer Player, IReadOnlyList<int> Ratings, bool InPack);

/// <summary>The pool holds too few eligible players for a position.</summary>
public sealed class StarterSquadException(string message) : Exception(message);

/// <summary>
/// The starter club (design 3.5): 20 cards, 12 forwards (4 C, 4 LW, 4 RW), 6 defense (3 LD, 3 RD),
/// 2 goalies, and exactly 10 of them in the starter pack (2 C, 2 LW, 2 RW, 2 LD, 1 RD, 1 G).
/// Pure rules, no input or output.
/// </summary>
public sealed class StarterSquad
{
    public const int Size = 20;
    public const int PackSize = 10;
    public const int HighestRating = 99;

    private static readonly string[] PositionNames = ["C", "LW", "RW", "LD", "RD", "G"];

    // Per position (0 C ... 5 G): how many in the squad, how many of those in the pack.
    private static readonly int[] InSquad = [4, 4, 4, 3, 3, 2];
    private static readonly int[] InPack = [2, 2, 2, 2, 1, 1];

    private StarterSquad(IReadOnlyList<StarterCard> cards) => Cards = cards;

    /// <summary>The 20 cards, by position (C, LW, RW, LD, RD, G), the pack's cards first within one.</summary>
    public IReadOnlyList<StarterCard> Cards { get; }

    public IEnumerable<StarterCard> Pack => Cards.Where(c => c.InPack);

    /// <summary>True when the player may be chosen under these settings.</summary>
    public static bool IsEligible(CatalogPlayer player, StarterSquadConfig config) =>
        player.Position is >= 0 and <= 5
        && player.Team >= config.FirstTeam && player.Team <= config.LastTeam
        && (player.HasPortrait || !config.RequirePortrait)
        && player.Overall is { } overall && overall >= config.OverallMin && overall <= config.OverallMax
        && !string.IsNullOrWhiteSpace(player.LastName)
        && FormulaFor(player, config).Attributes.All(player.Attributes.ContainsKey);

    /// <summary>The five card ratings of an eligible player, each 0 to 99.</summary>
    public static IReadOnlyList<int> Ratings(CatalogPlayer player, StarterSquadConfig config) =>
        FormulaFor(player, config).Ratings.Select(parts =>
        {
            var weights = parts.Sum(p => p.Weight);
            var average = parts.Sum(p => p.Weight * player.Attributes[p.Attribute]) / weights;
            return Math.Clamp((int)Math.Round(average, MidpointRounding.AwayFromZero), 0, HighestRating);
        }).ToList();

    /// <summary>Chooses the squad. The order of the input does not matter.</summary>
    /// <exception cref="StarterSquadException">A position has too few eligible players.</exception>
    public static StarterSquad Choose(IEnumerable<CatalogPlayer> players, StarterSquadConfig config)
    {
        var eligible = players
            .GroupBy(p => p.GameId).Select(g => g.First())
            .Where(p => IsEligible(p, config))
            .OrderBy(p => p.GameId)
            .ToList();

        var missing = Enumerable.Range(0, PositionNames.Length)
            .Select(position => (position, have: eligible.Count(p => p.Position == position)))
            .Where(x => x.have < InSquad[x.position])
            .Select(x => $"{PositionNames[x.position]}: {x.have} of {InSquad[x.position]}")
            .ToList();
        if (missing.Count > 0)
        {
            throw new StarterSquadException(
                $"Too few eligible players for a starter squad ({string.Join(", ", missing)}); " +
                $"{eligible.Count} players pass the starter_club settings (teams {config.FirstTeam} to " +
                $"{config.LastTeam}, overall {config.OverallMin} to {config.OverallMax}).");
        }

        var random = new SplitMix(unchecked((ulong)config.Seed));
        var cards = new List<StarterCard>(Size);
        for (var position = 0; position < PositionNames.Length; position++)
        {
            var pool = eligible.Where(p => p.Position == position).ToList();
            for (var i = pool.Count - 1; i > 0; i--)
            {
                var j = (int)random.Below((ulong)(i + 1));
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            cards.AddRange(pool.Take(InSquad[position])
                .Select((p, at) => new StarterCard(p, Ratings(p, config), at < InPack[position])));
        }

        return new StarterSquad(cards);
    }

    private static RatingFormula FormulaFor(CatalogPlayer player, StarterSquadConfig config) =>
        player.Position == 5 ? config.GoalieRatings : config.SkaterRatings;

    // A small generator of our own, so a seed gives the same squad on every machine and .NET version.
    private sealed class SplitMix(ulong state)
    {
        public ulong Next()
        {
            unchecked
            {
                var z = state += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        public ulong Below(ulong bound) => Next() % bound;
    }
}
