using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>
/// The wallet (design 3.5 and 3.10, REQ-020 to 022, 114): the club's coins, which are only locally
/// earned or granted ones, every change as a ledger row in the transaction of what caused it.
/// </summary>
public sealed partial class ClubStore
{
    /// <summary>Every change of the coins, oldest first; their sum is the balance.</summary>
    /// <exception cref="ClubStoreException">The database cannot be read.</exception>
    public IReadOnlyList<LedgerEntry> Ledger() => Guard(() =>
    {
        using var connection = Connect();
        using var command = Command(connection, "SELECT at, kind, coins_delta, ref_type, ref_id FROM ledger ORDER BY id");
        using var reader = command.ExecuteReader();
        var entries = new List<LedgerEntry>();
        while (reader.Read())
        {
            entries.Add(new LedgerEntry(
                DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture),
                reader.GetString(1),
                reader.GetInt64(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetInt64(4)));
        }

        return entries;
    });

    // The one way the coins of a saved club change: the ledger row and the balance together. The
    // database refuses a balance below 0.
    private void Book(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string kind,
        long coins,
        string refType,
        long refId,
        string note)
    {
        Run(
            connection,
            transaction,
            "INSERT INTO ledger (at, kind, coins_delta, ref_type, ref_id, note) "
            + "VALUES ($at, $kind, $coins, $type, $id, $note)",
            ("$at", Now()),
            ("$kind", kind),
            ("$coins", coins),
            ("$type", refType),
            ("$id", refId),
            ("$note", note));
        Run(connection, transaction, "UPDATE club SET coins = coins + $coins", ("$coins", coins));
    }

    // The first value of the first row, or null when there is no row.
    private static long? Number(
        SqliteConnection connection, SqliteTransaction transaction, string sql, params (string Name, object Value)[] values)
    {
        using var command = Command(connection, sql);
        command.Transaction = transaction;
        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command.ExecuteScalar() is long number ? number : null;
    }

    // The balance, or null when there is no club.
    private static long? Balance(SqliteConnection connection, SqliteTransaction transaction) =>
        Number(connection, transaction, "SELECT coins FROM club");
}
