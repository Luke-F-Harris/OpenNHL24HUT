using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// A player of the list as the CardData message (R-029 section 3). Only fields R-029 names
/// are written. That the picture, game and asset numbers are the roster's is inferred from
/// sample data; so is that the shown position takes the card type's numbers.
/// </summary>
public static class PlayerCards
{
    // R-029: the sample cards' asset number is this plus game_id.
    private const int CardAssetBase = 100000;

    /// <summary>The pack's cards, in the list's order.</summary>
    public static TdfList Pack(PlayerList list, int grade) => new(
        TdfType.Message,
        list.Players
            // A card's id is the player's place in the list, from 1: 0 means no card.
            .Select((player, at) => (player, id: at + 1))
            .Where(p => p.player.InPack)
            .Select(p => (TdfValue)Card(p.player, p.id, grade))
            .ToList());

    /// <summary>The cards of the saved club in the order given: the squad (the pack's cards among them).</summary>
    public static TdfList All(IEnumerable<OwnedCard> cards, int grade) => new(
        TdfType.Message,
        cards.Select(card => (TdfValue)Card(card.Player, card.Id, grade)).ToList());

    private static TdfStruct Card(PlayerEntry player, long id, int grade) => new(
    [
        Field("CID", id),
        // The card's definition number is ours to choose and must be above 0.
        Field("DBID", player.GameId),
        Field("SUB", player.Position),
        Field("POSI", player.Position),
        // The last name stands first.
        new TdfField("STRD", new TdfList(
            TdfType.Text, [new TdfText(player.LastName), new TdfText(player.FirstName)])),
        Numbers("ATTR", player.Ratings),
        // Five boosts: the game reads as many ratings as this list holds.
        Numbers("TRNG", Enumerable.Repeat(0, player.Ratings.Count)),
        Field("RTNG", player.Overall),
        Field("TMID", player.TeamId),
        Field("ARTI", player.ArtId),
        Field("GMID", player.GameId),
        Field("CAID", CardAssetBase + player.GameId),
        Field("GRAD", grade),
    ]);

    private static TdfField Field(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfField Numbers(string tag, IEnumerable<int> values) => new(
        tag, new TdfList(TdfType.Integer, values.Select(v => (TdfValue)new TdfInteger(v)).ToList()));
}
