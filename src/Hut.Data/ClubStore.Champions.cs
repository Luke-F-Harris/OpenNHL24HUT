using System.Text.Json;
using Hut.Core.Champions;
using Hut.Core.Rivals;
using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>
/// The rows of the Champions runs (T-176, design 3.10, ADR-0012). champions_match names the
/// matches of a run, from their start; its result is filled in when the match is counted, once. A
/// run's wins and losses are those rows, so they always add up. The qualifying wins are read from
/// the stored matches: those after the match that ended the last run. The rules are Hut.Core's;
/// the server uses <see cref="ChampionsRuns"/>.
/// </summary>
public sealed partial class ClubStore
{
    private const string ChampionsRewardKind = "champions_reward";
    private const string ChampionsReference = "champions_run";

    internal ChampionsStanding ChampionsStanding(
        ChampionsConfig rules, Func<int, IReadOnlyList<(int CatalogId, int Type)>> drawPack) => Guard(() =>
    {
        using var connection = Connect();
        // Takes the write lock at once, so that two callers cannot both find a match uncounted.
        using var transaction = connection.BeginTransaction();
        SettleChampions(connection, transaction, rules, drawPack, []);
        var standing = ReadChampions(connection, transaction, rules);
        transaction.Commit();
        return standing;
    });

    internal ChampionsEntry EnterChampions(
        long matchId, ChampionsConfig rules, Func<int, IReadOnlyList<(int CatalogId, int Type)>> drawPack) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        if (OpenRow(connection, transaction) is not { } open || open.Id != matchId || !open.Started.Ranked)
        {
            return ChampionsEntry.NotThisMatch;
        }

        SettleChampions(connection, transaction, rules, drawPack, []);
        var run = Number(connection, transaction, "SELECT run_no FROM champions_run WHERE ended_by IS NULL");
        if (run is { } number)
        {
            Run(
                connection,
                transaction,
                "INSERT OR IGNORE INTO champions_match (match_id, run_no) VALUES ($id, $run)",
                ("$id", matchId),
                ("$run", number));
        }

        transaction.Commit();
        return run is null ? ChampionsEntry.NoRun : ChampionsEntry.Entered;
    });

    internal ChampionsApplication ApplyToChampions(
        long matchId,
        LadderResult result,
        ChampionsConfig rules,
        Func<int, IReadOnlyList<(int CatalogId, int Type)>> drawPack) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        ChampionsApplication Nothing(ChampionsApplicationKind kind) =>
            new(kind, ReadChampions(connection, transaction, rules), []);

        if (ReadMatches(connection, transaction, "WHERE id = $id", ("$id", matchId)).SingleOrDefault() is not { } match)
        {
            return Nothing(ChampionsApplicationKind.NoSuchMatch);
        }

        if (!IsChampionsMatch(connection, transaction, matchId) || match.State == MatchState.Voided)
        {
            return Nothing(ChampionsApplicationKind.NotChampions);
        }

        if (Number(
            connection, transaction, "SELECT 1 FROM champions_match WHERE match_id = $id AND result IS NOT NULL",
            ("$id", matchId)) is not null)
        {
            return Nothing(ChampionsApplicationKind.AlreadyApplied);
        }

        if (match.State == MatchState.Started)
        {
            CloseWith(connection, transaction, matchId, result);
        }
        else if (Counted(match) != result)
        {
            return Nothing(ChampionsApplicationKind.OtherResult);
        }

        var closed = new List<ChampionsRun>();
        SettleChampions(connection, transaction, rules, drawPack, closed);
        var standing = ReadChampions(connection, transaction, rules);
        transaction.Commit();
        return new ChampionsApplication(ChampionsApplicationKind.Applied, standing, closed);
    });

    // The runs as they are stored, for listing (T-179): nothing is counted, paid or opened.
    private static List<SavedChampionsRun> ReadStoredRuns(SqliteConnection connection)
    {
        using var transaction = connection.BeginTransaction(deferred: true);
        return ReadRuns(connection, transaction).Select(r =>
        {
            using var command = Command(
                connection,
                "SELECT opened_at, closed_at, ended_by FROM champions_run WHERE run_no = $run");
            command.Transaction = transaction;
            command.Parameters.AddWithValue("$run", r.Run.Number);
            using var row = command.ExecuteReader();
            row.Read();
            var opened = Time(row.GetString(0));
            DateTimeOffset? closed = row.IsDBNull(1) ? null : Time(row.GetString(1));
            long? endedBy = row.IsDBNull(2) ? null : row.GetInt64(2);

            using var list = Command(
                connection, "SELECT match_id, result FROM champions_match WHERE run_no = $run ORDER BY match_id");
            list.Transaction = transaction;
            list.Parameters.AddWithValue("$run", r.Run.Number);
            using var reader = list.ExecuteReader();
            var matches = new List<(long, string?)>();
            while (reader.Read())
            {
                matches.Add((reader.GetInt64(0), reader.IsDBNull(1) ? null : reader.GetString(1)));
            }

            return new SavedChampionsRun(r.Run, opened, closed, endedBy, matches);
        }).ToList();
    }

    private static DateTimeOffset Time(string text) =>
        DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private static bool IsChampionsMatch(SqliteConnection connection, SqliteTransaction transaction, long matchId) =>
        Number(connection, transaction, "SELECT 1 FROM champions_match WHERE match_id = $id", ("$id", matchId)) is not null;

    // Counts the run's ended matches nobody counted, paying the run if one was its last, and opens
    // a run if none is open and the stored wins have earned one.
    private void SettleChampions(
        SqliteConnection connection,
        SqliteTransaction transaction,
        ChampionsConfig rules,
        Func<int, IReadOnlyList<(int CatalogId, int Type)>> drawPack,
        List<ChampionsRun> closed)
    {
        var uncounted = ReadMatches(
            connection,
            transaction,
            "WHERE state IN ('finished', 'abandoned') "
            + "AND id IN (SELECT match_id FROM champions_match WHERE result IS NULL)");
        foreach (var match in uncounted)
        {
            CountOnRun(connection, transaction, match.Id, Counted(match), drawPack, closed);
        }

        if (Number(connection, transaction, "SELECT 1 FROM champions_run WHERE ended_by IS NULL") is null
            && rules.Earns(QualifyingWins(connection, transaction, rules)))
        {
            Run(
                connection,
                transaction,
                "INSERT INTO champions_run (length, rewards_json, opened_at) VALUES ($length, $rewards, $at)",
                ("$length", rules.RunMatches),
                ("$rewards", JsonSerializer.Serialize(rules.Rewards)),
                ("$at", Now()));
        }
    }

    private void CountOnRun(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long matchId,
        LadderResult result,
        Func<int, IReadOnlyList<(int CatalogId, int Type)>> drawPack,
        List<ChampionsRun> closed)
    {
        var run = ReadRuns(
            connection, transaction, "WHERE run_no = (SELECT run_no FROM champions_match WHERE match_id = $id)",
            ("$id", matchId)).Single().Run.Count(result);
        Run(
            connection,
            transaction,
            "UPDATE champions_match SET result = $result, counted_at = $at WHERE match_id = $id",
            ("$result", Written(result)),
            ("$at", Now()),
            ("$id", matchId));
        if (run.Reward is not { } reward)
        {
            return;
        }

        Run(
            connection,
            transaction,
            "UPDATE champions_run SET ended_by = $match, closed_at = $at WHERE run_no = $run",
            ("$match", matchId),
            ("$at", Now()),
            ("$run", run.Number));
        if (reward.Coins > 0)
        {
            Book(
                connection,
                transaction,
                ChampionsRewardKind,
                reward.Coins,
                ChampionsReference,
                run.Number,
                $"Champions run {run.Number} reward: {run.Wins} of {run.Length} won");
        }

        foreach (var pack in reward.Packs)
        {
            AddUnopenedPack(connection, transaction, pack, drawPack(pack));
        }

        closed.Add(run);
    }

    // Wins in the qualifying modes, outside runs, after the match that ended the last run.
    private static int QualifyingWins(SqliteConnection connection, SqliteTransaction transaction, ChampionsConfig rules)
    {
        var modes = rules.QualifyModes.Select((mode, at) => ($"$mode{at}", (object)mode)).ToArray();
        return (int)Number(
            connection,
            transaction,
            "SELECT COUNT(*) FROM \"match\" WHERE state = 'finished' AND outcome = 'win' "
            + $"AND mode IN ({string.Join(", ", modes.Select(m => m.Item1))}) "
            + "AND id > (SELECT COALESCE(MAX(ended_by), 0) FROM champions_run) "
            + "AND id NOT IN (SELECT match_id FROM champions_match)",
            modes)!.Value;
    }

    private static ChampionsStanding ReadChampions(
        SqliteConnection connection, SqliteTransaction transaction, ChampionsConfig rules)
    {
        var runs = ReadRuns(connection, transaction);
        var open = runs.SingleOrDefault(r => !r.Ended).Run;
        return new ChampionsStanding(
            open,
            open is null ? QualifyingWins(connection, transaction, rules) : 0,
            runs.Where(r => r.Ended).Select(r => r.Run).ToList());
    }

    private static List<(ChampionsRun Run, bool Ended)> ReadRuns(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string where = "",
        params (string Name, object Value)[] values)
    {
        using var command = Command(
            connection,
            "SELECT run_no, length, "
            + "(SELECT COUNT(*) FROM champions_match m WHERE m.run_no = r.run_no AND m.result = 'win'), "
            + "(SELECT COUNT(*) FROM champions_match m WHERE m.run_no = r.run_no AND m.result <> 'win'), "
            + $"rewards_json, ended_by FROM champions_run r {where} ORDER BY run_no");
        command.Transaction = transaction;
        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value);
        }

        using var reader = command.ExecuteReader();
        var runs = new List<(ChampionsRun, bool)>();
        while (reader.Read())
        {
            var number = reader.GetInt32(0);
            var length = reader.GetInt32(1);
            List<ChampionsReward>? rewards;
            try
            {
                rewards = JsonSerializer.Deserialize<List<ChampionsReward>>(reader.GetString(4));
            }
            catch (JsonException e)
            {
                throw new ClubStoreException($"The rewards of Champions run {number} of the club cannot be read.", e);
            }

            if (rewards is null || rewards.Count != length + 1)
            {
                throw new ClubStoreException($"Champions run {number} of the club does not name its rewards.");
            }

            runs.Add((
                new ChampionsRun(number, length, reader.GetInt32(2), reader.GetInt32(3), rewards),
                !reader.IsDBNull(5)));
        }

        return runs;
    }
}
