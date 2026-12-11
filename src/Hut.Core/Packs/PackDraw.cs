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
    /// A band with a weight holds fewer players than the pack's cards that may come from it, or a
    /// type or rating range holds too few. This does not depend on the seed.
    /// </exception>
    public static IReadOnlyList<CatalogPlayer> Draw(
        PackDefinition pack, PackConfig config, StarterSquadConfig rules, IEnumerable<CatalogPlayer> players, int seed) =>
        DrawCards(pack, config, rules, players, seed).Select(c => c.Player).ToList();

    /// <summary>As <see cref="Draw"/>, with the card type each card is drawn as (0 for an ordinary card).</summary>
    public static IReadOnlyList<DrawnCard> DrawCards(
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
        var eligible = players
            .GroupBy(p => p.GameId).Select(g => g.First())
            .Where(p => StarterSquad.IsEligible(p, pool))
            .OrderBy(p => p.GameId)
            .ToList();
        var bands = eligible
            .GroupBy(p => config.BandOf(p.Overall!.Value).Name)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var band in config.Bands.Select(b => b.Name))
        {
            var needed = pack.Cards
                .Where(g => !g.IsRanged && g.Odds.Any(o => o.Band == band && o.Weight > 0)).Sum(g => g.Count);
            var held = bands.GetValueOrDefault(band)?.Count ?? 0;
            if (held < needed)
            {
                throw new PackDrawException(
                    $"Pack {pack.Id} may draw {needed} players of the band {band}, which holds {held} "
                    + "(config section packs, and the catalog).");
            }
        }

        var ranges = pack.Cards.Select(g => Range(pack, config, g)).ToList();
        foreach (var (group, range) in pack.Cards.Zip(ranges).Where(x => x.First.IsRanged))
        {
            var sources = group.Odds.Any(o => o.Weight > 0)
                ? group.Odds.Where(o => o.Weight > 0).Select(o => (o.Band, List: bands.GetValueOrDefault(o.Band) ?? []))
                : [("all", eligible)];
            foreach (var (name, list) in sources)
            {
                var held = list.Count(p => InRange(p, range));
                if (held < group.Count)
                {
                    throw new PackDrawException(
                        $"Pack {pack.Id} may draw {group.Count} players of {name} with a rating from {range.Min} to "
                        + $"{range.Max}, which holds {held} (config section packs, and the catalog).");
                }
            }
        }

        var random = new SeededRandom(seed);
        var drawn = new List<DrawnCard>(pack.CardCount);
        var taken = new HashSet<int>();
        foreach (var (group, range) in pack.Cards.Zip(ranges))
        {
            var weighted = group.Odds.Any(o => o.Weight > 0);
            var total = group.Odds.Sum(o => o.Weight);
            for (var n = 0; n < group.Count; n++)
            {
                var source = eligible;
                if (weighted)
                {
                    var at = random.Below(total);
                    source = bands[group.Odds.First(o => (at -= o.Weight) < 0).Band];
                }

                var left = source.Where(p => !taken.Contains(p.GameId) && (!group.IsRanged || InRange(p, range))).ToList();
                if (left.Count == 0)
                {
                    throw new PackDrawException($"Pack {pack.Id} has no player left for one of its cards.");
                }

                var pick = left[random.Below(left.Count)];
                taken.Add(pick.GameId);
                drawn.Add(new DrawnCard(pick, group.TypeId ?? CardType.Base));
            }
        }

        return drawn;
    }

    // The ratings a group's cards may have: its type's range cut by its own.
    private static (int Min, int Max) Range(PackDefinition pack, PackConfig config, PackCards group)
    {
        var min = 0;
        var max = StarterSquad.HighestRating;
        if (group.TypeId is { } id)
        {
            var type = config.FindType(id)
                ?? throw new PackDrawException($"Pack {pack.Id} names the card type {id}, which is not defined.");
            min = type.OverallMin;
            max = type.OverallMax;
        }

        return (Math.Max(min, group.OverallMin ?? 0), Math.Min(max, group.OverallMax ?? StarterSquad.HighestRating));
    }

    private static bool InRange(CatalogPlayer player, (int Min, int Max) range) =>
        player.Overall!.Value >= range.Min && player.Overall.Value <= range.Max;
}

/// <summary>A card drawn for a pack: its player and its card type number.</summary>
public sealed record DrawnCard(CatalogPlayer Player, int Type);
