using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// Answers what the game asks when Hockey Ultimate Team is entered (R-027). The card
/// login's result alone picks the next screen; the server answers it as a player who has
/// no team yet, and the login that creates a team with success (R-028). The two requests
/// sent beside the entry login accept an empty reply, except the player type stock list,
/// which a player card needs (R-029). With a player list, the starter pack is answered
/// with its cards; nothing is saved.
/// </summary>
public static class CardHouseHandlers
{
    public const ushort Component = 2148;
    public const ushort Login = 101;
    public const ushort GetStockInfo = 819;
    public const ushort GetCardEnhancementInfo = 5002;
    public const ushort CreatePack = 401;

    // StockInfoRequestType (R-029): the player types.
    private const int PlayerTypes = 3;

    /// <param name="players">The player list; without one createPack is not handled.</param>
    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(
        BlazeConfig config, PlayerList? players = null)
    {
        var handlers = new Dictionary<(ushort Component, ushort Command), BlazeHandler>
        {
            [(Component, Login)] = request => Has(request.Body, "CP", 1)
                ? new BlazeReply(Note: "the team creation login: an empty success, nothing is saved (R-028)")
                : new BlazeReply(
                    ErrorCode: config.CardHouseLoginErrorCode, Note: "the card login's configured answer (R-027)"),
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
        }

        return handlers;
    }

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
