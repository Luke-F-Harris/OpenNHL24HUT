using System.Security.Cryptography;
using Hut.Core.Packs;
using Hut.Core.Rivals;
using Hut.Core.Starter;

namespace Hut.Data;

/// <summary>What asking to count a match did. Only <see cref="Applied"/> changes anything.</summary>
public enum LadderApplicationKind
{
    /// <summary>The match is counted.</summary>
    Applied,

    /// <summary>It was counted before.</summary>
    AlreadyApplied,

    /// <summary>The club has no match of this number.</summary>
    NoSuchMatch,

    /// <summary>The match is unranked, or of another mode than Rivals.</summary>
    NotRivals,

    /// <summary>The match is stored with another result than the one given.</summary>
    OtherResult,
}

/// <param name="Standing">The standing afterwards.</param>
/// <param name="Closed">The periods this call ended, with their rewards, now paid; usually none.</param>
public sealed record LadderApplication(
    LadderApplicationKind Kind, LadderState Standing, IReadOnlyList<PeriodClose> Closed);

/// <summary>What the opponent generator needs of the ladder (REQ-041).</summary>
/// <param name="Bonus">Added to the player's strength for the opponent's target strength.</param>
public sealed record OpponentStanding(int Division, int Streak, double Bonus);

/// <summary>A match the ladder has counted.</summary>
public sealed record LadderMatch(long MatchId, int Period, LadderResult Result, int Points, DateTimeOffset At);

/// <summary>A period that has ended.</summary>
public sealed record SavedPeriod(PeriodClose Close, DateTimeOffset ClosedAt);

/// <summary>The stored ladder: the standing, the counted matches and the ended periods, oldest first.</summary>
public sealed record SavedLadder(
    LadderState State, IReadOnlyList<LadderMatch> Matches, IReadOnlyList<SavedPeriod> Periods)
{
    public static SavedLadder Empty { get; } = new(LadderState.Start, [], []);
}

/// <summary>
/// The local Rivals ladder of the saved club (T-152, ADR-0006, REQ-050): what the server calls.
/// </summary>
/// <param name="catalogPath">catalog.db, from which the cards of a reward pack are drawn.</param>
/// <param name="starter">The starter squad rules, whose rating formulas make the cards.</param>
/// <param name="seed">The seed of each reward pack's draw; a random one when not given.</param>
public sealed class RivalsLadder(
    ClubStore store,
    string catalogPath,
    LadderConfig rules,
    PackConfig packs,
    StarterSquadConfig starter,
    Func<int>? seed = null)
{
    private readonly Func<int> seed = seed ?? (() => RandomNumberGenerator.GetInt32(int.MaxValue));

    /// <summary>
    /// Counts a finished Rivals match on the ladder, exactly once: points, record and streak, and,
    /// if it was the period's last match, the move up or down and the period's coins and packs. All
    /// in one transaction. A second call for the same match changes nothing.
    /// <para>
    /// The match is the one <see cref="ClubStore.StartMatch"/> numbered, ranked and of the Rivals
    /// mode. If it is still open, this closes it with the result. It records no score and credits no
    /// coins of the single match: to keep those, call <see cref="ClubStore.RecordResult"/> first
    /// and then this with the same outcome. A match the store has already ended as abandoned
    /// (<see cref="ClubStore.EndOpenMatch"/>) is counted with <see cref="LadderResult.Abandoned"/>.
    /// Earlier ended Rivals matches that were never counted are counted first.
    /// </para>
    /// </summary>
    /// <exception cref="ClubStoreException">The club database failed; nothing changed.</exception>
    /// <exception cref="CatalogReadException">A reward pack could not be drawn; nothing changed.</exception>
    /// <exception cref="PackDrawException">As above: the catalog's players cannot fill the pack.</exception>
    public LadderApplication Apply(long matchId, LadderResult result) =>
        store.ApplyToLadder(matchId, result, rules, Draw);

    /// <summary>Where the club stands.</summary>
    /// <exception cref="ClubStoreException">The club database failed.</exception>
    public LadderState Standing() => store.LadderStanding();

    /// <summary>The division, the streak and the strength bonus of the next opponent.</summary>
    /// <exception cref="ClubStoreException">The club database failed.</exception>
    public OpponentStanding ForOpponent()
    {
        var standing = Standing();
        return new OpponentStanding(
            standing.Division, standing.Streak, rules.OpponentBonus(standing.Division, standing.Streak));
    }

    private IReadOnlyList<(int CatalogId, int Type)> Draw(int pack)
    {
        var definition = packs.Find(pack)
            ?? throw new ClubStoreException($"A Rivals reward names pack {pack}, which packs.definitions does not have.");
        return PackDraw.DrawCards(definition, packs, starter, CatalogReader.Open(catalogPath).Players(), seed())
            .Select(c => (c.Player.GameId, c.Type))
            .ToList();
    }
}
