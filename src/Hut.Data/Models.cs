namespace Hut.Data;

/// <summary>A card to save with a new club.</summary>
/// <param name="Id">The card's number in the club, above 0.</param>
/// <param name="CatalogId">The card's definition in the catalog (the player's game number in catalog.db).</param>
/// <param name="Source">Where the card came from, for example "starter_pack".</param>
public sealed record NewCard(long Id, int CatalogId, string Source);

/// <summary>A club to save: its cards and its lineup, with the coins it starts with.</summary>
/// <param name="Coins">The starting coins, 0 or more: saved as the first ledger row.</param>
/// <param name="Lineup">The card numbers of the lineup in slot order: slot 1 first.</param>
public sealed record NewClub(
    string Name, string Abbreviation, long Coins, IReadOnlyList<NewCard> Cards, IReadOnlyList<long> Lineup);

/// <summary>A saved card.</summary>
public sealed record SavedCard(long Id, int CatalogId, string Source);

/// <summary>One slot of the active lineup.</summary>
public sealed record LineupSlot(int Slot, long CardId);

/// <summary>The saved club.</summary>
/// <param name="Coins">The club's balance.</param>
/// <param name="LedgerSum">The sum of the ledger: equal to <paramref name="Coins"/> in a sound database.</param>
public sealed record SavedClub(
    string Name,
    string Abbreviation,
    long Coins,
    long LedgerSum,
    DateTimeOffset CreatedAt,
    IReadOnlyList<SavedCard> Cards,
    IReadOnlyList<LineupSlot> Lineup);

/// <summary>What a creation did.</summary>
/// <param name="BackupPath">The copy of the club it replaced; null when there was none.</param>
public sealed record CreateResult(string? BackupPath);
