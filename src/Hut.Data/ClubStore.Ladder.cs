using System.Globalization;
using System.Text.Json;
using Hut.Core.Matches;
using Hut.Core.Rivals;
using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>
/// The rows of the Rivals ladder (T-152, design 3.10, ADR-0006). A match counts once
/// (ladder_match is keyed by the match number, and match numbers are never given twice). Counting a
/// match, ending a period and paying its reward are one transaction. The rules are Hut.Core's
/// (<see cref="Ladder"/>); the server uses <see cref="RivalsLadder"/>.
/// </summary>
public sealed partial class ClubStore
{
    private const string RivalsLadderName = "rivals";
    private const string PeriodRewardKind = "period_reward";
    private const string PeriodReference = "ladder_period";

    /// <summary>The Rivals standing; <see cref="LadderState.Start"/> before the first match.</summary>
    /// <exception cref="ClubStoreException">The database cannot be read.</exception>
    public LadderState LadderStanding() => Guard(() =>
    {
        using var connection = Connect();
        return ReadStanding(connection, null);
    });

    /// <summary>As <see cref="RivalsLadder.Apply"/>.</summary>
    /// <param name="drawPack">The catalog numbers of the cards of a pack a period's reward names.</param>
    internal LadderApplication ApplyToLadder(
        long matchId, LadderResult result, LadderConfig rules, Func<int, IReadOnlyList<(int CatalogId, int Type)>> drawPack) => Guard(() =>
    {
        using var connection = Connect();
        // Takes the write lock at once, so that two callers cannot both find the match uncounted.
        using var transaction = connection.BeginTransaction();
        var standing = ReadStanding(connection, transaction);
        LadderApplication Nothing(LadderApplicationKind kind) => new(kind, standing, []);

        if (Number(connection, transaction, "SELECT 1 FROM ladder_match WHERE match_id = $id", ("$id", matchId)) is not null)
        {
            return Nothing(LadderApplicationKind.AlreadyApplied);
        }

        if (ReadMatches(connection, transaction, "WHERE id = $id", ("$id", matchId)).SingleOrDefault() is not { } match)
        {
            return Nothing(LadderApplicationKind.NoSuchMatch);
        }

        // A match of a Champions run is none of Rivals', whatever its mode (ADR-0012).
        if (!match.Started.Ranked || match.Started.Mode != rules.GameMode || IsChampionsMatch(connection, transaction, matchId))
        {
            return Nothing(LadderApplicationKind.NotRivals);
        }

        var open = match.State == MatchState.Started;
        if (!open && Counted(match) != result)
        {
            return Nothing(LadderApplicationKind.OtherResult);
        }

        // Earlier matches that ended but were never counted (the server stopped in between) come
        // first, so that the streak and the periods follow the order the matches were played in.
        var closed = new List<PeriodClose>();
        var earlier = ReadMatches(
            connection,
            transaction,
            "WHERE id < $id AND ranked = 1 AND mode = $mode AND state IN ('finished', 'abandoned') "
            + "AND id NOT IN (SELECT match_id FROM ladder_match) AND id NOT IN (SELECT match_id FROM champions_match)",
            ("$id", matchId),
            ("$mode", rules.GameMode));
        foreach (var one in earlier)
        {
            standing = CountMatch(connection, transaction, standing, one.Id, Counted(one), rules, drawPack, closed);
        }

        if (open)
        {
            CloseWith(connection, transaction, matchId, result);
        }

        standing = CountMatch(connection, transaction, standing, matchId, result, rules, drawPack, closed);
        transaction.Commit();
        return new LadderApplication(LadderApplicationKind.Applied, standing, closed);
    });

    // Ends the open match with a result, without a score or coins.
    private void CloseWith(SqliteConnection connection, SqliteTransaction transaction, long matchId, LadderResult result) =>
        Run(
            connection,
            transaction,
            "UPDATE \"match\" SET state = $state, outcome = $outcome, finished_at = $at WHERE id = $id",
            ("$state", result == LadderResult.Abandoned ? "abandoned" : "finished"),
            ("$outcome", Written(result switch
            {
                LadderResult.Win => MatchOutcome.Win,
                LadderResult.OvertimeLoss => MatchOutcome.OvertimeLoss,
                _ => MatchOutcome.Loss,
            })),
            ("$at", Now()),
            ("$id", matchId));

    // What a match that has ended counts as.
    private static LadderResult Counted(SavedMatch match) =>
        match.State == MatchState.Abandoned ? LadderResult.Abandoned
        : match.Outcome switch
        {
            MatchOutcome.Win => LadderResult.Win,
            MatchOutcome.OvertimeLoss => LadderResult.OvertimeLoss,
            _ => LadderResult.RegulationLoss,
        };

    // Writes one match into the ladder, and the end of the period if it was the period's last.
    private LadderState CountMatch(
        SqliteConnection connection,
        SqliteTransaction transaction,
        LadderState standing,
        long matchId,
        LadderResult result,
        LadderConfig rules,
        Func<int, IReadOnlyList<(int CatalogId, int Type)>> drawPack,
        List<PeriodClose> closed)
    {
        var step = Ladder.Apply(standing, result, rules);
        Run(
            connection,
            transaction,
            "INSERT INTO ladder_match (match_id, mode, period_no, result, points, at) "
            + "VALUES ($id, $mode, $period, $result, $points, $at)",
            ("$id", matchId),
            ("$mode", RivalsLadderName),
            ("$period", standing.Period),
            ("$result", Written(result)),
            ("$points", step.Points),
            ("$at", Now()));
        var next = step.State;
        Run(
            connection,
            transaction,
            "INSERT OR REPLACE INTO ladder (mode, division, points, streak, period_no, wins, losses, overtime_losses) "
            + "VALUES ($mode, $division, $points, $streak, $period, $wins, $losses, $overtime)",
            ("$mode", RivalsLadderName),
            ("$division", next.Division),
            ("$points", next.Points),
            ("$streak", next.Streak),
            ("$period", next.Period),
            ("$wins", next.Wins),
            ("$losses", next.Losses),
            ("$overtime", next.OvertimeLosses));

        if (step.Closed is { } period)
        {
            Run(
                connection,
                transaction,
                "INSERT INTO period_history (mode, period_no, division, new_division, points, wins, losses, "
                + "overtime_losses, tier, rewards_json, closed_at) VALUES ($mode, $period, $division, $new, $points, "
                + "$wins, $losses, $overtime, $tier, $reward, $at)",
                ("$mode", RivalsLadderName),
                ("$period", period.Period),
                ("$division", period.Division),
                ("$new", period.NewDivision),
                ("$points", period.Points),
                ("$wins", period.Wins),
                ("$losses", period.Losses),
                ("$overtime", period.OvertimeLosses),
                ("$tier", period.Tier),
                ("$reward", JsonSerializer.Serialize(period.Reward)),
                ("$at", Now()));
            if (period.Reward.Coins > 0)
            {
                Book(
                    connection,
                    transaction,
                    PeriodRewardKind,
                    period.Reward.Coins,
                    PeriodReference,
                    period.Period,
                    $"Rivals period {period.Period} reward: Division {period.Division}, {period.Points} points");
            }

            foreach (var pack in period.Reward.Packs)
            {
                AddUnopenedPack(connection, transaction, pack, drawPack(pack));
            }

            closed.Add(period);
        }

        return next;
    }

    private static string Written(LadderResult result) => result switch
    {
        LadderResult.Win => "win",
        LadderResult.RegulationLoss => "loss",
        LadderResult.OvertimeLoss => "overtime_loss",
        _ => "abandoned",
    };

    private static LadderResult ReadResult(string result) => result switch
    {
        "win" => LadderResult.Win,
        "loss" => LadderResult.RegulationLoss,
        "overtime_loss" => LadderResult.OvertimeLoss,
        _ => LadderResult.Abandoned,
    };

    private static LadderState ReadStanding(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = Command(
            connection,
            "SELECT division, points, streak, period_no, wins, losses, overtime_losses FROM ladder WHERE mode = $mode");
        command.Transaction = transaction;
        command.Parameters.AddWithValue("$mode", RivalsLadderName);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new LadderState(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetInt32(6))
            : LadderState.Start;
    }

    private static SavedLadder ReadLadder(SqliteConnection connection)
    {
        var matches = new List<LadderMatch>();
        using (var command = Command(
            connection, "SELECT match_id, period_no, result, points, at FROM ladder_match ORDER BY match_id"))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                matches.Add(new LadderMatch(
                    reader.GetInt64(0),
                    reader.GetInt32(1),
                    ReadResult(reader.GetString(2)),
                    reader.GetInt32(3),
                    DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture)));
            }
        }

        var periods = new List<SavedPeriod>();
        using (var command = Command(
            connection,
            "SELECT period_no, division, new_division, points, wins, losses, overtime_losses, tier, rewards_json, closed_at "
            + "FROM period_history ORDER BY period_no"))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                var number = reader.GetInt32(0);
                PeriodReward reward;
                try
                {
                    reward = JsonSerializer.Deserialize<PeriodReward>(reader.GetString(8))
                        ?? throw new ClubStoreException($"Rivals period {number} of the club names no reward.");
                }
                catch (JsonException e)
                {
                    throw new ClubStoreException($"The reward of Rivals period {number} of the club cannot be read.", e);
                }

                periods.Add(new SavedPeriod(
                    new PeriodClose(
                        number,
                        reader.GetInt32(1),
                        reader.GetInt32(2),
                        reader.GetInt32(3),
                        reader.GetInt32(4),
                        reader.GetInt32(5),
                        reader.GetInt32(6),
                        reader.GetInt32(7),
                        reward),
                    DateTimeOffset.Parse(reader.GetString(9), CultureInfo.InvariantCulture)));
            }
        }

        return new SavedLadder(ReadStanding(connection, null), matches, periods);
    }
}
