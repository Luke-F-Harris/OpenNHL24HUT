using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// The CompetitiveSeasons requests of the hub's Online tab (R-035 sections 4 and 5, T-104). The
/// season list is required and succeeds with nothing listed. The season config only feeds the
/// optional HUT Champions tile and is refused on purpose, so that the game shows the tile's own
/// fallback. The season state is never answered with success: an empty one crashes the game.
/// </summary>
public static class CompetitiveSeasonsHandlers
{
    public const ushort Component = 2155;
    public const ushort GetSeasonConfig = 2;
    public const ushort GetSeasonState = 4;
    public const ushort GetSeasonSummaryList = 13;

    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(BlazeConfig config) => new()
    {
        [(Component, GetSeasonSummaryList)] = _ => new BlazeReply(
            HubReplies.SeasonSummaryList(), Note: "no season (R-035)"),
        [(Component, GetSeasonConfig)] = _ => new BlazeReply(
            ErrorCode: config.Hub.SeasonConfigErrorCode,
            Note: "refused on purpose: the HUT Champions tile has its own fallback (R-035)"),

        // Left unhandled (the default refusal), unless the settings make that default a success.
        [(Component, GetSeasonState)] = _ => config.DefaultReplyError(Component) != 0
            ? new BlazeReply(Declined: true)
            : new BlazeReply(
                ErrorCode: config.Hub.SeasonConfigErrorCode,
                Note: "never a success: an empty one crashes the game (R-035)"),
    };
}
