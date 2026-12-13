using Hut.Core.Matches;
using Hut.Core.Milestones;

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
public sealed record SavedCard(long Id, int CatalogId, string Source)
{
    public CardPile Pile { get; init; } = CardPile.Collection;

    /// <summary>The card type (config section packs.card_types); 0 is the ordinary card.</summary>
    public int CardType { get; init; }
}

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

/// <summary>The saved club. A card of an unopened pack is not among its cards (T-125).</summary>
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

    /// <summary>The cards in the inbox.</summary>
    public IReadOnlyList<SavedCard> Inbox => Cards.Where(c => c.Pile == CardPile.Inbox).ToList();

    /// <summary>The cards in the collection.</summary>
    public IReadOnlyList<SavedCard> Collection => Cards.Where(c => c.Pile == CardPile.Collection).ToList();

    /// <summary>The saved progress of the milestones a match has added to (T-170).</summary>
    public IReadOnlyList<SavedMilestone> Milestones { get; init; } = [];

    /// <summary>Every bought pack, opened or not, oldest first (T-125).</summary>
    public IReadOnlyList<SavedPack> Packs { get; init; } = [];

    /// <summary>The bought packs that are not opened.</summary>
    public IReadOnlyList<SavedPack> UnopenedPacks => Packs.Where(p => p.OpenedAt is null).ToList();

    /// <summary>The stored matches, oldest first (T-119).</summary>
    public IReadOnlyList<SavedMatch> Matches { get; init; } = [];

    /// <summary>The local Champions runs, oldest first (T-179).</summary>
    public IReadOnlyList<SavedChampionsRun> ChampionsRuns { get; init; } = [];

    /// <summary>The Rivals ladder (T-152).</summary>
    public SavedLadder Rivals { get; init; } = SavedLadder.Empty;
}

/// <summary>The saved club as the server will see it, read without changing the file.</summary>
/// <param name="NeedsMigration">The file is of an earlier schema; the server moves it at its next start.</param>
public sealed record ClubPreview(SavedClub? Club, bool NeedsMigration);

/// <summary>What a creation did.</summary>
/// <param name="BackupPath">The copy of the club it replaced; null when there was none.</param>
public sealed record CreateResult(string? BackupPath);

/// <summary>The opponent of a match, as it was listed when the match started.</summary>
/// <param name="Place">Its place in the list of opponents, from 1 (the game names it by this).</param>
/// <param name="UserId">The user number it was listed with.</param>
/// <param name="Players">Its players' catalog numbers.</param>
public sealed record MatchOpponent(
    int Place, long UserId, string Name, string Abbreviation, int Overall, IReadOnlyList<int> Players);

/// <summary>A match the game has registered as started (T-119).</summary>
/// <param name="Mode">The game's mode number.</param>
/// <param name="Ranked">The mode's kind at the start (REQ-031).</param>
/// <param name="Seed">The seed the opponent's players were chosen with (design 3.7).</param>
/// <param name="Difficulty">As the game sent it.</param>
/// <param name="PeriodLength">As the game sent it.</param>
/// <param name="Home">The club plays at home.</param>
public sealed record NewMatch(
    int Mode, bool Ranked, MatchOpponent Opponent, int Seed, long Difficulty, long PeriodLength, bool Home);

/// <summary>Where a stored match stands (design 3.6 and 3.10).</summary>
public enum MatchState
{
    /// <summary>Open: no result yet.</summary>
    Started,

    /// <summary>Its result is recorded.</summary>
    Finished,

    /// <summary>A ranked match left without a result: a loss with no reward (REQ-031).</summary>
    Abandoned,

    /// <summary>Reversed by the admin tool (REQ-023); nothing makes one yet.</summary>
    Voided,
}

/// <summary>A stored match.</summary>
/// <param name="FinishedAt">When the result was recorded or the match was abandoned; null while open.</param>
/// <param name="Score">The reported score; null without a result.</param>
/// <param name="Outcome">The outcome; an abandoned match is a loss; null while open.</param>
/// <param name="Reward">The coins it credited.</param>
public sealed record SavedMatch(
    long Id,
    NewMatch Started,
    MatchState State,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    MatchScore? Score,
    MatchOutcome? Outcome,
    long Reward);

/// <summary>What ending the open match without a result did (REQ-031).</summary>
/// <param name="Abandoned">
/// True: it was ranked and is now an abandoned loss; false: it was unranked and no result of it is
/// kept.
/// </param>
public sealed record EndedMatch(long Id, bool Abandoned);

/// <summary>A result the game reports (R-040 section 3).</summary>
/// <param name="Hash">Identifies the report's bytes, so that the same report is known again.</param>
/// <param name="OpponentPlace">The opponent's place the report names.</param>
public sealed record MatchResult(string Hash, long OpponentPlace, MatchScore Score);

/// <summary>What recording a result also adds to the milestones (T-166, REQ-026).</summary>
/// <param name="Config">The milestone list.</param>
/// <param name="Assists">The assists of the player's cards in the match; 0 when its report holds none.</param>
public sealed record MilestoneCounting(Hut.Core.Milestones.MilestoneConfig Config, int Assists = 0);

/// <summary>What recording a result did.</summary>
public enum RecordingKind
{
    /// <summary>The open match is finished and its reward credited.</summary>
    Recorded,

    /// <summary>This very report was recorded before: nothing changed.</summary>
    Repeated,

    /// <summary>No match is open: nothing changed.</summary>
    NoOpenMatch,

    /// <summary>The report names another opponent than the open match's: nothing changed.</summary>
    OtherOpponent,
}

/// <param name="Match">The match recorded now or before; else the open match, if any.</param>
public sealed record Recording(RecordingKind Kind, SavedMatch? Match);

/// <summary>One stored Champions run (T-179).</summary>
/// <param name="ClosedAt">When its last match was counted and it was paid; null while it is open.</param>
/// <param name="EndedBy">The match that was its last; null while it is open.</param>
/// <param name="Matches">The run's matches, oldest first; a null result is not counted yet.</param>
public sealed record SavedChampionsRun(
    Hut.Core.Champions.ChampionsRun Run,
    DateTimeOffset OpenedAt,
    DateTimeOffset? ClosedAt,
    long? EndedBy,
    IReadOnlyList<(long MatchId, string? Result)> Matches);
