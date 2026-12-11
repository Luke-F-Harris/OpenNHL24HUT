using System.Globalization;
using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Opponents;

namespace Hut.Server;

/// <summary>
/// The content of the two mode screens (T-112, R-036 sections 1 to 3). The fields are those of the
/// binary's reply descriptions that were sent when both tiles opened; which of them the game needs
/// was not narrowed down. The values are the settings' placeholders; the fixed ones say that nothing
/// has been played. Dates are seconds since 1970, counted from the server's clock.
/// </summary>
public static class ModeReplies
{
    /// <summary>The 4000 reply: a running season and its tiers.</summary>
    public static TdfStruct SeasonsState(SquadBattlesConfig battles, DateTimeOffset now) => new(
    [
        Number("LBFP", 0),
        Number("NSST", now.ToUnixTimeSeconds() + battles.NextSeasonStartsInSeconds),
        Number("PSID", 0),
        Number("RPCS", battles.ReplayCost),
        Number("SCRB", 0),
        Number("SEND", now.ToUnixTimeSeconds() + battles.SeasonEndsInSeconds),
        Number("SID", battles.SeasonId),
        Text("SNAM", battles.SeasonName),
        Messages("TERS", battles.Tiers.Select((tier, at) => new TdfStruct(
        [
            Text("ASST", ""),
            Text("DESC", tier.Description),
            Number("ID", at + 1),
            Text("NAME", tier.Name),
        ]))),
    ]);

    /// <summary>
    /// The 4001 reply: the user's standing, with nothing played, and the listed opponents, each
    /// with the rating of its generated team (T-113). An opponent's user number and pool number are
    /// what the game asks its squad with (707, R-036 section 2).
    /// </summary>
    public static TdfStruct UserState(SquadBattlesConfig battles, IReadOnlyList<Opponent> opponents) => new(
    [
        Number("DIFF", battles.Difficulty),
        Number("FRST", 0),
        Number("HIPT", 0),
        Number("HITR", battles.Tier),
        Number("LOSS", 0),
        Number("LPRI", battles.PeriodLength),
        Messages("MYBT", opponents.Select((opponent, at) => Listed(battles, opponent, at))),
        Number("OTLS", 0),
        Number("PNTS", 0),
        Number("RANK", battles.Rank),
        Number("REFR", battles.RefreshesLeft),
        Number("RTYP", battles.RankType),
        Number("SID", battles.SeasonId),
        Text("SNAM", battles.SeasonName),
        Text("TDSC", battles.Tiers[battles.Tier - 1].Description),
        Number("TIER", battles.Tier),
        Text("TPTH", ""),
        Number("WINS", 0),
    ]);

    /// <summary>
    /// The 4005 reply: one rank for each tier of the season, in the same order. Never an empty list:
    /// that crashes the game (R-036 section 8).
    /// </summary>
    public static TdfStruct Ranks(SquadBattlesConfig battles, long season) => new(
    [
        new TdfField("LIST", RankList(battles)),
        Number("SEAS", season),
    ]);

    /// <summary>The ranks, one for each tier: of the 4005 reply and of the match info (4004).</summary>
    public static TdfList RankList(SquadBattlesConfig battles) => new(TdfType.Message, battles.Tiers
        .Select((tier, at) => (TdfValue)new TdfStruct(
        [
            Text("ASST", ""),
            Number("BPS", tier.BattlePoints),
            Number("TIER", at + 1),
            Text("TNAM", tier.Name),
        ]))
        .ToList());

    /// <summary>The 4103 reply: a running schedule, the division, the two tiers and the match settings.</summary>
    public static TdfStruct RivalsState(RivalsConfig rivals, DateTimeOffset now) => new(
    [
        Number("CDAS", rivals.DivisionAsset),
        Number("CUDV", rivals.Division),
        new TdfField("CUTR", Tier(rivals.CurrentTier)),
        Number("DVAS", rivals.DivisionAsset),
        new TdfField("GMST", new TdfStruct(
        [
            Number("GMTP", rivals.Match.GameType),
            Number("GPST", rivals.Match.GameplayStyle),
            Number("ICNG", rivals.Match.Icing),
            Number("LNSZ", rivals.Match.LineupSize),
            Number("OFFS", rivals.Match.Offsides),
            Number("PENS", rivals.Match.Penalties),
            Number("PRCT", rivals.Match.PeriodCount),
            Number("PRLN", rivals.Match.PeriodLength),
            Number("SKLV", rivals.Match.SkillLevel),
        ])),
        Text("GRBT", rivals.RulesButtonText),
        Text("GRDC", rivals.RulesText),
        Number("NMGP", 0),
        new TdfField("NXTR", Tier(rivals.NextTier)),
        new TdfField("PLGM", new TdfList(TdfType.Integer, [])),
        Number("REMN", rivals.GamesRemaining),
        Number("RVDV", rivals.Division),
        Number("SCID", rivals.ScheduleId),
        Number("SEND", now.ToUnixTimeSeconds() + rivals.SeasonEndsInSeconds),
        Number("SKRT", rivals.SkillRating),
        Number("STAT", 0),
        Number("THME", rivals.Theme),
        Number("TMAI", rivals.ThemeAsset),
        // isValidSchedule.
        Number("VLSC", 1),
    ]);

    /// <summary>
    /// The 4101 reply, asked at every pause and period break of a Rivals match and after it (R-051,
    /// R-055): the standing of the settings, before and after the same, nothing played. The pause
    /// menu opened with these fields; which of them matter is unknown. The ladder's values come with
    /// the Rivals screen content (T-153).
    /// </summary>
    public static TdfStruct RivalsPostMatch(RivalsConfig rivals)
    {
        var division = string.Create(CultureInfo.InvariantCulture, $"Local division {rivals.Division}");
        TdfStruct Reward(RivalsTierConfig tier) => new(
        [
            Number("ASST", tier.Asset),
            Number("MNPT", tier.MinPoints),
            Number("MXPT", tier.MaxPoints),
            new TdfField("RWST", new TdfList(TdfType.Message, [])),
            Text("TDSC", tier.Name),
            Number("TIER", tier.Tier),
            Text("TNAM", tier.Name),
        ]);

        // The numbers without a setting are those of the run.
        return new TdfStruct(
        [
            Number("CDVA", rivals.DivisionAsset),
            Number("CUDV", rivals.Division),
            Number("CUHC", 0),
            Number("CURD", 0),
            Number("CURV", 3),
            Number("CUSK", rivals.SkillRating),
            Number("ERGL", 0),
            Number("ERRS", 3),
            Number("MHCP", 0),
            Number("PDVA", rivals.DivisionAsset),
            new TdfField("PLGM", new TdfList(TdfType.Integer, [])),
            Number("PLMT", 0),
            Number("PRDV", rivals.Division),
            Number("PRHC", 0),
            Number("PROC", 1),
            Number("PRRV", 0),
            Number("PRSK", rivals.SkillRating),
            Text("RCDN", division),
            Number("RELG", 0),
            Number("REMN", rivals.GamesRemaining),
            Text("RPDN", division),
            Messages("RVLT", [Reward(rivals.CurrentTier), Reward(rivals.NextTier)]),
        ]);
    }

    private static TdfStruct Listed(SquadBattlesConfig battles, Opponent opponent, int at) => new(
    [
        Text("ABBR", opponent.Club.Abbreviation),
        // activeSlot 1, as run; what it means is unknown.
        Number("ACTV", 1),
        Number("BTPT", 0),
        Number("LOGO", opponent.Club.Logo),
        new TdfField("MPTS", new TdfList(
            TdfType.Integer, battles.MaxPoints.Select(p => (TdfValue)new TdfInteger(p)).ToList())),
        Number("MTDF", opponent.Club.Difficulty),
        Text("NAME", opponent.Club.Name),
        Number("OPID", at + 1),
        Number("OPPO", opponent.UserId),
        Number("OVRL", opponent.Overall),
        Number("POOL", opponent.PoolId),
        Number("REPL", 0),
        Number("RIDX", 0),
        Number("RSLT", 0),
        Number("SID", battles.SeasonId),
        new TdfField("STGY", new TdfList(TdfType.Integer, [])),
        Text("SYNS", ""),
        Number("TMDF", opponent.Club.Difficulty),
        Text("TNME", opponent.Club.Name),
    ]);

    private static TdfStruct Tier(RivalsTierConfig tier) => new(
    [
        Number("ASST", tier.Asset),
        Number("MNPT", tier.MinPoints),
        Number("MXPT", tier.MaxPoints),
        Number("TIER", tier.Tier),
        Text("TNAM", tier.Name),
    ]);

    private static TdfField Number(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfField Text(string tag, string value) => new(tag, new TdfText(value));

    private static TdfField Messages(string tag, IEnumerable<TdfStruct> items) =>
        new(tag, new TdfList(TdfType.Message, items.Cast<TdfValue>().ToList()));
}
