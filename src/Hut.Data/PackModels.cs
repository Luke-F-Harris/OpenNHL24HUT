namespace Hut.Data;

/// <summary>Where a card of the club is (design 3.10).</summary>
public enum CardPile
{
    /// <summary>Revealed from a pack and not yet dealt with (the game's item inbox).</summary>
    Inbox,

    /// <summary>In the club's collection.</summary>
    Collection,
}

/// <summary>
/// A card drawn for a pack: its number in the club, its player's catalog number and its card type
/// (0, the ordinary card, for a pack stored before T-159).
/// </summary>
public sealed record PackCard(long Id, int CatalogId, int Type = 0);

/// <summary>A bought pack.</summary>
/// <param name="Ticket">The number it is opened by (the game's ENT, R-038); above 0, never given twice.</param>
/// <param name="Definition">The number of the pack definition it was bought as.</param>
/// <param name="OpenedAt">Null until it is opened.</param>
/// <param name="Cards">Its cards as drawn at the purchase.</param>
public sealed record SavedPack(
    long Ticket, int Definition, DateTimeOffset BoughtAt, DateTimeOffset? OpenedAt, IReadOnlyList<PackCard> Cards);

/// <summary>One change of the coins.</summary>
public sealed record LedgerEntry(DateTimeOffset At, string Kind, long CoinsDelta, string? RefType, long? RefId);

public enum PurchaseKind
{
    Bought,
    UnknownPack,
    NotEnoughCoins,
    NoClub,
}

/// <summary>What a purchase did.</summary>
/// <param name="Pack">The bought, unopened pack; null when nothing was bought.</param>
/// <param name="Coins">The club's coins afterwards.</param>
/// <param name="Unopened">The club's unopened packs afterwards.</param>
public sealed record PackPurchase(PurchaseKind Kind, SavedPack? Pack, long Coins, int Unopened);

public enum OpeningKind
{
    Opened,
    UnknownTicket,
    AlreadyOpened,

    /// <summary>A pick is not one of the pack's cards, or there are not exactly as many as the pack allows.</summary>
    BadPicks,
}

/// <summary>What an opening did.</summary>
/// <param name="Pack">The pack, whose cards are now in the inbox; null when nothing was opened.</param>
/// <param name="Coins">The club's coins, which an opening does not change.</param>
/// <param name="Unopened">The club's unopened packs afterwards.</param>
public sealed record PackOpening(OpeningKind Kind, SavedPack? Pack, long Coins, int Unopened);

/// <summary>Why a move or a quick sell was refused.</summary>
public enum CardRefusal
{
    None,

    /// <summary>The club owns no card of this number.</summary>
    UnknownCard,

    /// <summary>The card is in a pack that is not opened.</summary>
    UnopenedCard,

    /// <summary>A lineup of the club uses the card.</summary>
    InLineup,

    /// <summary>The card has no quick-sell value: the catalog does not give its player's rating.</summary>
    NoValue,
}

/// <summary>What sending cards to the collection did: all of them, or nothing.</summary>
/// <param name="Card">The card that was refused; 0 without a refusal.</param>
/// <param name="Inbox">The number of cards in the inbox afterwards.</param>
public sealed record CardMove(CardRefusal Refusal, long Card, int Inbox);

/// <summary>What a quick sell did: all of the cards, or nothing.</summary>
/// <param name="Card">The card that was refused; 0 without a refusal.</param>
/// <param name="Removed">The cards sold.</param>
/// <param name="Credited">The coins they brought.</param>
/// <param name="Coins">The club's coins afterwards.</param>
/// <param name="Inbox">The number of cards in the inbox afterwards.</param>
public sealed record CardSale(
    CardRefusal Refusal, long Card, IReadOnlyList<long> Removed, long Credited, long Coins, int Inbox);
