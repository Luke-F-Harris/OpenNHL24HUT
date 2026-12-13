using System.Security.Cryptography;
using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Matches;
using Hut.Core.Milestones;
using Hut.Core.Opponents;
using Hut.Core.Packs;
using Hut.Core.Rivals;
using Hut.Core.Starter;
using Hut.Core.Strength;
using Hut.Data;

namespace Hut.Server;

/// <summary>
/// A played match (T-119, R-040): its registration, its result and its end (design 3.6, REQ-020,
/// REQ-031). The game registers a match (HutGameModes 2188/8) and gets our number for it; the
/// match is then open in club.db. The offline game report (GameReporting 28/2) carries a score: it
/// is recorded into the open match, once, with the outcome's reward. A match that ends without a
/// result, by quitting (2188/9), by the next registration or, for a ranked mode, by the next
/// sign-in, records nothing if its mode is unranked and an abandoned loss if it is ranked. The
/// start of play (CardHouse 305) gets an empty success. The two requests of the post-game screens
/// (4004, 1101) are always answered with success: a refused 4004 is likely to end the screens in
/// an error popup (R-040 section 5).
/// A Rivals match names no opponent: it is the one of the Rivals game it is played in (T-150,
/// R-051). It sends no game report (T-151, R-055): its score is read from the cards the game sends
/// at the end (CardHouse 406), the result is stored and counted on the ladder, and the game is then
/// told it was removed from the Rivals game, which it waits for. For other modes 406 is not read.
/// A Champions match (T-178, R-065) goes the way of a Rivals one; it is entered on the open run of
/// ADR-0012 at its start and counted there, never on the ladder.
/// </summary>
public static class MatchHandlers
{
    public const ushort HutGameModes = 2188;
    public const ushort MatchRegisterStart = 8;
    public const ushort MatchRegisterFinish = 9;
    public const ushort PlayGame = 305;
    public const ushort ChangePlayers = 406;
    public const ushort GetGameRewards = 1101;
    public const ushort GetSquadBattlesMatchInfo = 4004;
    public const ushort GameReporting = 28;
    public const ushort SubmitOfflineGameReport = 2;
    public const ushort ResultNotification = 114;

    // The request the game sends when the end screens of a Rivals match are due, and at every
    // pause (R-055). It keeps its default reply.
    public const ushort EndScreensRequest = 4;

    /// <param name="config">The Blaze settings.</param>
    /// <param name="matches">The kind of each mode and the rewards (config section matches).</param>
    /// <param name="starterRules">The starter squad rules, which the opponents are made with; the shipped ones if null.</param>
    /// <param name="catalogPath">catalog.db; without a path no match is stored.</param>
    /// <param name="store">The club database; without one no match is stored.</param>
    /// <param name="strength">The weights of an opponent's overall rating; the shipped ones if null.</param>
    /// <param name="rivalsGames">
    /// The game groups, which know the opponent of a Rivals game (T-150) and send the removal at
    /// its end (T-151); without them no Rivals match is stored.
    /// </param>
    /// <param name="ladder">The Rivals ladder, which counts the matches (T-152); none if null.</param>
    /// <param name="milestones">The milestones, which every recorded match is added to (T-166); none if null.</param>
    /// <param name="champions">The Champions runs, which count their matches (T-178); none if null.</param>
    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(
        BlazeConfig config,
        MatchConfig matches,
        StarterSquadConfig? starterRules = null,
        string? catalogPath = null,
        ClubStore? store = null,
        StrengthWeights? strength = null,
        GameManagerHandlers.Groups? rivalsGames = null,
        RivalsLadder? ladder = null,
        MilestoneConfig? milestones = null,
        ChampionsRuns? champions = null)
    {
        var starter = starterRules ?? StarterSquadConfig.Default;
        var weights = strength ?? StrengthWeights.Default;
        MilestoneCounting? Counting(int assists) => milestones is null ? null : new MilestoneCounting(milestones, assists);
        BlazeReply Refused(string why) => new(ErrorCode: matches.RefusalErrorCode, Note: $"refused: {why} (T-119)");
        return new()
        {
            [(HutGameModes, MatchRegisterStart)] = request =>
            {
                if (store?.Load() is null || catalogPath is null)
                {
                    return new BlazeReply(Declined: true);
                }

                // A new match starts, so one still open has no result any more (REQ-031).
                var earlier = Describe(store.EndOpenMatch()) + CountOnLadder(store, ladder) + CountOnRun(champions);
                var mode = Integer(request.Body, "GMOD");
                if (mode is < 0 or > int.MaxValue || !matches.RankedByMode.TryGetValue((int)mode, out var ranked))
                {
                    return Refused($"matches of mode {mode} are not stored (matches.mode_kinds){earlier}");
                }

                Opponent opponent;
                long place = 0;
                if (FromCards(mode))
                {
                    // Rivals names no opponent (EVID 0): it is the one of the game's setup (R-051).
                    var game = Integer(request.Body, "GMID");
                    var ofChampions = mode == MatchConfig.ChampionsMode;
                    if (rivalsGames?.RivalsOpponentOf(game, ofChampions) is not { } matched)
                    {
                        return Refused(
                            $"no {(ofChampions ? "Champions" : "Rivals")} game {game} with a CPU opponent is open{earlier}");
                    }

                    opponent = matched;
                }
                else
                {
                    // The game names the opponent by its place in the list of opponents (R-040 section 2).
                    var listed = OpponentSquads.Generate(
                        CatalogReader.Open(catalogPath).Players(), starter, config.SquadBattles, weights);
                    place = Integer(request.Body, "EVID");
                    if (place < 1 || place > listed.Count)
                    {
                        return Refused($"no opponent is listed at place {place}{earlier}");
                    }

                    opponent = listed[(int)place - 1];
                }

                var id = store.StartMatch(new NewMatch(
                    (int)mode,
                    ranked,
                    new MatchOpponent(
                        (int)place,
                        opponent.UserId,
                        opponent.Club.Name,
                        opponent.Club.Abbreviation,
                        opponent.Overall,
                        opponent.Cards.Select(c => c.Player.GameId).ToList()),
                    opponent.Seed,
                    Integer(request.Body, "DIFF"),
                    Integer(request.Body, "PDLN"),
                    Integer(request.Body, "USHM") != 0));
                var run = mode == MatchConfig.ChampionsMode ? EnterRun(champions, id) : "";
                return new BlazeReply(
                    MatchReplies.Registered(id),
                    Note: $"match {id} is open, {(ranked ? "ranked" : "unranked")}, against "
                    + (FromCards(mode) ? "a generated opponent" : $"opponent {place}") + $"{run}{earlier} (T-119)");
            },
            [(CardHouseHandlers.Component, PlayGame)] = _ => new BlazeReply(
                Note: "the game starts to play: an empty success (R-040)"),
            // The cards with their numbers of the match, at its end or when it is quit. Only a
            // Rivals match is read from them: the others send a report with the score (R-040).
            // Season numbers are not kept.
            [(CardHouseHandlers.Component, ChangePlayers)] = request =>
            {
                // First, so that the game is let go even if the result cannot be stored.
                rivalsGames?.MatchIsOver();
                if (store?.Load() is null || store.OpenMatch() is not { } open || !FromCards(open.Started.Mode))
                {
                    return new BlazeReply(
                        Note: "the cards after the match: an empty success, nothing recorded from it (R-040)");
                }

                if (Integer(request.Body, "UID") != config.Login.BlazeId || Cards(request.Body) is not { } cards)
                {
                    return new BlazeReply(
                        Note: $"cards that cannot be read: an empty success, match {open.Id} stays open (T-151)");
                }

                if (RivalsResult.Read(cards, matches.RivalsFinishedAfterSeconds) is not { } score)
                {
                    var ended = Describe(store.EndOpenMatch(open.Id));
                    return new BlazeReply(
                        Note: $"cards of a match that was not played out{ended}{CountOnLadder(store, ladder)}"
                        + $"{CountOnRun(champions)} (T-151)");
                }

                // The match number makes the bytes of two matches differ.
                var hash = $"{(open.Started.Mode == MatchConfig.ChampionsMode ? "champions" : "rivals")} {open.Id} {Convert.ToHexString(SHA256.HashData(request.Frame.Body.Span))}";
                var recording = store.RecordResult(
                    new MatchResult(hash, open.Started.Opponent.Place, score),
                    matches.Rewards,
                    Counting(RivalsResult.Assists(cards)));
                return new BlazeReply(
                    Note: $"the result of match {open.Id} from the cards: {score.For} to {score.Against}"
                    + $"{(score.Shootout ? " after a shootout" : score.Overtime ? " after overtime" : "")}, "
                    + $"{recording.Match?.Reward} coins{CountOnLadder(store, ladder)}{CountOnRun(champions)} (R-055, T-151)");
            },
            [(ContentReporterHandlers.Component, EndScreensRequest)] = _ => new BlazeReply(
                Declined: true,
                Notifications: rivalsGames?.RemovalForEndScreens() is { } removal ? [removal] : null),
            [(GameReporting, SubmitOfflineGameReport)] = request =>
            {
                if (MatchReport.Read(request.Body, request.Frame.Body.Span, config.Login.BlazeId, out var why) is not { } result)
                {
                    return Refused(why);
                }

                if (store?.Load() is null)
                {
                    return Refused("there is no club");
                }

                var recording = store.RecordResult(result, matches.Rewards, Counting(0));
                if (recording.Kind == RecordingKind.OtherOpponent)
                {
                    return Refused(
                        $"the report names opponent {result.OpponentPlace}, the open match {recording.Match!.Id} "
                        + $"is against opponent {recording.Match.Started.Opponent.Place}");
                }

                // A Squad Battles win may have opened a Champions run.
                var runs = CountOnRun(champions);
                var match = recording.Match?.Id ?? 0;
                return new BlazeReply(
                    Note: recording.Kind switch
                    {
                        RecordingKind.Recorded =>
                            $"the result of match {match} is recorded: {result.Score.For} to {result.Score.Against}, "
                            + $"{recording.Match!.Reward} coins{runs} (R-040, T-119)",
                        RecordingKind.Repeated => $"this report of match {match} was recorded before: nothing changes (REQ-031)",
                        _ => "no match is open: nothing changes (REQ-031)",
                    },
                    Notifications:
                    [
                        new(GameReporting, ResultNotification, nameof(ResultNotification),
                            MatchReplies.ResultNotification(match, MatchReport.ReportNumber(request.Body))),
                    ]);
            },
            // The game sends it for a quit match and, after a finished one, when a report of it
            // failed; it holds no score (R-040 sections 6 and 7).
            [(HutGameModes, MatchRegisterFinish)] = request =>
            {
                var ended = store?.EndOpenMatch(Integer(request.Body, "ID"));
                return new BlazeReply(
                    Note: ended is null
                        ? "not the open match: an empty success, nothing changes (T-119)"
                        : $"an empty success{Describe(ended)}{CountOnLadder(store, ladder)}{CountOnRun(champions)} (T-119)");
            },
            // BID is the opponent's place, not a match number.
            [(CardHouseHandlers.Component, GetSquadBattlesMatchInfo)] = request => new BlazeReply(
                MatchReplies.SquadBattlesMatch(config.SquadBattles, Integer(request.Body, "BID")),
                Note: "the post-game Squad Battles screen: no battle points, the ranks from the settings (R-040)"),
            [(CardHouseHandlers.Component, GetGameRewards)] = request =>
            {
                var id = Integer(request.Body, "GMID");
                SavedClub? club = null;
                var unread = "";
                try
                {
                    club = store?.Load();
                }
                catch (ClubStoreException e)
                {
                    // Still a success: what a refusal does here is unknown.
                    unread = $", the club could not be read: {e.Message}";
                }

                return club?.Matches.FirstOrDefault(m => m.Id == id && m.State == MatchState.Finished) is { } match
                    ? new BlazeReply(
                        MatchReplies.Rewards(id, match.Reward, club.Coins),
                        Note: $"the {match.Reward} coins match {id} credited (R-040, T-119)")
                    : new BlazeReply(
                        MatchReplies.Rewards(id, 0, 0), Note: $"no recorded result of match {id}: no coins{unread} (T-119)");
            },
        };
    }

    /// <summary>
    /// What a new sign-in does to the matches (REQ-031): a ranked match still open becomes an
    /// abandoned loss. An unranked one stays open until the next match starts, so that a report
    /// that still comes can be recorded. A Rivals match that ended and is not on the ladder yet is
    /// counted, and so is a Champions match on its run. Never fails the sign-in.
    /// </summary>
    /// <returns>A note for the protocol log; null when nothing happened.</returns>
    public static string? SessionBegins(
        ClubStore? store, RivalsLadder? ladder = null, ChampionsRuns? champions = null)
    {
        try
        {
            var ended = Describe(store?.EndOpenMatch(rankedOnly: true));
            var counted = CountOnLadder(store, ladder) + (ended.Length > 0 ? CountOnRun(champions) : "");
            return ended.Length + counted.Length > 0 ? $"a new session{ended}{counted} (T-119)" : null;
        }
        catch (ClubStoreException e)
        {
            return $"a new session, but an open match could not be ended: {e.Message}";
        }
    }

    // The modes whose matches the game makes itself and reports by the cards (R-051, R-065).
    private static bool FromCards(long mode) => mode is MatchConfig.RivalsMode or MatchConfig.ChampionsMode;

    // Puts the just started match on the open run.
    private static string EnterRun(ChampionsRuns? champions, long matchId) => OnRuns(
        champions,
        runs => runs.Enter(matchId) == ChampionsEntry.Entered ? ", on the Champions run" : ", on no Champions run");

    // Counts every ended match of the run not counted yet, once, pays a finished run and opens an
    // earned one (ADR-0012).
    private static string CountOnRun(ChampionsRuns? champions) => OnRuns(
        champions,
        runs => runs.Standing().Open is { } open
            ? $", Champions run {open.Number}: {open.Wins} won, {open.Losses} lost of {open.Length}"
            : "");

    // A failure is only noted: the next call tries again.
    private static string OnRuns(ChampionsRuns? champions, Func<ChampionsRuns, string> call)
    {
        try
        {
            return champions is null ? "" : call(champions);
        }
        catch (Exception e) when (e is ClubStoreException or CatalogReadException or PackDrawException)
        {
            return $", the Champions run could not be updated: {e.Message}";
        }
    }

    // Counts the newest ended Rivals match on the ladder, and with it any earlier one that was
    // missed; one counted before changes nothing. A failure is only noted: the next call tries again.
    private static string CountOnLadder(ClubStore? store, RivalsLadder? ladder)
    {
        if (ladder is null)
        {
            return "";
        }

        try
        {
            var last = store?.Load()?.Matches.LastOrDefault(
                m => m.State != MatchState.Started && m.Started.Ranked && m.Started.Mode == MatchConfig.RivalsMode);
            if (last is null)
            {
                return "";
            }

            var applied = ladder.Apply(
                last.Id,
                last.State == MatchState.Abandoned ? LadderResult.Abandoned
                : last.Outcome switch
                {
                    MatchOutcome.Win => LadderResult.Win,
                    MatchOutcome.OvertimeLoss => LadderResult.OvertimeLoss,
                    _ => LadderResult.RegulationLoss,
                });
            return applied.Kind == LadderApplicationKind.Applied
                ? $", match {last.Id} counted on the ladder: Division {applied.Standing.Division}, "
                    + $"{applied.Standing.Points} points"
                    + string.Concat(applied.Closed.Select(p => $", period {p.Period} ended, {p.Reward.Coins} coins"))
                : "";
        }
        catch (Exception e) when (e is ClubStoreException or CatalogReadException or PackDrawException)
        {
            return $", not counted on the ladder yet: {e.Message}";
        }
    }

    // The cards of a 406 with their positions and numbers; null if the request holds none.
    private static List<CardNumbers>? Cards(TdfStruct body)
    {
        if (body.Fields.FirstOrDefault(f => f.Tag == "CARD")?.Value is not TdfList { Items.Count: > 0 } list)
        {
            return null;
        }

        var cards = new List<CardNumbers>();
        foreach (var item in list.Items)
        {
            if (item is not TdfStruct card
                || card.Fields.FirstOrDefault(f => f.Tag == "STAT")?.Value is not TdfList stats)
            {
                return null;
            }

            cards.Add(new CardNumbers(
                Integer(card, "POSI"), stats.Items.Select(s => (s as TdfInteger)?.Value ?? 0).ToList()));
        }

        return cards;
    }

    private static string Describe(EndedMatch? ended) => ended switch
    {
        null => "",
        { Abandoned: true } => $", ranked match {ended.Id} without a result is now an abandoned loss",
        _ => $", unranked match {ended.Id} ends without a recorded result",
    };

    // The request's number, or 0 if it names none.
    private static long Integer(TdfStruct body, string tag) =>
        body.Fields.FirstOrDefault(f => f.Tag == tag)?.Value is TdfInteger number ? number.Value : 0;
}
