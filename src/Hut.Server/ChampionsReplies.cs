using System.Globalization;
using Hut.Blaze;
using Hut.Core.Champions;
using Hut.Data;

namespace Hut.Server;

/// <summary>
/// The Champions screens from the stored run (T-177, ADR-0012, REQ-051): one season, number 1, with
/// one round that is the run. The field names are the binary's reply descriptions (R-063); the set of
/// requests and these values are those the screens opened with (R-064, R-065). What EA sent is
/// unknown, and docs/protocol.md says which of our values were seen on screen.
/// </summary>
/// <param name="rules">The settings, which apply while no run is open.</param>
public sealed class ChampionsReplies(ChampionsConfig rules)
{
    public const int Season = 1;
    private const int Round = 1;

    // SeasonState "round open" (R-063).
    private const int RoundOpen = 2;

    // The game's mode type of a champions season (R-063).
    private const int ChampionsType = 1;

    private const long Day = 86400;
    private const string Name = "Local Champions";

    /// <summary>The CompetitiveSeasons 13 reply: our season is the one live one.</summary>
    public static TdfStruct SummaryList() => new(
    [
        Number("LIVS", 1),
        Messages("LVSL", new TdfStruct([Number("SEMT", ChampionsType), Text("SFNA", Name), Number("SSID", Season)])),
        Number("RFIS", 0),
        Messages("RFSL"),
        Number("UPCS", 0),
        Messages("UPSL"),
    ]);

    /// <summary>
    /// The CompetitiveSeasons 2 reply. The screen has no end date of ours: the dates are only ahead of
    /// now, as the round must be open. The "More info" text holds the standing and the rewards.
    /// </summary>
    public TdfStruct SeasonConfig(ChampionsStanding standing, DateTimeOffset now)
    {
        var time = now.ToUnixTimeSeconds();
        var qualifying = Qualifying(standing);
        return new TdfStruct(
        [
            new TdfField("SCSN", new TdfStruct(
            [
                Number("IIDM", 0),
                Text("MIEB", About(standing)),
                Text("MIEH", Name),
                Text("MIIB", qualifying),
                Text("MIIH", Name),
                Text("SANA", "LC"),
                Number("SBID", 0),
                Number("SDMI", 0),
                Number("SEET", 1),
                Text("SEIN", "No time limit"),
                Number("SEMT", ChampionsType),
                Text("SFNA", Name),
                new TdfField("SIDL", new TdfList(TdfType.Integer, [])),
                Number("SISV", 1),
                // -1 switches the leaderboard action off.
                Number("SKSV", -1),
                Number("SLID", 0),
                Messages("SROL", new TdfStruct(
                [
                    Number("MXGM", Length(standing)),
                    Text("RANA", "R1"),
                    Number("RCOD", time + (6 * Day)),
                    Number("RDSP", 0),
                    Text("RFNA", "Local round"),
                    Number("RLOD", time + (5 * Day)),
                    Number("ROID", Round),
                    Number("ROKV", 0),
                    Number("ROPD", time - Day),
                    Number("RPRD", time + (6 * Day)),
                    Text("RSNA", "Round 1"),
                    Messages("RSPL"),
                    // The provisional games: the hub shows this less the games played as "games to
                    // play to be ranked", and below 0 it wraps to a huge number (T-177).
                    Number("SNPG", Length(standing)),
                ])),
                Number("SSED", time + (6 * Day)),
                Number("SSID", Season),
                Text("SSIN", "Started"),
                Number("SSKV", 0),
                Text("SSNA", "Champions"),
                Number("SSSD", time - Day),
            ])),
        ]);
    }

    /// <summary>The CompetitiveSeasons 4 reply: the round is open. It is never empty (R-035).</summary>
    public TdfStruct State(ChampionsStanding standing, DateTimeOffset now)
    {
        var time = now.ToUnixTimeSeconds();
        return new TdfStruct(
        [
            new TdfField("SSSS", new TdfStruct(
            [
                Number("NMGP", Length(standing)),
                Number("NPVG", 0),
                Number("NROD", 0),
                Number("SCRI", Round),
                Number("SEMT", ChampionsType),
                Number("SKSV", -1),
                Number("SNRI", -1),
                Number("SPRI", -1),
                Number("SRCD", time + (6 * Day)),
                Number("SRKV", 0),
                Number("SRLD", time + (5 * Day)),
                Number("SROD", time - Day),
                Number("SRPD", time + (6 * Day)),
                Number("SSED", time + (6 * Day)),
                Number("SSID", Season),
                Number("SSKV", 0),
                Number("SSSD", time - Day),
                Number("SSST", RoundOpen),
                Number("WRNK", -1),
            ])),
        ]);
    }

    /// <summary>The CompetitiveSeasons 5 reply: the season's record.</summary>
    public static TdfStruct SeasonStats(ChampionsStanding standing) => new(Stats(standing));

    /// <summary>
    /// The CompetitiveSeasons 6 reply: the round's record. The game takes the games remaining from it
    /// and the round's MXGM of reply 2 (R-063).
    /// </summary>
    public static TdfStruct RoundStats(ChampionsStanding standing)
    {
        var run = Shown(standing);
        return new TdfStruct(
        [
            // A flag here, not the number of games.
            Number("MXGM", 0),
            Number("SRID", Round),
            Number("SSCP", 0),
            Number("SSES", 1),
            Messages("SSGH"),
            Number("SSLO", run?.Losses ?? 0),
            Number("SSOL", 0),
            Number("SSPP", 0),
            Number("SSRA", 0),
            Number("SSWI", run?.Wins ?? 0),
        ]);
    }

    /// <summary>The CompetitiveSeasons 12 reply: the record of the one season.</summary>
    public static TdfStruct SeasonStatsList(ChampionsStanding standing) => new(
    [
        Messages("SSLI", new TdfStruct(
        [
            .. Stats(standing).TakeWhile(f => f.Tag != "SSLO"),
            Number("SSID", Season),
            .. Stats(standing).SkipWhile(f => f.Tag != "SSLO"),
        ])),
    ]);

    /// <summary>The CompetitiveSeasons 14 reply, for the season selection.</summary>
    public static TdfStruct Selection(DateTimeOffset now)
    {
        var time = now.ToUnixTimeSeconds();
        return new TdfStruct(
        [
            Number("IPPG", 10),
            Messages("LVSL", new TdfStruct(
            [
                Number("PRID", -1),
                Text("SEIN", "No time limit"),
                Number("SEMT", ChampionsType),
                Text("SFNA", Name),
                Number("SRID", Round),
                Number("SSED", time + (6 * Day)),
                Number("SSID", Season),
                Text("SSIN", "Started"),
                Number("SSSD", time - Day),
            ])),
            Number("PGNM", 0),
            Messages("RFSL"),
            Number("TFSE", 0),
            Number("TLSE", 1),
            Number("TUSE", 0),
            Messages("UPSL"),
        ]);
    }

    /// <summary>The 1021 reply: the season is listed, and so playable, only while a run is open.</summary>
    public static TdfStruct Qualifier(ChampionsStanding standing) => new(
    [
        standing.Open is null
            ? Messages("CSQS")
            // QV 0 would open the qualification popup, which was never tried.
            : Messages("CSQS", new TdfStruct([Number("QV", 1), Number("SID", Season)])),
    ]);

    /// <summary>The 1017 reply: no reward is listed; what an entry holds is untried.</summary>
    public static TdfStruct Rewards() => new([Messages("INFO")]);

    /// <summary>
    /// The 1018 reply: one entry for each asked season, without requirements. An empty list crashes
    /// the game (R-064), so a request that names none gets our season.
    /// </summary>
    public static TdfStruct Eligibility(TdfStruct request)
    {
        var asked = (request.Fields.FirstOrDefault(f => f.Tag == "TPRS")?.Value as TdfList)?.Items
            .OfType<TdfStruct>()
            .Select(a => (Round: Integer(a, "RID"), Season: Integer(a, "SID"), Tournament: Integer(a, "TID")))
            .ToList();
        if (asked is not { Count: > 0 })
        {
            asked = [(-1, Season, 0)];
        }

        return new TdfStruct(
        [
            Messages("ELBL",
            [
                .. asked.Select(a => new TdfStruct(
                [
                    Messages("CARD"),
                    Messages("PACK"),
                    Number("RID", a.Round),
                    Number("SID", a.Season),
                    Number("TID", a.Tournament),
                    Messages("TPRS"),
                ])),
            ]),
        ]);
    }

    /// <summary>
    /// The Util 12 reply: one user setting, the last round of the season whose summary was shown, as
    /// if the run's round had been. Without it the hub opens its season summary by itself once a
    /// match of the run is played, and the game crashed there (T-177; binary 0x433abc8, 0x432f6b0).
    /// </summary>
    public static TdfStruct UserSettings() => new(
    [
        new TdfField("SMAP", new TdfMap(
            TdfType.Text,
            TdfType.Text,
            [(new TdfText(Words($"compseason{Season}")), new TdfText(Words($"{Round}")))])),
    ]);

    // The open run; with none, the one that ended last, so that the end screens show its record.
    private static ChampionsRun? Shown(ChampionsStanding standing) =>
        standing.Open ?? (standing.Ended.Count == 0 ? null : standing.Ended[^1]);

    private int Length(ChampionsStanding standing) => Shown(standing)?.Length ?? rules.RunMatches;

    private static TdfField[] Stats(ChampionsStanding standing)
    {
        var run = Shown(standing);
        // A run counts anything but a win as a loss: there is no separate overtime number.
        return
        [
            Number("SSES", 1),
            Number("SSLO", run?.Losses ?? 0),
            Number("SSOL", 0),
            Number("SSPO", 0),
            Number("SSRA", 0),
            Number("SSWI", run?.Wins ?? 0),
        ];
    }

    private string Qualifying(ChampionsStanding standing)
    {
        if (standing.Open is { } run)
        {
            return Words($"Run {run.Number}: {run.Wins} won, {run.Losses} lost, {run.Length - run.Played} to play.");
        }

        var last = standing.Ended.Count == 0 ? null : standing.Ended[^1];
        var ended = last?.Reward is { } paid
            ? Words($"Run {last.Number} ended: {last.Wins} won, {last.Losses} lost, paid {Pays(paid)}. ")
            : "";
        var wins = rules.QualifyModes is [72] ? "Squad Battles" : "qualifying";
        var matches = rules.QualifyWins == 1 ? "match" : "matches";
        return ended + Words(
            $"Win {rules.QualifyWins} {wins} {matches} to open a run: {standing.QualifyingWins} of {rules.QualifyWins} so far.");
    }

    private string About(ChampionsStanding standing)
    {
        var rewards = standing.Open?.Rewards ?? rules.Rewards;
        return Qualifying(standing)
            + Words($" A run is {rewards.Count - 1} matches against the CPU; a match you quit is a loss.")
            + " Paid at the end, by wins: "
            + string.Join("; ", rewards.Select((reward, wins) => Words($"{wins}: {Pays(reward)}")))
            + ".";
    }

    private static string Pays(ChampionsReward reward) => reward.Packs.Count == 0
        ? Words($"{reward.Coins} coins")
        : Words($"{reward.Coins} coins and {reward.Packs.Count} pack{(reward.Packs.Count == 1 ? "" : "s")}");

    private static string Words(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static long Integer(TdfStruct message, string tag) =>
        message.Fields.FirstOrDefault(f => f.Tag == tag)?.Value is TdfInteger number ? number.Value : 0;

    private static TdfField Number(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfField Text(string tag, string value) => new(tag, new TdfText(value));

    private static TdfField Messages(string tag, params TdfStruct[] items) =>
        new(tag, new TdfList(TdfType.Message, items.Cast<TdfValue>().ToList()));
}
