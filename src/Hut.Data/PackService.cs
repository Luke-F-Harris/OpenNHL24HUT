using System.Security.Cryptography;
using Hut.Core.Packs;
using Hut.Core.Starter;

namespace Hut.Data;

/// <summary>
/// The packs of the club (design 3.5 and 3.10, REQ-021, 114): the store's list, buying for coins,
/// opening, the unopened packs, the inbox and the collection. The drawing rules are Hut.Core's
/// (<see cref="PackDraw"/>), the transactions <see cref="ClubStore"/>'s.
/// </summary>
/// <param name="rules">The starter squad rules, whose rating formulas make the cards.</param>
/// <param name="seed">The seed of each purchase's draw; a random one when not given.</param>
public sealed class PackService(
    ClubStore store, string catalogPath, PackConfig config, StarterSquadConfig rules, Func<int>? seed = null)
{
    private readonly Func<int> seed = seed ?? (() => RandomNumberGenerator.GetInt32(int.MaxValue));

    /// <summary>The packs the store sells, in the order they are listed.</summary>
    public IReadOnlyList<PackDefinition> Offered => config.Packs;

    /// <summary>
    /// Buys the pack of this number for its coin price: the cards are drawn and stored now, in one
    /// transaction with the coins.
    /// </summary>
    /// <exception cref="PackDrawException">The players cannot fill the pack; nothing changed.</exception>
    /// <exception cref="CatalogReadException">The catalog cannot be read; nothing changed.</exception>
    /// <exception cref="ClubStoreException">The club database failed; nothing changed.</exception>
    public PackPurchase Buy(long pack)
    {
        if (config.Find(pack) is not { RewardOnly: false } definition)
        {
            var club = store.Load();
            return new PackPurchase(PurchaseKind.UnknownPack, null, club?.Coins ?? 0, club?.UnopenedPacks.Count ?? 0);
        }

        return store.BuyTypedPack(
            definition.Id,
            definition.Price,
            () => PackDraw.DrawCards(definition, config, rules, CatalogReader.Open(catalogPath).Players(), seed())
                .Select(c => (c.Player.GameId, c.Type))
                .ToList());
    }

    /// <summary>Opens a bought pack, once: its stored cards go to the inbox. Nothing is drawn.</summary>
    /// <exception cref="ClubStoreException">The club database failed; nothing changed.</exception>
    public PackOpening Open(long ticket) => store.OpenPack(ticket);

    /// <summary>Opens a pick-one pack of this ticket with the cards kept (T-162); see <see cref="ClubStore.ConfirmPicks"/>.</summary>
    /// <exception cref="ClubStoreException">The club database failed; nothing changed.</exception>
    public PackOpening ConfirmPicks(long ticket, IReadOnlyList<long> picks, int allowed) =>
        store.ConfirmPicks(ticket, picks, allowed);

    /// <summary>The bought packs that are not opened, oldest first.</summary>
    public IReadOnlyList<SavedPack> Unopened() => store.Load()?.UnopenedPacks ?? [];

    /// <summary>The cards revealed and not yet sent to the collection.</summary>
    public IReadOnlyList<SavedCard> Inbox() => store.Load()?.Inbox ?? [];

    /// <summary>The cards of the collection.</summary>
    public IReadOnlyList<SavedCard> Collection() => store.Load()?.Collection ?? [];

    /// <summary>Sends cards to the collection, all or none.</summary>
    /// <exception cref="ClubStoreException">The club database failed; nothing changed.</exception>
    public CardMove SendToCollection(IReadOnlyList<long> cards) => store.SendToCollection(cards);
}
