using Hut.Data;
using Microsoft.Data.Sqlite;

namespace Hut.Tests.Shared;

/// <summary>
/// A made-up club.db of schema version 1, as the program before T-120 wrote it: the first migration
/// only, and a lineup that is a list of cards in slot order. Linked into the test projects that
/// move such a club.
/// </summary>
internal static class ClubOfVersion1
{
    public const string CreatedAt = "2026-11-30T10:00:00.0000000+00:00";

    /// <param name="cards">Card number and catalog number; every card is in the lineup, in this order.</param>
    /// <param name="coins">The balance, saved as two ledger rows.</param>
    public static void Write(string path, IReadOnlyList<(long Id, int CatalogId)> cards, long coins = 5000)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        Run(connection, "PRAGMA journal_mode = WAL");
        Run(connection, "CREATE TABLE schema_version (version INTEGER PRIMARY KEY, applied_at TEXT NOT NULL)");
        Run(connection, Migrations.All[0].Sql);
        Run(connection, $"INSERT INTO schema_version VALUES (1, '{CreatedAt}')");
        Run(connection, $"INSERT INTO club (id, name, abbreviation, created_at, coins) VALUES (1, 'Keepers', 'KEP', '{CreatedAt}', {coins})");
        Run(connection, $"INSERT INTO ledger (at, kind, coins_delta, ref_type, note) VALUES ('{CreatedAt}', 'starting_coins', {coins - 7}, 'club', 'made up')");
        Run(connection, $"INSERT INTO ledger (at, kind, coins_delta) VALUES ('{CreatedAt}', 'admin_grant', 7)");
        Run(connection, $"INSERT INTO lineup (id, name, is_active, updated_at) VALUES (1, 'Main', 1, '{CreatedAt}')");
        for (var i = 0; i < cards.Count; i++)
        {
            Run(connection, $"INSERT INTO card (id, catalog_id, acquired_at, source) VALUES ({cards[i].Id}, {cards[i].CatalogId}, '{CreatedAt}', 'starter_squad')");
            Run(connection, $"INSERT INTO lineup_slot (lineup_id, slot, card_id) VALUES (1, {i + 1}, {cards[i].Id})");
        }
    }

    /// <summary>The schema and every row as text: equal for equal databases.</summary>
    public static string Dump(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        var lines = new List<string>();
        var tables = new List<string>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT type, name, sql FROM sqlite_master ORDER BY type, name";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                lines.Add($"{reader.GetString(0)} {reader.GetString(1)} {(reader.IsDBNull(2) ? "" : reader.GetString(2))}");
                if (reader.GetString(0) == "table")
                {
                    tables.Add(reader.GetString(1));
                }
            }
        }

        foreach (var table in tables)
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT * FROM {table} ORDER BY 1, 2";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var values = new object[reader.FieldCount];
                reader.GetValues(values);
                lines.Add($"{table}: {string.Join('|', values)}");
            }
        }

        return string.Join('\n', lines);
    }

    private static void Run(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
