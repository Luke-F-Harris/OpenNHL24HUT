using Hut.Blaze;
using Hut.Core.Config;
using Hut.Data;

namespace Hut.Server;

/// <summary>
/// Answers what the game asks when Hockey Ultimate Team is entered (R-027). The card
/// login's result alone picks the next screen; the server answers it as a player who has
/// no team yet, and the login that creates a team with success (R-028). The two requests
/// sent beside the entry login accept an empty reply, except the player type stock list,
/// which a player card needs (R-029). With a player list, the starter pack is answered
/// with its cards. The login that creates a team saves the club (name, abbreviation, the
/// player list's players as its cards, the lineup and the starting coins as a ledger row)
/// in club.db in one transaction, replacing a saved club after a backup (T-093); the squad
/// and team requests (T-091) are answered from the saved club. The entry login still
/// answers "no team" (the hub tasks come later).
/// </summary>
public static class CardHouseHandlers
{
    public const ushort Component = 2148;
    public const ushort Login = 101;
    public const ushort GetStockInfo = 819;
    public const ushort GetCardEnhancementInfo = 5002;
    public const ushort CreatePack = 401;
    public const ushort SquadLoad = 707;
    public const ushort DeckInfo = 301;
    public const ushort GamerGetInfo = 104;

    // StockInfoRequestType (R-029): the player types.
    private const int PlayerTypes = 3;

    /// <param name="players">The player list; without one createPack is not handled.</param>
    /// <param name="store">
    /// The club database; without one no club is saved and the squad and team requests are
    /// refused.
    /// </param>
    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(
        BlazeConfig config, PlayerList? players = null, ClubStore? store = null)
    {
        var handlers = new Dictionary<(ushort Component, ushort Command), BlazeHandler>
        {
            [(Component, Login)] = request =>
            {
                if (!Has(request.Body, "CP", 1))
                {
                    return new BlazeReply(
                        ErrorCode: config.CardHouseLoginErrorCode, Note: "the card login's configured answer (R-027)");
                }

                // A failed save throws: the dispatcher answers with the handler error, and no
                // club exists (the old one stays).
                if (players is not null && store is not null)
                {
                    var result = store.CreateClub(NewClub(
                        players, Text(request.Body, "NAME"), Text(request.Body, "TMAB"), config.CardHouseStartingCoins));
                    return new BlazeReply(
                        Note: "the team creation login: an empty success, the club saved"
                        + (result.BackupPath is null ? "" : $", the old club copied to {result.BackupPath}")
                        + " (R-028, T-093)");
                }

                return new BlazeReply(Note: "the team creation login: an empty success, nothing saved (R-028)");
            },
            [(Component, GetStockInfo)] = request => Has(request.Body, "INTY", PlayerTypes)
                ? new BlazeReply(PlayerTypeStock(), Note: "the player type list with its entry 0, empty (R-029)")
                : new BlazeReply(),
            [(Component, GetCardEnhancementInfo)] = _ => new BlazeReply(),
        };
        if (players is not null)
        {
            handlers[(Component, CreatePack)] = _ => new BlazeReply(
                new TdfStruct([new TdfField("CDAT", PlayerCards.Pack(players, config.CardHouseCardGrade))]),
                Note: "the starter pack from the player list, nothing is saved (R-029)");

            // Refused as before until a club is saved, and without a club database.
            handlers[(Component, SquadLoad)] = request => Saved(store, players) is not { } saved
                ? new BlazeReply(Declined: true)
                : new BlazeReply(
                    SquadReplies.Squad(
                        saved.Cards,
                        saved.Lineup,
                        config.CardHouseCardGrade,
                        UserId(request.Body),
                        saved.Club.Name,
                        saved.Club.Abbreviation),
                    Note: "the squad from the saved club (R-029)");
            handlers[(Component, DeckInfo)] = request => store?.Load() is not { } club
                ? new BlazeReply(Declined: true)
                : new BlazeReply(
                    SquadReplies.DeckInfo(UserId(request.Body), club.Name, club.Abbreviation, club.Coins),
                    Note: "the saved club's name, abbreviation and coins (R-029)");
            handlers[(Component, GamerGetInfo)] = request => store?.Load() is not { } club
                ? new BlazeReply(Declined: true)
                : new BlazeReply(
                    SquadReplies.GamerInfo(UserId(request.Body), club.Name, club.Abbreviation, club.Coins),
                    Note: "the saved club's credits, name and abbreviation (R-029)");
        }

        return handlers;
    }

    // The cards are the player list's players in list order, numbered by their place from 1
    // (the numbers of the starter pack); the lineup takes them by position, then number.
    // The lines of the squad reply are derived from the lineup (design 3.10 holds slots only).
    private static NewClub NewClub(PlayerList list, string name, string abbreviation, long coins)
    {
        var cards = list.Players
            .Select((player, at) => (
                Card: new NewCard(at + 1, player.GameId, player.InPack ? "starter_pack" : "starter_squad"),
                Player: player))
            .ToList();
        return new NewClub(
            name,
            abbreviation,
            coins,
            cards.Select(c => c.Card).ToList(),
            cards.OrderBy(c => c.Player.Position).ThenBy(c => c.Card.Id).Select(c => c.Card.Id).ToList());
    }

    // The saved club's cards with their players; a card whose player the list no longer has
    // is left out.
    private static SavedSquad? Saved(ClubStore? store, PlayerList players)
    {
        if (store?.Load() is not { } club)
        {
            return null;
        }

        var byGameId = players.Players.ToDictionary(p => p.GameId);
        var cards = club.Cards
            .Where(c => byGameId.ContainsKey(c.CatalogId))
            .Select(c => new OwnedCard(c.Id, byGameId[c.CatalogId]))
            .ToList();
        if (cards.Count == 0)
        {
            return null;
        }

        var byId = cards.ToDictionary(c => c.Id);
        var lineup = club.Lineup.Where(s => byId.ContainsKey(s.CardId)).Select(s => byId[s.CardId]).ToList();
        return new SavedSquad(club, cards, lineup);
    }

    private sealed record SavedSquad(SavedClub Club, IReadOnlyList<OwnedCard> Cards, IReadOnlyList<OwnedCard> Lineup);

    private static string Text(TdfStruct body, string tag) =>
        body.Fields.FirstOrDefault(f => f.Tag == tag)?.Value is TdfText text ? text.Value : "";

    private static long UserId(TdfStruct body) =>
        body.Fields.FirstOrDefault(f => f.Tag == "UID")?.Value is TdfInteger number ? number.Value : 0;

    // R-029 section 2: building a player card reads entry 0 of this list without checking
    // that it exists; the list itself may be empty.
    private static TdfStruct PlayerTypeStock() => new(
    [
        new TdfField("INTY", new TdfInteger(PlayerTypes)),
        new TdfField("STIF", new TdfMap(
            TdfType.Integer,
            TdfType.List,
            [(new TdfInteger(0), new TdfList(TdfType.Message, []))])),
    ]);

    // Whether the request's field is that number. R-028 section 3: "Open starter pack"
    // sends the login with createPlayer (CP) 1; the entry sends it with 0.
    private static bool Has(TdfStruct body, string tag, int value) =>
        body.Fields.FirstOrDefault(f => f.Tag == tag)?.Value is TdfInteger number && number.Value == value;
}
