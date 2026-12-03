using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// The replies of the hub start (R-034 sections 3 and 4, T-101; R-035, T-104). Only fields the binary's
/// reply descriptions name are written; the values are the settings' placeholders, and
/// everything else says that nothing is there: no reward due, empty lists, zero counts.
/// </summary>
public static class HubReplies
{
    /// <summary>
    /// The 106 reply: the table of config numbers (the game knows each by its place from 0),
    /// the favourite team and the season numbers.
    /// </summary>
    public static TdfStruct Config(HubConfig hub) => new(
    [
        new TdfField("CFGL", Numbers(hub.ConfigNumbers)),
        new TdfField("FAVT", new TdfInteger(hub.FavoriteTeam)),
        new TdfField("RUSH", new TdfInteger(hub.HutRushSeason)),
        new TdfField("RVAL", new TdfInteger(hub.RivalsSeason)),
        new TdfField("SQBT", new TdfInteger(hub.SquadBattlesSeason)),
    ]);

    /// <summary>The 817 reply: no daily reward, the time until one and the reward of each day.</summary>
    public static TdfStruct DailyRewards(HubConfig hub) => new(
    [
        new TdfField("DRAN", new TdfText("")),
        new TdfField("DRAS", new TdfText("")),
        new TdfField("DREI", new TdfInteger(0)),
        new TdfField("DRPI", new TdfInteger(0)),
        new TdfField("DRTR", new TdfInteger(hub.DailyRewardSecondsLeft)),
        new TdfField("HADR", new TdfInteger(0)),
        new TdfField("PCHC", new TdfInteger(0)),
        new TdfField("RWDS", Numbers(hub.DailyRewardDays.Select(day => (long)day))),
    ]);

    /// <summary>The 1021 reply: no season's qualifier state.</summary>
    public static TdfStruct QualifierStatus() => new([new TdfField("CSQS", NoMessages())]);

    /// <summary>The 918 reply: no tournament requirement.</summary>
    public static TdfStruct TournamentRequirements() => new([new TdfField("TPRS", NoMessages())]);

    /// <summary>The 705 reply: no offer, zero counts, and the credits.</summary>
    /// <param name="coins">The saved club's coins, 0 without a club.</param>
    public static TdfStruct Offers(long coins) => new(
    [
        new TdfField("CRED", new TdfInteger(coins)),
        new TdfField("LIST", NoMessages()),
        new TdfField("NOAC", new TdfInteger(0)),
        new TdfField("OTRD", new TdfInteger(0)),
        new TdfField("TOAC", new TdfInteger(0)),
        new TdfField("TOTC", new TdfInteger(0)),
    ]);

    /// <summary>The 702 reply: no result of any kind, zero counts.</summary>
    public static TdfStruct Search() => new(
    [
        new TdfField("AHST", NoMessages()),
        new TdfField("EDES", NoMessages()),
        new TdfField("SDES", NoMessages()),
        new TdfField("SRES", NoMessages()),
        new TdfField("TOAC", new TdfInteger(0)),
        new TdfField("TOEC", new TdfInteger(0)),
        new TdfField("TOSC", new TdfInteger(0)),
        new TdfField("TOTC", new TdfInteger(0)),
    ]);

    /// <summary>
    /// The 777 reply of a disabled auction house: with it the game passes "blocked" to the screen and
    /// needs nothing else (R-035 section 4).
    /// </summary>
    public static TdfStruct AuctionHouseDisabled() => new([new TdfField("DISA", new TdfInteger(1))]);

    /// <summary>The CompetitiveSeasons 13 reply: no live, upcoming or finished season.</summary>
    public static TdfStruct SeasonSummaryList() => new(
    [
        new TdfField("LIVS", new TdfInteger(0)),
        new TdfField("LVSL", NoMessages()),
        new TdfField("RFIS", new TdfInteger(0)),
        new TdfField("RFSL", NoMessages()),
        new TdfField("UPCS", new TdfInteger(0)),
        new TdfField("UPSL", NoMessages()),
    ]);

    private static TdfList Numbers(IEnumerable<long> numbers) =>
        new(TdfType.Integer, numbers.Select(n => (TdfValue)new TdfInteger(n)).ToList());

    private static TdfList NoMessages() => new(TdfType.Message, []);
}
