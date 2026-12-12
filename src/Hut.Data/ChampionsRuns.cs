using System.Security.Cryptography;
using Hut.Core.Champions;
using Hut.Core.Packs;
using Hut.Core.Rivals;
using Hut.Core.Starter;

namespace Hut.Data;

/// <summary>What asking to add a match to the open run did.</summary>
public enum ChampionsEntry
{
    /// <summary>The match is one of the run's, now or from before.</summary>
    Entered,

    /// <summary>No run is open.</summary>
    NoRun,

    /// <summary>It is not the open match, or that one is unranked.</summary>
    NotThisMatch,
}

/// <summary>What asking to count a match did. Only <see cref="Applied"/> changes anything.</summary>
public enum ChampionsApplicationKind
{
    /// <summary>The match is counted.</summary>
    Applied,

    /// <summary>It was counted before.</summary>
    AlreadyApplied,

    /// <summary>The club has no match of this number.</summary>
    NoSuchMatch,

    /// <summary>The match is none of a run's, or was voided.</summary>
    NotChampions,

    /// <summary>The match is stored with another result than the one given.</summary>
    OtherResult,
}

/// <summary>Where the club stands in Champions.</summary>
/// <param name="Open">The run being played, or null.</param>
/// <param name="QualifyingWins">The wins towards the next run; 0 while a run is open.</param>
/// <param name="Ended">The runs that are over, oldest first; each has been paid.</param>
public sealed record ChampionsStanding(
    ChampionsRun? Open, int QualifyingWins, IReadOnlyList<ChampionsRun> Ended);

/// <param name="Standing">The standing afterwards.</param>
/// <param name="Closed">The runs this call ended, their rewards now paid; usually none.</param>
public sealed record ChampionsApplication(
    ChampionsApplicationKind Kind, ChampionsStanding Standing, IReadOnlyList<ChampionsRun> Closed);

/// <summary>
/// The local Champions runs of the saved club (T-176, ADR-0012, REQ-051): what the server calls.
/// Every call first brings the stored runs up to date, in its own transaction: ended matches of a run
/// that were never counted (the server stopped in between, or a match was quit) are counted, a run
/// whose last match that was is paid, and a run that the stored wins have earned is opened.
/// </summary>
/// <param name="catalogPath">catalog.db, from which the cards of a reward pack are drawn.</param>
/// <param name="seed">The seed of each reward pack's draw; a random one when not given.</param>
public sealed class ChampionsRuns(
    ClubStore store,
    string catalogPath,
    ChampionsConfig rules,
    PackConfig packs,
    StarterSquadConfig starter,
    Func<int>? seed = null)
{
    private readonly Func<int> seed = seed ?? (() => RandomNumberGenerator.GetInt32(int.MaxValue));

    /// <summary>Where the club stands.</summary>
    /// <exception cref="ClubStoreException">The club database failed; nothing changed.</exception>
    /// <exception cref="CatalogReadException">A reward pack could not be drawn; nothing changed.</exception>
    /// <exception cref="PackDrawException">As above: the catalog's players cannot fill the pack.</exception>
    public ChampionsStanding Standing() => store.ChampionsStanding(rules, Draw);

    /// <summary>
    /// Makes the open, ranked match one of the open run's. To be called when a Champions match
    /// starts: only such a match counts on a run, and it counts for nothing else.
    /// </summary>
    /// <exception cref="ClubStoreException">As <see cref="Standing"/>.</exception>
    public ChampionsEntry Enter(long matchId) => store.EnterChampions(matchId, rules, Draw);

    /// <summary>
    /// Counts a finished match of a run, exactly once, and if it was the run's last one pays the
    /// run's coins and packs, all in one transaction. A second call for the same match changes
    /// nothing. An open match is closed with the result; it records no score and credits no coins
    /// of the single match (call <see cref="ClubStore.RecordResult"/> first for those).
    /// </summary>
    /// <exception cref="ClubStoreException">As <see cref="Standing"/>.</exception>
    public ChampionsApplication Apply(long matchId, LadderResult result) =>
        store.ApplyToChampions(matchId, result, rules, Draw);

    /// <summary>The strength bonus of the next opponent (REQ-041).</summary>
    /// <exception cref="ClubStoreException">As <see cref="Standing"/>.</exception>
    public double OpponentBonus() => rules.OpponentBonusAfter(Standing().Open?.Wins ?? 0);

    private IReadOnlyList<(int CatalogId, int Type)> Draw(int pack)
    {
        var definition = packs.Find(pack)
            ?? throw new ClubStoreException($"A Champions reward names pack {pack}, which packs.definitions does not have.");
        return PackDraw.DrawCards(definition, packs, starter, CatalogReader.Open(catalogPath).Players(), seed())
            .Select(c => (c.Player.GameId, c.Type))
            .ToList();
    }
}
