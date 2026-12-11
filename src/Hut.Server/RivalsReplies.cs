using System.Globalization;
using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Packs;
using Hut.Core.Rivals;
using Hut.Data;

namespace Hut.Server;

/// <summary>
/// The Rivals screens from the stored ladder (T-153, REQ-050, REQ-043): the user state (4103), the
/// tiers and their rewards (4102), the divisions (4100) and the post-match information (4101). The
/// field names and types are the binary's reply descriptions; what EA sent is unknown, and
/// docs/protocol.md says which of our values the screens were seen to show.
/// </summary>
/// <param name="screens">The Rivals settings: the schedule number, dates, theme and match settings.</param>
public sealed class RivalsReplies(RivalsConfig screens, LadderConfig rules, PackConfig packs)
{
    // RivalsReward TYPE of a card pack; the game shows 0 as a card and leaves out any other number
    // (binary 0x4058e73). Coins therefore only appear in the tier's text.
    private const long CardPack = 2;

    /// <summary>
    /// The 4103 reply. "Qualified for rewards" (QFRW) makes the screen's state "playing", with all
    /// four tabs (R-047). No reward set (RWDS) is ever sent: the period's rewards are paid by the
    /// server, and a set would open the game's screen to pick one.
    /// </summary>
    public TdfStruct State(SavedLadder ladder, DateTimeOffset now)
    {
        var standing = ladder.State;
        var tiers = RivalsBoard.Tiers(rules, standing.Division);
        var tier = rules.Tier(standing.Points);
        var previous = ladder.Periods.Count == 0 ? null : ladder.Periods[^1].Close;
        return new TdfStruct(
        [
            Number("CDAS", standing.Division),
            Number("CUDV", standing.Division),
            new TdfField("CUTR", Short(tiers[tier - 1])),
            Number("DVAS", standing.Division),
            new TdfField("GMST", new TdfStruct(
            [
                Number("GMTP", screens.Match.GameType),
                Number("GPST", screens.Match.GameplayStyle),
                Number("ICNG", screens.Match.Icing),
                Number("LNSZ", screens.Match.LineupSize),
                Number("OFFS", screens.Match.Offsides),
                Number("PENS", screens.Match.Penalties),
                Number("PRCT", screens.Match.PeriodCount),
                Number("PRLN", screens.Match.PeriodLength),
                Number("SKLV", rules.Difficulty(standing.Division)),
            ])),
            Text("GRBT", screens.RulesButtonText),
            Text("GRDC", Rules(standing)),
            Number("LSDV", previous?.Division ?? standing.Division),
            Number("NMGP", standing.MatchesPlayed),
            // The tier above; in the top tier the same one, which the screen reads as the top.
            new TdfField("NXTR", Short(tiers[Math.Min(tier, tiers.Count - 1)])),
            new TdfField("PLGM", new TdfList(TdfType.Integer, [])),
            Number("PPRV", previous is null ? 0 : 1),
            Number("PSCI", previous is null ? 0 : screens.ScheduleId),
            Number("QFRW", 1),
            Number("REMN", Remaining(standing)),
            Number("RVDV", standing.Division),
            Number("RVPP", previous?.Points ?? 0),
            Number("RVPT", standing.Points),
            Number("SCID", screens.ScheduleId),
            // A period ends after its matches, not at a time; the screen needs a time ahead.
            Number("SEND", now.ToUnixTimeSeconds() + screens.SeasonEndsInSeconds),
            Number("SKRT", RivalsBoard.Rating(rules, standing.Division, standing.Points)),
            Number("STAT", 0),
            Number("THME", screens.Theme),
            Number("TMAI", screens.ThemeAsset),
            // isValidSchedule.
            Number("VLSC", 1),
        ]);
    }

    /// <summary>
    /// The 4102 reply: the tiers of the running period, or of the one that ended last. Before any
    /// period has ended the latter has no tiers.
    /// </summary>
    public TdfStruct Tiers(SavedLadder ladder, bool current)
    {
        var standing = ladder.State;
        var previous = ladder.Periods.Count == 0 ? null : ladder.Periods[^1].Close;
        var (division, points, tier) = current || previous is null
            ? (standing.Division, standing.Points, rules.Tier(standing.Points))
            : (previous.Division, previous.Points, previous.Tier);
        return new TdfStruct(
        [
            Number("DIVS", division),
            Number("RVPT", points),
            Number("SCID", screens.ScheduleId),
            Messages("TRLS", current || previous is not null ? TierList(division) : []),
            Number("USTR", tier),
        ]);
    }

    /// <summary>The 4100 reply: the six divisions, lowest first, on the skill rating scale.</summary>
    public TdfStruct Divisions() => new(
    [
        Messages("DIVS", Enumerable.Range(0, LadderConfig.Divisions).Select(at =>
        {
            var division = LadderState.LowestDivision - at;
            return new TdfStruct(
            [
                Number("ASST", division),
                Text("DDSC", DivisionName(division)),
                Number("DIVN", division),
                Text("DNAM", DivisionName(division)),
                // The "champions points" multiplier; there are no champions points.
                new TdfField("MULT", new TdfFloat(1)),
                // No relegation mark on the scale: relegation is by the period's points.
                Number("SKRL", 0),
                Number("SKRT", RivalsBoard.RatingNeeded(division)),
                Messages("TIER", TierList(division)),
            ]);
        })),
        Number("SCID", screens.ScheduleId),
    ]);

    /// <summary>
    /// The 4101 reply, asked at every pause and period break of a Rivals match and after it (R-051,
    /// R-055): the standing before and after the match counted last. While a match is open, nothing
    /// has changed.
    /// </summary>
    public TdfStruct PostMatch(SavedLadder ladder, bool matchOpen)
    {
        var standing = ladder.State;
        var last = matchOpen || ladder.Matches.Count == 0 ? null : ladder.Matches[^1];
        // The match may have ended its period: then it was played in that period's division.
        var closed = last is null
            ? null
            : ladder.Periods.Select(p => p.Close).FirstOrDefault(p => p.Period == last.Period);
        var division = closed?.Division ?? standing.Division;
        var points = Math.Max((closed?.Points ?? standing.Points) - (last?.Points ?? 0), 0);
        return new TdfStruct(
        [
            Number("CDVA", standing.Division),
            Number("CUDV", standing.Division),
            Number("CUHC", 0),
            Number("CURD", 0),
            Number("CURV", standing.Points),
            Number("CUSK", RivalsBoard.Rating(rules, standing.Division, standing.Points)),
            Number("ERGL", 0),
            Number("ERRS", last?.Points ?? 0),
            Number("MHCP", 0),
            Number("PDVA", division),
            new TdfField("PLGM", new TdfList(TdfType.Integer, [])),
            // Below 0 the game would show a division change screen, which was never tried.
            Number("PLMT", 0),
            Number("PRDV", division),
            Number("PRHC", 0),
            Number("PROC", 1),
            Number("PRRV", points),
            Number("PRSK", RivalsBoard.Rating(rules, division, points)),
            Text("RCDN", DivisionName(standing.Division)),
            Number("RELG", 0),
            Number("REMN", Remaining(standing)),
            Text("RPDN", DivisionName(division)),
            Messages("RVLT", TierList(standing.Division)),
        ]);
    }

    private static string DivisionName(int division) =>
        string.Create(CultureInfo.InvariantCulture, $"Division {division}");

    private int Remaining(LadderState standing) =>
        Math.Clamp(rules.PeriodMatches - standing.MatchesPlayed, 0, byte.MaxValue);

    // The text behind the screen's rules button: the one place that shows the period's record.
    private string Rules(LadderState standing)
    {
        var up = standing.Division > LadderState.HighestDivision
            ? Words($"Points to move up: {rules.PromotionPoints}. ")
            : "";
        var down = standing.Division < LadderState.LowestDivision
            ? Words($"You move down with {rules.RelegationPoints} or fewer. ")
            : "";
        return Words($"{DivisionName(standing.Division)}, period {standing.Period}. Points: {standing.Points}. ")
            + Words($"Matches played: {standing.MatchesPlayed} of {rules.PeriodMatches}. Wins {standing.Wins}, ")
            + Words($"losses {standing.Losses}, overtime losses {standing.OvertimeLosses}. ")
            + Words($"Points for a win: {rules.WinPoints}, for an overtime loss: {rules.OvertimeLossPoints}. ")
            + up
            + down
            + Words($"CPU: {RivalsBoard.DifficultyName(rules.Difficulty(standing.Division))}.");
    }

    private static string Words(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    // Highest first: the game takes the first tier whose lowest points are reached (binary 0x405e3e0).
    private IEnumerable<TdfStruct> TierList(int division) =>
        RivalsBoard.Tiers(rules, division).Reverse().Select(tier => new TdfStruct(
        [
            Number("ASST", tier.Number),
            Number("MNPT", tier.MinPoints),
            Number("MXPT", tier.MaxPoints),
            Messages("RWST", [RewardOption(tier.Reward)]),
            Text("TDSC", tier.Description),
            Number("TIER", tier.Number),
            Text("TNAM", tier.Name),
        ]));

    // The one option of a tier. Never none: the game's rank tab stops with an error then, and Play
    // now no longer does anything (R-047 section 5, T-153). The list inside may be empty.
    private TdfStruct RewardOption(PeriodReward reward)
    {
        var named = reward.Packs
            .GroupBy(id => id)
            .Select(g => (Pack: packs.Find(g.Key), Count: g.Count()))
            .Where(p => p.Pack is not null)
            .Select(p => (Pack: p.Pack!, p.Count))
            .ToList();
        return new TdfStruct(
        [
            Number("OPID", 1),
            Messages("RWLS",
            [
                new TdfStruct(
                [
                    new TdfField("CARD", new TdfMap(TdfType.Integer, TdfType.Message, [])),
                    new TdfField("PACK", new TdfMap(
                        TdfType.Integer,
                        TdfType.Message,
                        named.Select(p => ((TdfValue)new TdfInteger(p.Pack.Id), (TdfValue)StoreReplies.Entry(Listed(p.Pack))))
                            .ToList())),
                    Messages("RWDS", named.Select(p => new TdfStruct(
                    [
                        Text("DESC", p.Pack.Name),
                        Number("QUAN", p.Count),
                        Number("TYPE", CardPack),
                        Number("VALU", p.Pack.Id),
                    ]))),
                ]),
            ]),
        ]);
    }

    private static ListedPack Listed(PackDefinition pack) => new(
        pack.Id, pack.Name, pack.Description, pack.Art, (int)pack.Section, pack.Price, pack.CardCount, 0);

    private static TdfStruct Short(BoardTier tier) => new(
    [
        Number("ASST", tier.Number),
        Number("MNPT", tier.MinPoints),
        Number("MXPT", tier.MaxPoints),
        Number("TIER", tier.Number),
        Text("TNAM", tier.Name),
    ]);

    private static TdfField Number(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfField Text(string tag, string value) => new(tag, new TdfText(value));

    private static TdfField Messages(string tag, IEnumerable<TdfStruct> items) =>
        new(tag, new TdfList(TdfType.Message, items.Cast<TdfValue>().ToList()));
}
