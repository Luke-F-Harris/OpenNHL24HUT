using System.Security.Cryptography;
using Hut.Core.Milestones;
using Hut.Core.Packs;
using Hut.Core.Starter;

namespace Hut.Data;

/// <summary>
/// The milestones of the saved club (T-168, REQ-026): what the server calls to collect rewards.
/// The counting is done when a match is recorded (<see cref="ClubStore.RecordResult"/>).
/// </summary>
/// <param name="catalogPath">catalog.db, from which the cards of a reward pack are drawn.</param>
/// <param name="seed">The seed of each reward pack's draw; a random one when not given.</param>
public sealed class MilestoneService(
    ClubStore store,
    string catalogPath,
    MilestoneConfig milestones,
    PackConfig packs,
    StarterSquadConfig starter,
    Func<int>? seed = null)
{
    private readonly Func<int> seed = seed ?? (() => RandomNumberGenerator.GetInt32(int.MaxValue));

    /// <summary>
    /// Grants the rewards of the named milestones that are complete and not collected, each once, in
    /// one transaction (coins in the ledger, packs unopened). Other ids change nothing.
    /// </summary>
    /// <exception cref="ClubStoreException">The club database failed or a pack cannot be named; nothing changed.</exception>
    /// <exception cref="CatalogReadException">A reward pack could not be drawn; nothing changed.</exception>
    /// <exception cref="PackDrawException">As above: the catalog's players cannot fill the pack.</exception>
    public MilestoneCollection Collect(IEnumerable<int> ids) => store.CollectMilestones(ids, milestones, Draw);

    private IReadOnlyList<(int CatalogId, int Type)> Draw(int pack)
    {
        var definition = packs.Find(pack)
            ?? throw new ClubStoreException($"A milestone names pack {pack}, which packs.definitions does not have.");
        return PackDraw.DrawCards(definition, packs, starter, CatalogReader.Open(catalogPath).Players(), seed())
            .Select(c => (c.Player.GameId, c.Type))
            .ToList();
    }
}
