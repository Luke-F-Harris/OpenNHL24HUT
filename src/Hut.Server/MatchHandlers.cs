using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Opponents;
using Hut.Core.Starter;
using Hut.Core.Strength;
using Hut.Data;

namespace Hut.Server;

/// <summary>
/// A played match (T-119, R-040): its registration, its result and its end (design 3.6, REQ-020,
/// REQ-031). The game registers a match (HutGameModes 2188/8) and gets our number for it; the
/// match is then open in club.db. Only the offline game report (GameReporting 28/2) carries a
/// score: it is recorded into the open match, once, with the outcome's reward. A match that ends
/// without one, by quitting (2188/9), by the next registration or, for a ranked mode, by the next
/// sign-in, records nothing if its mode is unranked and an abandoned loss if it is ranked. The
/// start of play (CardHouse 305) and the cards' numbers at the end (406) get empty successes and
/// are not read. The two requests of the post-game screens (4004, 1101) are always answered with
/// success: a refused 4004 is likely to end the screens in an error popup (R-040 section 5).
/// A Rivals match names no opponent: it is the one of the Rivals game it is played in (T-150,
/// R-051). Its result is not recorded yet (T-151).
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

    /// <param name="config">The Blaze settings.</param>
    /// <param name="matches">The kind of each mode and the rewards (config section matches).</param>
    /// <param name="starterRules">The starter squad rules, which the opponents are made with; the shipped ones if null.</param>
    /// <param name="catalogPath">catalog.db; without a path no match is stored.</param>
    /// <param name="store">The club database; without one no match is stored.</param>
    /// <param name="strength">The weights of an opponent's overall rating; the shipped ones if null.</param>
    /// <param name="rivalsOpponent">
    /// The opponent of the Rivals game of that number (T-150); without it no Rivals match is stored.
    /// </param>
    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(
        BlazeConfig config,
        MatchConfig matches,
        StarterSquadConfig? starterRules = null,
        string? catalogPath = null,
        ClubStore? store = null,
        StrengthWeights? strength = null,
        Func<long, Opponent?>? rivalsOpponent = null)
    {
        var starter = starterRules ?? StarterSquadConfig.Default;
        var weights = strength ?? StrengthWeights.Default;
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
                var earlier = Describe(store.EndOpenMatch());
                var mode = Integer(request.Body, "GMOD");
                if (mode is < 0 or > int.MaxValue || !matches.RankedByMode.TryGetValue((int)mode, out var ranked))
                {
                    return Refused($"matches of mode {mode} are not stored (matches.mode_kinds){earlier}");
                }

                Opponent opponent;
                long place = 0;
                if (mode == MatchConfig.RivalsMode)
                {
                    // Rivals names no opponent (EVID 0): it is the one of the game's setup (R-051).
                    var game = Integer(request.Body, "GMID");
                    if (rivalsOpponent?.Invoke(game) is not { } matched)
                    {
                        return Refused($"no Rivals game {game} with a CPU opponent is open{earlier}");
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
                return new BlazeReply(
                    MatchReplies.Registered(id),
                    Note: $"match {id} is open, {(ranked ? "ranked" : "unranked")}, against "
                    + (mode == MatchConfig.RivalsMode ? "the Rivals opponent" : $"opponent {place}") + $"{earlier} (T-119)");
            },
            [(CardHouseHandlers.Component, PlayGame)] = _ => new BlazeReply(
                Note: "the game starts to play: an empty success (R-040)"),
            // The cards with their numbers of the match. A shootout's goals are in none of them, and
            // season numbers are not kept: nothing is read (R-040 section 4).
            [(CardHouseHandlers.Component, ChangePlayers)] = _ => new BlazeReply(
                Note: "the cards after the match: an empty success, nothing recorded from it (R-040)"),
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

                var recording = store.RecordResult(result, matches.Rewards);
                if (recording.Kind == RecordingKind.OtherOpponent)
                {
                    return Refused(
                        $"the report names opponent {result.OpponentPlace}, the open match {recording.Match!.Id} "
                        + $"is against opponent {recording.Match.Started.Opponent.Place}");
                }

                var match = recording.Match?.Id ?? 0;
                return new BlazeReply(
                    Note: recording.Kind switch
                    {
                        RecordingKind.Recorded =>
                            $"the result of match {match} is recorded: {result.Score.For} to {result.Score.Against}, "
                            + $"{recording.Match!.Reward} coins (R-040, T-119)",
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
                        : $"an empty success{Describe(ended)} (T-119)");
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
    /// that still comes can be recorded. Never fails the sign-in.
    /// </summary>
    /// <returns>A note for the protocol log; null when nothing happened.</returns>
    public static string? SessionBegins(ClubStore? store)
    {
        try
        {
            return store?.EndOpenMatch(rankedOnly: true) is { } ended ? $"a new session{Describe(ended)} (T-119)" : null;
        }
        catch (ClubStoreException e)
        {
            return $"a new session, but an open match could not be ended: {e.Message}";
        }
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
