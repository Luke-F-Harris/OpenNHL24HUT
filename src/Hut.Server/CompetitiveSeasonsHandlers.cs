using Hut.Blaze;
using Hut.Core.Champions;
using Hut.Core.Config;
using Hut.Data;

namespace Hut.Server;

/// <summary>
/// The CompetitiveSeasons requests (R-035, T-104; T-177). Without a club the season list succeeds
/// with nothing listed, and the season config is refused on purpose, so that the game shows the HUT
/// Champions tile's own fallback. With a club the Champions screens are answered from the stored run
/// (<see cref="ChampionsReplies"/>, <see cref="AddScreens"/>). The season state is never answered
/// with an empty success: that crashes the game.
/// </summary>
public static class CompetitiveSeasonsHandlers
{
    public const ushort Component = 2155;
    public const ushort GetSeasonConfig = 2;
    public const ushort GetSeasonState = 4;
    public const ushort GetSeasonStats = 5;
    public const ushort GetRoundStats = 6;
    public const ushort GetSeasonStatsList = 12;
    public const ushort GetSeasonSummaryList = 13;
    public const ushort GetSeasonSelectInfo = 14;

    // The other requests of these screens (R-064): two of the card house and one of Util.
    private const ushort SeasonRewards = 1017;
    private const ushort EligibilityList = 1018;
    private const ushort UserSettingsLoadAll = 12;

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

    /// <summary>
    /// Adds the Champions screens of a saved club to the handlers (T-177). A request that had a
    /// handler keeps it while there is no club; the others are then left unanswered, as before.
    /// Every reply first brings the run up to date, so a match that has ended is in it (R-065).
    /// </summary>
    public static void AddScreens(
        IDictionary<(ushort Component, ushort Command), BlazeHandler> handlers,
        ClubStore store,
        ChampionsRuns runs,
        ChampionsConfig rules,
        TimeProvider clock)
    {
        var replies = new ChampionsReplies(rules);
        void Add(ushort component, ushort command, Func<BlazeRequest, TdfStruct> body)
        {
            var before = handlers.TryGetValue((component, command), out var handler) ? handler : null;
            handlers[(component, command)] = request => store.Load() is null
                ? before?.Invoke(request) ?? new BlazeReply(Declined: true)
                : new BlazeReply(body(request), Note: "Champions from the stored run (T-177)");
        }

        Add(Component, GetSeasonSummaryList, _ => ChampionsReplies.SummaryList());
        Add(Component, GetSeasonConfig, _ => replies.SeasonConfig(runs.Standing(), clock.GetUtcNow()));
        Add(Component, GetSeasonState, _ => replies.State(runs.Standing(), clock.GetUtcNow()));
        Add(Component, GetSeasonStats, _ => ChampionsReplies.SeasonStats(runs.Standing()));
        Add(Component, GetRoundStats, _ => ChampionsReplies.RoundStats(runs.Standing()));
        Add(Component, GetSeasonStatsList, _ => ChampionsReplies.SeasonStatsList(runs.Standing()));
        Add(Component, GetSeasonSelectInfo, _ => ChampionsReplies.Selection(clock.GetUtcNow()));
        Add(CardHouseHandlers.Component, CardHouseHandlers.GetCompSeasonQualifierStatus,
            _ => ChampionsReplies.Qualifier(runs.Standing()));
        Add(CardHouseHandlers.Component, SeasonRewards, _ => ChampionsReplies.Rewards());
        Add(UtilHandlers.Component, UserSettingsLoadAll, _ => ChampionsReplies.UserSettings());

        // The list is asked for other contest types too, which we know nothing about.
        handlers[(CardHouseHandlers.Component, EligibilityList)] = request =>
            store.Load() is not null
            && request.Body.Fields.Any(f => f.Tag == "GMOD" && f.Value is TdfInteger { Value: MatchConfig.ChampionsMode })
                ? new BlazeReply(ChampionsReplies.Eligibility(request.Body), Note: "no requirement (T-177)")
                : new BlazeReply(Declined: true);
    }
}
