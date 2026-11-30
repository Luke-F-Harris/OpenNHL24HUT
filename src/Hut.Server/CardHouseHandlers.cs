using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// Answers what the game asks when Hockey Ultimate Team is entered (R-027). The card
/// login's result alone picks the next screen; the server answers it as a player who has
/// no team yet. The two requests sent beside it accept an empty reply.
/// </summary>
public static class CardHouseHandlers
{
    public const ushort Component = 2148;
    public const ushort Login = 101;
    public const ushort GetStockInfo = 819;
    public const ushort GetCardEnhancementInfo = 5002;

    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(BlazeConfig config) => new()
    {
        [(Component, Login)] = _ => new BlazeReply(
            ErrorCode: config.CardHouseLoginErrorCode, Note: "the card login's configured answer (R-027)"),
        [(Component, GetStockInfo)] = _ => new BlazeReply(),
        [(Component, GetCardEnhancementInfo)] = _ => new BlazeReply(),
    };
}
