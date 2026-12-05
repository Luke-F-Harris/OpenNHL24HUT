using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// The replies of a played match (T-119, R-040 section 5). The fields are those of the binary's
/// reply descriptions that were sent when the post-game screens ran; which of them the game needs
/// was not narrowed down. Battle points are kept nowhere (owner, 2026-12-04), so every number of
/// them is 0.
/// </summary>
public static class MatchReplies
{
    /// <summary>The 2188/8 reply: the match's number, which later messages name it by.</summary>
    public static TdfStruct Registered(long match) => new([Number("ID", match)]);

    /// <summary>The fields of notification 28/114 after a report: no error, final, the match and report numbers.</summary>
    public static TdfStruct ResultNotification(long match, long report) => new(
    [
        Number("EROR", 0),
        Number("FNL", 1),
        Number("GHID", match),
        Number("GRID", report),
    ]);

    /// <summary>
    /// The 4004 reply: no battle points earned or held, and the season's ranks, one for each tier,
    /// never an empty list.
    /// </summary>
    /// <param name="opponent">The request's BID, which is the opponent's place (R-040 section 2).</param>
    public static TdfStruct SquadBattlesMatch(SquadBattlesConfig battles, long opponent) => new(
    [
        // The difficulty and skill modifiers, 1: they change nothing.
        new TdfField("DIFF", new TdfFloat(1)),
        Number("FNBP", 0),
        Number("GOAL", 0),
        Number("ID", opponent),
        Number("MCMP", 0),
        new TdfField("MODI", new TdfFloat(1)),
        Number("MRST", 0),
        Number("PNTS", 0),
        Number("PRBP", 0),
        new TdfField("RNKS", ModeReplies.RankList(battles)),
        Number("SEAS", battles.SeasonId),
        Number("SKIL", 0),
    ]);

    /// <summary>
    /// The 1101 reply. The game's coin tab adds up COML, SKIL and FANA (R-040 section 5), so the
    /// reward is sent as COML. WONG, whose meaning is unknown, is 0 as in the runs.
    /// </summary>
    /// <param name="match">The request's GMID, our match number.</param>
    /// <param name="reward">The coins the match credited; 0 without a result.</param>
    /// <param name="balance">The club's coins after it; 0 without a result.</param>
    public static TdfStruct Rewards(long match, long reward, long balance) => new(
    [
        new TdfField("BONU", new TdfList(TdfType.Integer, [])),
        Number("COML", reward),
        Number("CONS", reward),
        Number("FANA", 0),
        new TdfField("GMDF", new TdfFloat(1)),
        Number("GMID", match),
        Number("HHIS", 0),
        new TdfField("HHMO", new TdfFloat(1)),
        Number("PKID", 0),
        Number("SKIL", 0),
        Number("TTLC", balance),
        Number("WONG", 0),
    ]);

    private static TdfField Number(string tag, long value) => new(tag, new TdfInteger(value));
}
