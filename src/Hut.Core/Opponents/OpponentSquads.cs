using Hut.Core.Config;
using Hut.Core.Starter;
using Hut.Core.Strength;

namespace Hut.Core.Opponents;

/// <summary>A generated opponent team.</summary>
/// <param name="UserId">The user number it is listed with; the game asks its squad with it.</param>
/// <param name="PoolId">Its pool number, which the game sends as the squad's number.</param>
/// <param name="Club">Its name, abbreviation, logo and difficulty, from the local list.</param>
/// <param name="Cards">Its players in lineup slot order: by position, the first of one in the first line.</param>
/// <param name="Overall">The team's strength (design 3.7) as a whole number.</param>
public sealed record Opponent(
    long UserId, int PoolId, SquadBattlesClubConfig Club, IReadOnlyList<StarterCard> Cards, int Overall)
{
    /// <summary>The seed its players were chosen with (design 3.7: kept with a match).</summary>
    public int Seed { get; init; }
}

/// <summary>
/// The Squad Battles opponents (T-113, design 3.7): clubs drawn from the local list, each with a
/// team of the shape of a starter squad, chosen from the catalog by the starter squad rules with a
/// seed of its own and the opponents' rating range. The strength matching of Milestone 6 (a target
/// near the player's strength, chemistry, repair) is not applied. Pure rules, no input or output.
/// </summary>
public static class OpponentSquads
{
    /// <summary>
    /// The listed opponents, in list order. The same players, settings and weights give the same
    /// teams; the order of the players does not matter.
    /// </summary>
    /// <exception cref="StarterSquadException">A position has too few eligible players.</exception>
    public static IReadOnlyList<Opponent> Generate(
        IReadOnlyList<CatalogPlayer> players,
        StarterSquadConfig starter,
        SquadBattlesConfig battles,
        StrengthWeights weights)
    {
        var season = unchecked((battles.OpponentSeed * 1000003) + battles.SeasonId);
        var clubs = battles.Opponents.ToList();
        new SeededRandom(season).Shuffle(clubs);

        return clubs.Take(battles.OpponentCount).Select((club, at) =>
        {
            var rules = starter with
            {
                Seed = unchecked((season * 1009) + at + 1),
                OverallMin = battles.OpponentOverallMin,
                OverallMax = battles.OpponentOverallMax,
            };
            var cards = StarterSquad.Choose(players, rules).Cards;
            var overall = TeamStrength.Overall(cards.Select(c => (c.Player.Position, c.Player.Overall!.Value)), weights);
            return new Opponent(battles.FirstOpponentUserId + at, battles.FirstPoolId + at, club, cards, overall)
            {
                Seed = rules.Seed,
            };
        }).ToList();
    }
}
