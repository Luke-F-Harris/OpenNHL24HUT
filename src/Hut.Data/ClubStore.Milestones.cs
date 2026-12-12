using System.Globalization;
using Hut.Core.Milestones;
using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>
/// The rows of the milestones (T-165, REQ-026, R-059). A match adds to the milestones once:
/// milestone_counted is keyed by the match number. The definitions stay in the config file.
/// </summary>
public sealed partial class ClubStore
{
    /// <summary>The saved progress of every milestone a match has added to, by number.</summary>
    /// <exception cref="ClubStoreException">The database cannot be read.</exception>
    public IReadOnlyList<SavedMilestone> MilestoneProgress() => Guard(() =>
    {
        using var connection = Connect();
        return ReadMilestones(connection, null);
    });

    /// <summary>
    /// Adds what one match counts to the milestones, once (in one transaction). A milestone whose
    /// goal is reached becomes complete; one that is collected stays so.
    /// </summary>
    /// <returns>False, with nothing changed, when this match was added before.</returns>
    /// <exception cref="ClubStoreException">The database cannot be written.</exception>
    public bool CountMatchForMilestones(long matchId, IReadOnlyList<MilestoneIncrement> increments) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        var counted = AddToMilestones(connection, transaction, matchId, increments);
        transaction.Commit();
        return counted;
    });

    // The same inside a transaction of the caller, so that a match is recorded and counted together.
    private bool AddToMilestones(
        SqliteConnection connection, SqliteTransaction transaction, long matchId, IReadOnlyList<MilestoneIncrement> increments)
    {
        var at = Now();
        var inserted = Run(
            connection,
            transaction,
            "INSERT OR IGNORE INTO milestone_counted (match_id, counted_at) VALUES ($id, $at)",
            ("$id", matchId),
            ("$at", at));
        if (inserted == 0)
        {
            return false;
        }

        foreach (var add in increments.Where(i => i.Amount > 0).GroupBy(i => i.MilestoneId))
        {
            var amount = add.Sum(i => (long)i.Amount);
            var goal = add.Last().Goal;
            Run(
                connection,
                transaction,
                "INSERT INTO milestone_progress (milestone_id, progress, state, updated_at) VALUES ($id, 0, 0, $at) "
                + "ON CONFLICT (milestone_id) DO NOTHING",
                ("$id", add.Key),
                ("$at", at));
            Run(
                connection,
                transaction,
                "UPDATE milestone_progress SET progress = progress + $amount, updated_at = $at, "
                + "state = CASE WHEN state = 0 AND progress + $amount >= $goal THEN 1 ELSE state END "
                + "WHERE milestone_id = $id",
                ("$id", add.Key),
                ("$amount", amount),
                ("$goal", (long)goal),
                ("$at", at));
        }

        return true;
    }

    private static List<SavedMilestone> ReadMilestones(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = Command(
            connection,
            "SELECT milestone_id, progress, state, updated_at, collected_at FROM milestone_progress ORDER BY milestone_id");
        command.Transaction = transaction;
        using var reader = command.ExecuteReader();
        var rows = new List<SavedMilestone>();
        while (reader.Read())
        {
            rows.Add(new SavedMilestone(
                reader.GetInt32(0),
                reader.GetInt64(1),
                (MilestoneState)reader.GetInt32(2),
                DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                reader.IsDBNull(4) ? null : DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture)));
        }

        return rows;
    }
}
