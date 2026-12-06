using Hut.Core.Packs;

namespace Hut.Data;

/// <summary>
/// Quick sell (design 3.5 and 3.10, REQ-022): a card's value is the configured one of the band its
/// player's overall rating falls in (config section packs).
/// </summary>
public sealed class QuickSellService(ClubStore store, string catalogPath, PackConfig config)
{
    /// <summary>The coins a card of this catalog player brings; null when the catalog gives no rating.</summary>
    /// <exception cref="CatalogReadException">The catalog cannot be read.</exception>
    public int? Value(int catalogId) =>
        CatalogReader.Open(catalogPath).Players([catalogId]) is [{ Overall: { } overall }]
            ? config.QuickSellValue(overall)
            : null;

    /// <summary>Sells cards, all or none, in one transaction.</summary>
    /// <exception cref="CatalogReadException">The catalog cannot be read; nothing changed.</exception>
    /// <exception cref="ClubStoreException">The club database failed; nothing changed.</exception>
    public CardSale Sell(IReadOnlyList<long> cards) => store.SellCards(cards, card => Value(card.CatalogId));
}
