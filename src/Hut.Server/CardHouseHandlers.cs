using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// Answers what the game asks when Hockey Ultimate Team is entered (R-027). The card
/// login's result alone picks the next screen; the server answers it as a player who has
/// no team yet, and the login that creates a team with success (R-028). The two requests
/// sent beside the entry login accept an empty reply.
/// </summary>
public static class CardHouseHandlers
{
    public const ushort Component = 2148;
    public const ushort Login = 101;
    public const ushort GetStockInfo = 819;
    public const ushort GetCardEnhancementInfo = 5002;

    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(BlazeConfig config) => new()
    {
        [(Component, Login)] = request => CreatesTeam(request.Body)
            ? new BlazeReply(Note: "the team creation login: an empty success, nothing is saved (R-028)")
            : new BlazeReply(
                ErrorCode: config.CardHouseLoginErrorCode, Note: "the card login's configured answer (R-027)"),
        [(Component, GetStockInfo)] = _ => new BlazeReply(),
        [(Component, GetCardEnhancementInfo)] = _ => new BlazeReply(),
    };

    // R-028 section 3: "Open starter pack" sends the login with createPlayer (CP) 1; the
    // entry sends it with 0.
    private static bool CreatesTeam(TdfStruct body) =>
        body.Fields.FirstOrDefault(f => f.Tag == "CP")?.Value is TdfInteger { Value: 1 };
}
