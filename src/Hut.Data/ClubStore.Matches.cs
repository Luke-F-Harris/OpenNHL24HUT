using System.Globalization;
using System.Text.Json;
using Hut.Core.Matches;
using Hut.Core.Milestones;
using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>
/// The matches of the club (T-119; design 3.6, REQ-020, REQ-031). A match is open from its start
/// until its result is recorded or it ends without one; one is open at a time, and it is kept in the
/// file, so a restart of the server keeps it. A result is recorded in one transaction with its
/// reward: the match, a ledger row and the coins.
/// </summary>
public sealed partial class ClubStore
{
    private const string MatchRewardKind = "match_reward";
    private const string MatchReference = "match";

    private const string MatchColumns =
        "id, mode, ranked, state, seed, opponent_json, difficulty, period_length, home, started_at, "
        + "finished_at, score_for, score_against, overtime, shootout, outcome, reward";

    /// <summary>The open match, or null.</summary>
    /// <exception cref="ClubStoreException">The database cannot be read.</exception>
    public SavedMatch? OpenMatch() => Guard(() =>
    {
        using var connection = Connect();
        return OpenRow(connection, null);
    });

    /// <summary>Stores a new open match, ending any open one without a result first, in one transaction.</summary>
    /// <returns>The new match's number, higher than any given before.</returns>
    /// <exception cref="ClubStoreException">There is no club, or it could not be written; nothing changed.</exception>
    public long StartMatch(NewMatch match) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using (var club = Command(connection, "SELECT COUNT(*) FROM club"))
        {
            club.Transaction = transaction;
            if ((long)club.ExecuteScalar()! == 0)
            {
                throw new ClubStoreException("There is no club to play a match.");
            }
        }

        if (OpenRow(connection, transaction) is { } earlier)
        {
            End(connection, transaction, earlier);
        }

        Run(
            connection,
            transaction,
            "INSERT INTO \"match\" (mode, ranked, state, seed, opponent_json, difficulty, period_length, home, started_at) "
            + "VALUES ($mode, $ranked, 'started', $seed, $opponent, $difficulty, $period, $home, $at)",
            ("$mode", match.Mode),
            ("$ranked", match.Ranked ? 1 : 0),
            ("$seed", match.Seed),
            ("$opponent", JsonSerializer.Serialize(match.Opponent)),
            ("$difficulty", match.Difficulty),
            ("$period", match.PeriodLength),
            ("$home", match.Home ? 1 : 0),
            ("$at", Now()));
        using var last = Command(connection, "SELECT last_insert_rowid()");
        last.Transaction = transaction;
        var id = (long)last.ExecuteScalar()!;
        transaction.Commit();
        return id;
    });

    /// <summary>
    /// Ends the open match without a result (REQ-031): a ranked one becomes an abandoned loss with
    /// no reward; of an unranked one nothing is kept. The coins do not change.
    /// </summary>
    /// <param name="id">Only if the open match has this number.</param>
    /// <param name="rankedOnly">Only if the open match is ranked.</param>
    /// <returns>What was done; null when no such match is open.</returns>
    /// <exception cref="ClubStoreException">It could not be written; nothing changed.</exception>
    public EndedMatch? EndOpenMatch(long? id = null, bool rankedOnly = false) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        if (OpenRow(connection, transaction) is not { } open
            || (id is { } wanted && wanted != open.Id)
            || (rankedOnly && !open.Started.Ranked))
        {
            return null;
        }

        End(connection, transaction, open);
        transaction.Commit();
        return new EndedMatch(open.Id, open.Started.Ranked);
    });

    /// <summary>
    /// Records a reported result into the open match, once: the score and outcome, a ledger row of
    /// the outcome's reward and the coins, all in one transaction. A report recorded before, a
    /// report while no match is open, and one naming another opponent change nothing. With
    /// <paramref name="milestones"/> the match is also added to the milestones, in the same
    /// transaction (T-166, REQ-026).
    /// </summary>
    /// <exception cref="ClubStoreException">
    /// The score is level, or the database could not be written; nothing changed.
    /// </exception>
    public Recording RecordResult(MatchResult result, MatchRewards rewards, MilestoneCounting? milestones = null) => Guard(() =>
    {
        if (result.Score.For == result.Score.Against)
        {
            throw new ClubStoreException("A level score is no result.");
        }

        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        var before = ReadMatches(connection, transaction, "WHERE report_hash = $hash", ("$hash", result.Hash));
        if (before.Count > 0)
        {
            return new Recording(RecordingKind.Repeated, before[0]);
        }

        if (OpenRow(connection, transaction) is not { } open)
        {
            return new Recording(RecordingKind.NoOpenMatch, null);
        }

        if (open.Started.Opponent.Place != result.OpponentPlace)
        {
            return new Recording(RecordingKind.OtherOpponent, open);
        }

        var outcome = result.Score.Outcome;
        var reward = rewards.For(outcome);
        var now = Now();
        Run(
            connection,
            transaction,
            "UPDATE \"match\" SET state = 'finished', finished_at = $at, score_for = $for, score_against = $against, "
            + "overtime = $overtime, shootout = $shootout, outcome = $outcome, reward = $reward, report_hash = $hash "
            + "WHERE id = $id",
            ("$at", now),
            ("$for", result.Score.For),
            ("$against", result.Score.Against),
            ("$overtime", result.Score.Overtime ? 1 : 0),
            ("$shootout", result.Score.Shootout ? 1 : 0),
            ("$outcome", Written(outcome)),
            ("$reward", reward),
            ("$hash", result.Hash),
            ("$id", open.Id));
        Book(connection, transaction, MatchRewardKind, reward, MatchReference, open.Id, $"match reward: {Written(outcome)}");
        var recorded = ReadMatches(connection, transaction, "WHERE id = $id", ("$id", open.Id))[0];
        if (milestones is not null)
        {
            AddToMilestones(
                connection,
                transaction,
                open.Id,
                MilestoneCounter.Count(milestones.Config, new MatchFacts(open.Started.Mode, result.Score, milestones.Assists)));
        }

        transaction.Commit();
        return new Recording(RecordingKind.Recorded, recorded);
    });

    private static SavedMatch? OpenRow(SqliteConnection connection, SqliteTransaction? transaction) =>
        ReadMatches(connection, transaction, "WHERE state = 'started'").SingleOrDefault();

    private void End(SqliteConnection connection, SqliteTransaction transaction, SavedMatch open)
    {
        if (open.Started.Ranked)
        {
            Run(
                connection,
                transaction,
                "UPDATE \"match\" SET state = 'abandoned', outcome = 'loss', finished_at = $at WHERE id = $id",
                ("$at", Now()),
                ("$id", open.Id));
        }
        else
        {
            // REQ-031: no result is recorded. The number is not given again (AUTOINCREMENT).
            Run(connection, transaction, "DELETE FROM \"match\" WHERE id = $id", ("$id", open.Id));
        }
    }

    private static List<SavedMatch> ReadMatches(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string where = "",
        params (string Name, object Value)[] values)
    {
        using var command = Command(connection, $"SELECT {MatchColumns} FROM \"match\" {where} ORDER BY id");
        command.Transaction = transaction;
        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value);
        }

        using var reader = command.ExecuteReader();
        var matches = new List<SavedMatch>();
        DateTimeOffset At(int column) => DateTimeOffset.Parse(reader.GetString(column), CultureInfo.InvariantCulture);
        while (reader.Read())
        {
            var id = reader.GetInt64(0);
            MatchOpponent opponent;
            try
            {
                opponent = JsonSerializer.Deserialize<MatchOpponent>(reader.GetString(5))
                    ?? throw new ClubStoreException($"Match {id} of the club names no opponent.");
            }
            catch (JsonException e)
            {
                throw new ClubStoreException($"The opponent of match {id} of the club cannot be read.", e);
            }

            matches.Add(new SavedMatch(
                id,
                new NewMatch(
                    reader.GetInt32(1),
                    reader.GetInt64(2) == 1,
                    opponent,
                    reader.GetInt32(4),
                    reader.GetInt64(6),
                    reader.GetInt64(7),
                    reader.GetInt64(8) == 1),
                Enum.Parse<MatchState>(reader.GetString(3), ignoreCase: true),
                At(9),
                reader.IsDBNull(10) ? null : At(10),
                reader.IsDBNull(11)
                    ? null
                    : new MatchScore(reader.GetInt32(11), reader.GetInt32(12), reader.GetInt64(13) == 1, reader.GetInt64(14) == 1),
                reader.IsDBNull(15) ? null : ReadOutcome(reader.GetString(15)),
                reader.GetInt64(16)));
        }

        return matches;
    }

    private static string Written(MatchOutcome outcome) => outcome switch
    {
        MatchOutcome.Win => "win",
        MatchOutcome.Loss => "loss",
        _ => "overtime_loss",
    };

    private static MatchOutcome ReadOutcome(string outcome) => outcome switch
    {
        "win" => MatchOutcome.Win,
        "loss" => MatchOutcome.Loss,
        _ => MatchOutcome.OvertimeLoss,
    };
}
