using Hut.Core.Starter;

namespace Hut.Core.Packs;

/// <summary>The players cannot fill a pack: a band of its odds holds too few of them.</summary>
public sealed class PackDrawException(string message) : Exception(message);

/// <summary>
/// Drawing a pack's cards (REQ-021). For each card a band is chosen by the odds' weights, then one
/// of the band's players, each as likely as the others. A pack holds no player twice. Which players
/// may be drawn: those the starter squad rules can make a card of, of the teams of
/// <see cref="PackConfig"/>. Pure rules, no input or output.
/// </summary>
public static class PackDraw
{
    /// <summary>
    /// The pack's players, in the order of its groups. The same seed with the same players, in any
    /// order, gives the same ones.
    /// </summary>
    /// <param name="rules">The starter squad rules, whose rating formulas make the cards.</param>
    /// <exception cref="PackDrawException">
    /// A band with a weight holds fewer players than the pack's cards that may come from it. This
    /// does not depend on the seed.
    /// </exception>
    public static IReadOnlyList<CatalogPlayer> Draw(
        PackDefinition pack, PackConfig config, StarterSquadConfig rules, IEnumerable<CatalogPlayer> players, int seed)
    {
        var pool = rules with
        {
            FirstTeam = config.FirstTeam,
            LastTeam = config.LastTeam,
            RequirePortrait = config.RequirePortrait,
            OverallMin = 0,
            OverallMax = StarterSquad.HighestRating,
        };
        var bands = players
            .GroupBy(p => p.GameId).Select(g => g.First())
            .Where(p => StarterSquad.IsEligible(p, pool))
            .OrderBy(p => p.GameId)
            .GroupBy(p => config.BandOf(p.Overall!.Value).Name)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var band in config.Bands.Select(b => b.Name))
        {
            var needed = pack.Cards.Where(g => g.Odds.Any(o => o.Band == band && o.Weight > 0)).Sum(g => g.Count);
            var held = bands.GetValueOrDefault(band)?.Count ?? 0;
            if (held < needed)
            {
                throw new PackDrawException(
                    $"Pack {pack.Id} may draw {needed} players of the band {band}, which holds {held} "
                    + "(config section packs, and the catalog).");
            }
        }

        var random = new SeededRandom(seed);
        var drawn = new List<CatalogPlayer>(pack.CardCount);
        foreach (var group in pack.Cards)
        {
            var total = group.Odds.Sum(o => o.Weight);
            for (var n = 0; n < group.Count; n++)
            {
                var at = random.Below(total);
                var band = group.Odds.First(o => (at -= o.Weight) < 0).Band;
                var left = bands[band];
                var pick = random.Below(left.Count);
                drawn.Add(left[pick]);
                left.RemoveAt(pick);
            }
        }

        return drawn;
    }
}
