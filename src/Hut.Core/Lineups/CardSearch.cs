namespace Hut.Core.Lineups;

/// <summary>A card of the club as a search sees it.</summary>
/// <param name="Definition">The card's definition number (the player's game number).</param>
/// <param name="Position">0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 goalie.</param>
public sealed record SearchableCard(long Id, long Definition, int Position, int Team, int Rating);

/// <summary>What a search asks for; a number below 0 asks for any, but for the position.</summary>
/// <param name="Category">The game's card category (AuctionType): 1 players, -1 any.</param>
/// <param name="Position">A position 0 to 5; -1 any, -2 the forwards, -3 the defensemen.</param>
/// <param name="Ignored">Cards to leave out.</param>
/// <param name="Start">The first result wanted, from 0.</param>
/// <param name="Count">The most results wanted.</param>
public sealed record CardQuery(
    long Category,
    long Position,
    long Definition,
    long Team,
    long LowestRating,
    long HighestRating,
    IReadOnlySet<long> Ignored,
    long Start,
    long Count);

/// <summary>One page of a search and the number of all its results.</summary>
public sealed record CardPage(IReadOnlyList<long> Cards, int Total);

/// <summary>
/// The search over the club's cards (REQ-012, R-037 section 2). Every card of the club is a player,
/// so another category finds nothing. The results stand in the order the cards are given. Pure
/// rules, no input or output.
/// </summary>
public static class CardSearch
{
    private const long Players = 1;

    // The position filter's values below 0 that the game sends (docs/protocol.md, T-121).
    private const long AnyPosition = -1;
    private const long Forwards = -2;
    private const long Defensemen = -3;

    public static CardPage Find(IReadOnlyList<SearchableCard> cards, CardQuery query)
    {
        var found = cards
            .Where(card => (query.Category < 0 || query.Category == Players)
                && PositionMatches(query.Position, card.Position)
                && Matches(query.Definition, card.Definition)
                && Matches(query.Team, card.Team)
                && (query.LowestRating < 0 || card.Rating >= query.LowestRating)
                && (query.HighestRating < 0 || card.Rating <= query.HighestRating)
                && !query.Ignored.Contains(card.Id))
            .Select(card => card.Id)
            .ToList();
        var start = (int)Math.Clamp(query.Start, 0, found.Count);
        var count = (int)Math.Clamp(query.Count, 0, found.Count - start);
        return new CardPage(found.GetRange(start, count), found.Count);
    }

    private static bool Matches(long wanted, long actual) => wanted < 0 || wanted == actual;

    private static bool PositionMatches(long wanted, int actual) => wanted switch
    {
        AnyPosition => true,
        Forwards => actual is >= 0 and <= 2,
        Defensemen => actual is 3 or 4,
        _ => wanted == actual,
    };
}
