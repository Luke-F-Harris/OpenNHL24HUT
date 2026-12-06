namespace Hut.Core.Packs;

/// <summary>A band of overall ratings: from its lowest up to the next band's lowest.</summary>
/// <param name="QuickSell">The coins a card of the band is quick-sold for.</param>
public sealed record RatingBand(string Name, int OverallMin, int QuickSell);

/// <summary>How often a band comes out, against the other weights of the same cards.</summary>
public sealed record BandOdds(string Band, int Weight);

/// <summary>Some of a pack's cards and the odds each of them is drawn with.</summary>
public sealed record PackCards(int Count, IReadOnlyList<BandOdds> Odds);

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
/// A pack of the store. It has one price, in coins: there is no money or points price (REQ-114).
/// </summary>
/// <param name="Id">The pack's number, which the game names it by.</param>
/// <param name="Art">The name of the game's picture of the pack.</param>
/// <param name="Cards">What it holds, in the order the cards are drawn.</param>
public sealed record PackDefinition(
    int Id,
    string Name,
    string Description,
    string Art,
    PackSection Section,
    int Price,
    IReadOnlyList<PackCards> Cards)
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
    internal const int LargestPrice = 1_000_000_000;
    internal const int LargestQuickSell = 1_000_000;
    internal const int LargestWeight = 1_000_000;
    internal const int MostCards = 50;

    // The picture a run showed (R-038 section 3).
    private const string Picture = "card_pack_0_0";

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
        ]);

    /// <summary>The pack of this number, or null when there is none.</summary>
    public PackDefinition? Find(long id) => Packs.FirstOrDefault(p => p.Id == id);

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
