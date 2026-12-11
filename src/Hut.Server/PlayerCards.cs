using Hut.Blaze;

namespace Hut.Server;

/// <summary>
/// A player of the saved club as the CardData message (R-029 section 3). Only fields R-029 names
/// are written. That the picture, game and asset numbers are the roster's is inferred from
/// sample data; so is that the shown position takes the card type's numbers. Every card carries the
/// five season numbers (T-113): the game reads them when it asks a squad with them, and crashes
/// without them (R-036 section 8).
/// </summary>
public static class PlayerCards
{
    // R-029: the sample cards' asset number is this plus game_id.
    private const int CardAssetBase = 100000;

    // R-036 section 8: five season numbers are read. No match is recorded yet, so all are 0.
    private const int SeasonNumbers = 5;

    /// <summary>
    /// The cards of the saved club in the order given: the squad, or the starter pack's cards
    /// among it. A card's id is the club's number of the card, from 1: 0 means no card.
    /// </summary>
    /// <param name="playerType">
    /// The player type STYL every card is sent with. A fixed placeholder from the settings (owner's
    /// decision of 2026-12-05 on R-041): the real type of each player is not in the catalog and its
    /// numbering is not read. R-041 only shows that 1 reads "DFD" on a skater and "HYB" on a goalie.
    /// </param>
    /// <param name="quickSell">
    /// The coins a card is quick-sold for, sent with it as PRIC, the value the game shows (R-038);
    /// without it no card carries one.
    /// </param>
    public static TdfList All(
        IEnumerable<OwnedCard> cards, int grade, int playerType, Func<OwnedCard, long>? quickSell = null) => new(
        TdfType.Message,
        cards.Select(card => (TdfValue)Card(card.Player, card.Id, card.CardType, grade, playerType, quickSell?.Invoke(card))).ToList());

    private static TdfStruct Card(CardPlayer player, long id, int cardType, int grade, int playerType, long? price) => new(
    [
        Field("CID", id),
        // The card's definition number is ours to choose and must be above 0.
        Field("DBID", player.GameId),
        Field("SUB", player.Position),
        Field("POSI", player.Position),
        // The first name stands first (T-134, R-041 section 3): the Strategies and Player Stats lists read
        // entry 0 as the first name and showed "B. ZACH" for a made-up Zach Bell with the order R-029 gave. The card faces and the
        // other screens looked at show the same names either way.
        new TdfField("STRD", new TdfList(
            TdfType.Text, [new TdfText(player.FirstName), new TdfText(player.LastName)])),
        Numbers("ATTR", player.Ratings),
        // Five boosts: the game reads as many ratings as this list holds.
        Numbers("TRNG", Enumerable.Repeat(0, player.Ratings.Count)),
        Field("RTNG", player.Overall),
        Field("TMID", player.TeamId),
        Field("ARTI", player.ArtId),
        Field("GMID", player.GameId),
        Field("CAID", CardAssetBase + player.GameId),
        Field("GRAD", grade),
        Numbers("STAT", Enumerable.Repeat(0, SeasonNumbers)),
        // R-041: the Strategies screen crashes without the player type and the detailed ratings.
        Field("STYL", playerType),
        // T-159: our own card type number; the game looks its name up in the type 3 stock list.
        Field("PCTY", cardType),
        Numbers("ATRT", player.Detailed),
        // R-043 section 2: the number on the jersey, unset it shows 0. Which of the two the game
        // prefers is unknown, so both carry the same.
        Field("JERS", player.JerseyNumber),
        Field("JERO", player.JerseyNumber),
        .. price is { } coins ? new[] { Field("PRIC", coins) } : [],
    ]);

    private static TdfField Field(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfField Numbers(string tag, IEnumerable<int> values) => new(
        tag, new TdfList(TdfType.Integer, values.Select(v => (TdfValue)new TdfInteger(v)).ToList()));
}
