namespace Hut.Data;

/// <summary>A card to save with a new club.</summary>
/// <param name="Id">The card's number in the club, above 0.</param>
/// <param name="CatalogId">The card's definition in the catalog (the player's game number in catalog.db).</param>
/// <param name="Source">Where the card came from, for example "starter_pack".</param>
public sealed record NewCard(long Id, int CatalogId, string Source);

/// <summary>A club to save: its cards and its first lineup, with the coins it starts with.</summary>
/// <param name="Coins">The starting coins, 0 or more: saved as the first ledger row.</param>
/// <param name="Lineup">The lineup's 75 positions (LineupShape of Hut.Core): a card number or 0.</param>
public sealed record NewClub(
    string Name, string Abbreviation, long Coins, IReadOnlyList<NewCard> Cards, IReadOnlyList<long> Lineup);

/// <summary>A saved card.</summary>
public sealed record SavedCard(long Id, int CatalogId, string Source);

/// <summary>
/// What the game saves with a lineup and the server keeps without knowing its meaning (design
/// 3.10): the strategy values (STGY), the Ability activations (ABTY) and the audio numbers (AUCT,
/// AUGH, AUTM), each as the bytes it was given; null when none was.
/// </summary>
public sealed record LineupValues(byte[]? Strategies, byte[]? Abilities, byte[]? AudioCity, byte[]? GoalHorn, byte[]? AudioTeam)
{
    public static LineupValues None { get; } = new(null, null, null, null, null);
}

/// <summary>A saved lineup.</summary>
/// <param name="Positions">Its 75 positions: a card number of the club, or 0 for an empty one.</param>
public sealed record SavedLineup(long Id, string Name, bool IsActive, IReadOnlyList<long> Positions, LineupValues Values);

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
    IReadOnlyList<SavedLineup> Lineups)
{
    /// <summary>The one active lineup.</summary>
    public SavedLineup ActiveLineup => Lineups.Single(l => l.IsActive);
}

/// <summary>The saved club as the server will see it, read without changing the file.</summary>
/// <param name="NeedsMigration">The file is of an earlier schema; the server moves it at its next start.</param>
public sealed record ClubPreview(SavedClub? Club, bool NeedsMigration);

/// <summary>What a creation did.</summary>
/// <param name="BackupPath">The copy of the club it replaced; null when there was none.</param>
public sealed record CreateResult(string? BackupPath);
