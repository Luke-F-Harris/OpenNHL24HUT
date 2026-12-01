using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// Answers what the game asks when Hockey Ultimate Team is entered (R-027). The card
/// login's result alone picks the next screen; the server answers it as a player who has
/// no team yet, and the login that creates a team with success (R-028). The two requests
/// sent beside the entry login accept an empty reply, except the player type stock list,
/// which a player card needs (R-029). With a player list, the starter pack is answered
/// with its cards. After a team was created the squad and team requests are answered too
/// (T-091); the team's name and abbreviation stay in the server's memory only, and
/// nothing is saved.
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
    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(
        BlazeConfig config, PlayerList? players = null)
    {
        // The team the creation login made, kept in memory only (design 3.5, T-091).
        Team? team = null;
        var handlers = new Dictionary<(ushort Component, ushort Command), BlazeHandler>
        {
            [(Component, Login)] = request =>
            {
                if (!Has(request.Body, "CP", 1))
                {
                    return new BlazeReply(
                        ErrorCode: config.CardHouseLoginErrorCode, Note: "the card login's configured answer (R-027)");
                }

                team = new Team(Text(request.Body, "NAME"), Text(request.Body, "TMAB"));
                return new BlazeReply(
                    Note: "the team creation login: an empty success, the team kept in memory only (R-028)");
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

            // Refused as before until a team was created, and without a player list.
            handlers[(Component, SquadLoad)] = request => team is null
                ? new BlazeReply(Declined: true)
                : new BlazeReply(
                    SquadReplies.Squad(
                        players, config.CardHouseCardGrade, UserId(request.Body), team.Name, team.Abbreviation),
                    Note: "the squad: active, the list's players and their lines (R-029)");
            handlers[(Component, DeckInfo)] = request => team is null
                ? new BlazeReply(Declined: true)
                : new BlazeReply(
                    SquadReplies.DeckInfo(
                        UserId(request.Body), team.Name, team.Abbreviation, config.CardHouseStartingCoins),
                    Note: "the team name, abbreviation and starting coins (R-029)");
            handlers[(Component, GamerGetInfo)] = request => team is null
                ? new BlazeReply(Declined: true)
                : new BlazeReply(
                    SquadReplies.GamerInfo(
                        UserId(request.Body), team.Name, team.Abbreviation, config.CardHouseStartingCoins),
                    Note: "the credits, team name and abbreviation (R-029)");
        }

        return handlers;
    }

    private sealed record Team(string Name, string Abbreviation);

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
