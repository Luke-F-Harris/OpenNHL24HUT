using Hut.Core.Config;
using Hut.Core.Opponents;
using Hut.Core.Starter;
using Hut.Core.Strength;
using Hut.Data;

namespace Hut.Server;

/// <summary>
/// The CPU opponents of the Rivals setups of this server run (T-150, REQ-041, 050): a new one for
/// each setup, near the strength of the saved club's active lineup. The setup names it by a user
/// number of our own, with which the game then asks its squad (707) and rivals info (4114).
/// </summary>
/// <param name="config">The Blaze settings: the clubs' local list, the band and the first user number.</param>
/// <param name="newSeed">Gives the seed of each opponent; a random one if null.</param>
/// <param name="targetBonus">
/// What the division and win streak add to the opponent's target strength (ADR-0006, the ladder's
/// bonus); nothing if null.
/// </param>
/// <param name="championsBonus">
/// The same for a Champions setup (ADR-0012: the bonus of the run's wins); nothing if null. A
/// Champions opponent's target has no band around it.
/// </param>
public sealed class RivalsOpponents(
    BlazeConfig config,
    StarterSquadConfig starter,
    StrengthWeights weights,
    string? catalogPath,
    ClubStore? store,
    Func<int>? newSeed = null,
    Func<double>? targetBonus = null,
    Func<double>? championsBonus = null)
{
    // The user numbers go round after this many, so that they stay in the game's 32 bits.
    private const int Numbers = 100_000;

    private readonly Lock gate = new();
    private readonly Dictionary<long, Opponent> made = [];

    /// <summary>
    /// A new opponent for the setup group of that number; null without a club or a catalog.
    /// </summary>
    /// <exception cref="StarterSquadException">The catalog has too few players for a team.</exception>
    public Opponent? Make(long group, bool champions = false)
    {
        if (catalogPath is null || store?.Load() is not { } club)
        {
            return null;
        }

        var catalog = CatalogReader.Open(catalogPath);
        var overall = catalog.Players(club.Cards.Select(c => c.CatalogId))
            .Where(p => p.Overall is not null)
            .ToDictionary(p => p.GameId, p => p.Overall!.Value);
        var rating = club.Cards
            .Where(c => overall.ContainsKey(c.CatalogId))
            .ToDictionary(c => c.Id, c => overall[c.CatalogId]);
        var strength = TeamStrength.OfLineup(
            club.ActiveLineup.Positions.Select(card => rating.TryGetValue(card, out var r) ? r : (int?)null).ToList(),
            weights);
        var opponent = MatchedOpponent.Generate(
            catalog.Players(),
            starter,
            config.SquadBattles.Opponents,
            weights,
            strength,
            champions ? 0 : config.Rivals.OpponentBand,
            (champions ? championsBonus : targetBonus)?.Invoke() ?? 0,
            newSeed?.Invoke() ?? Random.Shared.Next(),
            config.Rivals.FirstOpponentUserId + (group % Numbers),
            config.SquadBattles.FirstPoolId);
        lock (gate)
        {
            made[opponent.UserId] = opponent;
        }

        return opponent;
    }

    /// <summary>The opponent of that user number; null if none was made.</summary>
    public Opponent? Find(long userId)
    {
        lock (gate)
        {
            return made.GetValueOrDefault(userId);
        }
    }

    /// <summary>The place of an opponent's cards among the card numbers, so that no two share one.</summary>
    public long CardSlot(Opponent opponent) => opponent.UserId - config.Rivals.FirstOpponentUserId;
}
