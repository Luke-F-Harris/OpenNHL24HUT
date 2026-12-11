namespace Hut.Core.Packs;

/// <summary>A band of overall ratings: from its lowest up to the next band's lowest.</summary>
/// <param name="QuickSell">The coins a card of the band is quick-sold for.</param>
public sealed record RatingBand(string Name, int OverallMin, int QuickSell);

/// <summary>How often a band comes out, against the other weights of the same cards.</summary>
public sealed record BandOdds(string Band, int Weight);

/// <summary>
/// A card type of our own (T-159, R-060): a number the game keeps per card (PCTY, one byte), a
/// name the server sends for it, and the overall ratings a card of the type may have. The names
/// and ranges are made up; they stand for no real event, promotion or player data.
/// </summary>
/// <param name="Id">0 to 255; 0 is the ordinary card.</param>
/// <param name="Name">The name sent to the game (1 to 24 characters).</param>
public sealed record CardType(int Id, string Name, int OverallMin, int OverallMax)
{
    internal const int LongestName = 24;
    internal const int Base = 0;
}

/// <summary>
/// Some of a pack's cards and how each is drawn. With odds, a band is chosen by the weights first.
/// A type, or an own rating range, limits the players that may come out: the range is the
/// type's rating range cut by <paramref name="OverallMin"/> and <paramref name="OverallMax"/>, and
/// the cards are of the type. Without odds the cards come from any band within the range.
/// </summary>
/// <param name="TypeId">The card type of the cards drawn, or null for the ordinary card type 0.</param>
public sealed record PackCards(
    int Count,
    IReadOnlyList<BandOdds> Odds,
    int? TypeId = null,
    int? OverallMin = null,
    int? OverallMax = null)
{
    /// <summary>Whether the group limits the players by a type or a rating range.</summary>
    public bool IsRanged => TypeId is not null || OverallMin is not null || OverallMax is not null;
}

/// <summary>
/// The part of the store a pack stands in, by the game's number (FOLD, R-038 section 3). The game's
/// other numbers are the unopened packs and the points packs, which no definition names (REQ-114).
/// </summary>
public enum PackSection
{
    Essentials = 1,
    Special = 2,
}

/// <summary>
/// A pack where the player keeps only some of the cards shown (T-162, R-058: the game's choice
/// packs): all the pack's cards are offered in one round and <paramref name="Picks"/> of them are
/// kept; the others are dropped. The game's rounds of a choice pack (NRND above 1) are not built.
/// </summary>
/// <param name="Picks">How many of the offered cards are kept, 1 or more and fewer than the cards.</param>
public sealed record ChoiceRules(int Picks);

/// <summary>
/// A pack of the store. It has one price, in coins: there is no money or points price (REQ-114).
/// </summary>
/// <param name="Id">The pack's number, which the game names it by.</param>
/// <param name="Art">The name of the game's picture of the pack.</param>
/// <param name="Cards">What it holds, in the order the cards are drawn.</param>
/// <param name="Choice">Set for a pick-one pack (T-162): the cards are offered and only some kept.</param>
/// <param name="RewardOnly">
/// A reward pack (T-162): it is given, never sold. The store does not list it, a purchase of it is
/// refused, and its price is 0.
/// </param>
public sealed record PackDefinition(
    int Id,
    string Name,
    string Description,
    string Art,
    PackSection Section,
    int Price,
    IReadOnlyList<PackCards> Cards,
    ChoiceRules? Choice = null,
    bool RewardOnly = false)
{
    /// <summary>How many cards the pack holds.</summary>
    public int CardCount => Cards.Sum(c => c.Count);
}

/// <summary>
/// The packs and the quick-sell values (T-125; config section packs). Every value is a placeholder
/// of our own (owner, 2026-12-03): what EA's packs held and cost is unknown.
/// </summary>
/// <param name="FirstTeam">Lowest team number of a player a pack may hold (inclusive).</param>
/// <param name="LastTeam">Highest such team number (inclusive).</param>
/// <param name="RequirePortrait">Only players whose picture exists in the game files.</param>
/// <param name="Bands">The rating bands, lowest first; the first starts at 0, so every rating has one.</param>
/// <param name="Packs">The store's packs, in the order they are listed.</param>
public sealed record PackConfig(
    int FirstTeam,
    int LastTeam,
    bool RequirePortrait,
    IReadOnlyList<RatingBand> Bands,
    IReadOnlyList<PackDefinition> Packs)
{
    /// <summary>The card types (config section packs.card_types); the shipped ones if not set.</summary>
    public IReadOnlyList<CardType> CardTypes { get; init; } = DefaultCardTypes;

    internal const int LargestPrice = 1_000_000_000;
    internal const int LargestQuickSell = 1_000_000;
    internal const int LargestWeight = 1_000_000;
    internal const int MostCards = 50;

    // The picture a run showed (R-038 section 3).
    private const string Picture = "card_pack_0_0";

    /// <summary>Our own card types, ten of them (R-060); a test checks that the shipped config has the same.</summary>
    public static IReadOnlyList<CardType> DefaultCardTypes { get; } =
    [
        new(0, "Base", 0, 99),
        new(1, "Captain", 75, 99),
        new(2, "Weekly Star", 78, 99),
        new(3, "Winter Series", 74, 99),
        new(4, "Deadline Deal", 72, 99),
        new(5, "Rising Star", 60, 84),
        new(6, "Veteran", 70, 92),
        new(7, "Playmaker", 76, 99),
        new(8, "Iron Wall", 76, 99),
        new(9, "Legend", 90, 99),
    ];

    /// <summary>The same values as the shipped config file (a test checks that).</summary>
    public static PackConfig Default { get; } = new(
        0,
        31,
        true,
        [new("bronze", 0, 50), new("silver", 80, 100), new("gold", 85, 300), new("elite", 90, 1000)],
        [
            new(11, "Basic Pack", "3 players", Picture, PackSection.Essentials, 750,
                [new(3, Odds(700, 260, 35, 5))]),
            new(12, "Silver Pack", "5 players, one of at least silver", Picture, PackSection.Essentials, 2000,
                [new(4, Odds(400, 500, 90, 10)), new(1, Odds(0, 600, 350, 50))]),
            new(13, "Gold Pack", "5 players, one of at least gold", Picture, PackSection.Special, 7500,
                [new(4, Odds(0, 550, 380, 70)), new(1, Odds(0, 0, 850, 150))]),
            new(21, "Captain Pack", "4 players and a Captain card", Picture, PackSection.Special, 4000,
                [new(4, Odds(400, 500, 90, 10)), new(1, [], 1)]),
            new(22, "Weekly Star Pack", "3 players and a Weekly Star card", Picture, PackSection.Special, 3500,
                [new(3, Odds(700, 260, 35, 5)), new(1, [], 2)]),
            new(23, "Rising Star Pack", "2 Rising Star cards", Picture, PackSection.Special, 2500,
                [new(2, [], 5)]),
            new(24, "Legend Pack", "1 Legend card", Picture, PackSection.Special, 9000,
                [new(1, [], 9)]),
            new(31, "Player Pick Pack", "Pick 1 of 3 players", Picture, PackSection.Special, 0,
                [new(3, Odds(0, 400, 500, 100))], new ChoiceRules(1), true),
        ]);

    /// <summary>The pack of this number, or null when there is none.</summary>
    public PackDefinition? Find(long id) => Packs.FirstOrDefault(p => p.Id == id);

    /// <summary>The card type of this number, or null when there is none.</summary>
    public CardType? FindType(int id) => CardTypes.FirstOrDefault(t => t.Id == id);

    /// <summary>The band a rating falls in.</summary>
    public RatingBand BandOf(int overall) => Bands.LastOrDefault(b => b.OverallMin <= overall) ?? Bands[0];

    /// <summary>The coins a card of this overall rating is quick-sold for (REQ-022).</summary>
    public int QuickSellValue(int overall) => BandOf(overall).QuickSell;

    private static IReadOnlyList<BandOdds> Odds(int bronze, int silver, int gold, int elite) =>
        new (string Band, int Weight)[] { ("bronze", bronze), ("silver", silver), ("gold", gold), ("elite", elite) }
            .Where(o => o.Weight > 0)
            .Select(o => new BandOdds(o.Band, o.Weight))
            .ToList();
}
