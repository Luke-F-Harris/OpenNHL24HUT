using Hut.Core.Config;
using Hut.Core.Starter;
using Hut.Core.Strength;

namespace Hut.Core.Opponents;

/// <summary>
/// One opponent near the player's strength (T-150, design 3.7, REQ-041, 042): the target is the
/// player's strength, moved by a random amount within the band and by the bonus; the team is chosen
/// around it by the starter squad rules, and single players are then swapped up or down until the
/// team's strength is within 1.0 of the target or no swap brings it nearer. The better players of a
/// position stand in the earlier lines. The chemistry pass of design 3.7 is not applied: the rules
/// are unknown. Pure rules, no input or output.
/// </summary>
public static class MatchedOpponent
{
    // Design 3.7 step 5.
    private const double CloseEnough = 1.0;

    // The ratings around the target the first choice is made from; widened until a team can be made.
    private const int Window = 3;

    // The random amount within the band is drawn in this many steps to each side.
    private const int BandSteps = 1000;

    /// <summary>The same values and seed give the same team; the order of the players does not matter.</summary>
    /// <param name="players">The catalog's players.</param>
    /// <param name="starter">Which players may be chosen (teams, portrait, ratings); its own rating range is not used.</param>
    /// <param name="clubs">The local list the name and logo come from; not empty.</param>
    /// <param name="playerStrength">The strength of the player's lineup (REQ-040).</param>
    /// <param name="band">How far the target may be from that strength, either way.</param>
    /// <param name="bonus">What the division and win streak add to the target (ADR-0006).</param>
    /// <exception cref="StarterSquadException">A position has too few eligible players.</exception>
    public static Opponent Generate(
        IReadOnlyList<CatalogPlayer> players,
        StarterSquadConfig starter,
        IReadOnlyList<SquadBattlesClubConfig> clubs,
        StrengthWeights weights,
        double playerStrength,
        double band,
        double bonus,
        int seed,
        long userId,
        int poolId)
    {
        var random = new SeededRandom(seed);
        var club = clubs[random.Below(clubs.Count)];
        var offset = (random.Below((2 * BandSteps) + 1) - BandSteps) / (double)BandSteps * band;
        var target = Math.Clamp(playerStrength + offset + bonus, 0, StarterSquad.HighestRating);

        var any = starter with { Seed = seed, OverallMin = 0, OverallMax = StarterSquad.HighestRating };
        var cards = Ordered(Around(players, any, (int)Math.Round(target)));
        var pool = players
            .GroupBy(p => p.GameId).Select(g => g.First())
            .Where(p => StarterSquad.IsEligible(p, any))
            .OrderBy(p => p.GameId)
            .ToList();
        random.Shuffle(pool);
        while (Math.Abs(Strength(cards, weights) - target) > CloseEnough
            && Swapped(cards, pool, any, weights, target) is { } nearer)
        {
            cards = nearer;
        }

        var overall = TeamStrength.Overall(cards.Select(c => (c.Player.Position, c.Player.Overall!.Value)), weights);
        return new Opponent(userId, poolId, club, cards, overall) { Seed = seed };
    }

    // A team of players near that rating.
    private static IReadOnlyList<StarterCard> Around(
        IReadOnlyList<CatalogPlayer> players, StarterSquadConfig rules, int rating)
    {
        for (var width = Window; ; width += Window)
        {
            var lowest = Math.Max(0, rating - width);
            var highest = Math.Min(StarterSquad.HighestRating, rating + width);
            try
            {
                return StarterSquad.Choose(players, rules with { OverallMin = lowest, OverallMax = highest }).Cards;
            }
            catch (StarterSquadException) when (lowest > 0 || highest < StarterSquad.HighestRating)
            {
                // Too few players of a position this near: look further.
            }
        }
    }

    // The team with one player replaced by a better (or weaker) one of his position, the smallest
    // step first, such that the strength gets nearer to the target; null if no replacement does.
    private static List<StarterCard>? Swapped(
        List<StarterCard> cards, List<CatalogPlayer> pool, StarterSquadConfig rules, StrengthWeights weights, double target)
    {
        var strength = Strength(cards, weights);
        var direction = strength < target ? 1 : -1;
        var used = cards.Select(c => c.Player.GameId).ToHashSet();
        foreach (var card in cards.OrderBy(c => direction * c.Player.Overall!.Value))
        {
            var from = card.Player.Overall!.Value;
            var replacement = pool
                .Where(p => p.Position == card.Player.Position && !used.Contains(p.GameId)
                    && direction * (p.Overall!.Value - from) > 0)
                .MinBy(p => direction * (p.Overall!.Value - from));
            if (replacement is null)
            {
                continue;
            }

            var changed = Ordered(cards.Select(c =>
                c == card ? new StarterCard(replacement, StarterSquad.Ratings(replacement, rules), false) : c));
            if (Math.Abs(Strength(changed, weights) - target) < Math.Abs(strength - target))
            {
                return changed;
            }
        }

        return null;
    }

    // By position, the best of a position first: the first of a position plays in the first line.
    private static List<StarterCard> Ordered(IEnumerable<StarterCard> cards) => cards
        .OrderBy(c => c.Player.Position)
        .ThenByDescending(c => c.Player.Overall)
        .Select(c => c with { InPack = false })
        .ToList();

    private static double Strength(IEnumerable<StarterCard> cards, StrengthWeights weights) =>
        TeamStrength.Of(cards.Select(c => (c.Player.Position, c.Player.Overall!.Value)), weights);
}
