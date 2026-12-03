using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>
/// club.db: the player's club (ADR-0002, design 3.10). Every call opens its own connection
/// (no pooling), so the server and hut-admin can read the file at the same time (write-ahead
/// logging). Only one club exists; saving a new one replaces it after copying the file to a
/// dated backup.
/// </summary>
public sealed class ClubStore
{
    private const string StartingCoinsKind = "starting_coins";
    private const string LineupName = "Main";

    private readonly string path;
    private readonly TimeProvider clock;

    private ClubStore(string path, TimeProvider clock)
    {
        this.path = path;
        this.clock = clock;
    }

    /// <summary>The newest migration this file has had applied.</summary>
    public int SchemaVersion { get; private set; }

    /// <summary>club.db in the data folder of the local data folder.</summary>
    public static string PathIn(string localRoot) => Path.Combine(localRoot, "data", "club.db");

    /// <summary>Opens the file, creating it (and its folder) and applying the migrations it lacks.</summary>
    /// <exception cref="ClubStoreException">The file cannot be used or is from a newer version.</exception>
    public static ClubStore Open(string path, TimeProvider? clock = null)
    {
        var store = new ClubStore(Path.GetFullPath(path), clock ?? TimeProvider.System);
        Guard(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(store.path)!);
            store.Migrate();
        });
        return store;
    }

    /// <summary>Like <see cref="Open"/>, but null when the file does not exist (nothing is created).</summary>
    public static ClubStore? OpenExisting(string path, TimeProvider? clock = null) =>
        File.Exists(path) ? Open(path, clock) : null;

    /// <summary>The saved club, or null when there is none.</summary>
    public SavedClub? Load() => Guard(() =>
    {
        using var connection = Connect();
        string name;
        string abbreviation;
        long coins;
        DateTimeOffset createdAt;
        using (var command = Command(connection, "SELECT name, abbreviation, coins, created_at FROM club"))
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read())
            {
                return null;
            }

            name = reader.GetString(0);
            abbreviation = reader.GetString(1);
            coins = reader.GetInt64(2);
            createdAt = DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture);
        }

        var cards = new List<SavedCard>();
        using (var command = Command(connection, "SELECT id, catalog_id, source FROM card ORDER BY id"))
        using (var cardReader = command.ExecuteReader())
        {
            while (cardReader.Read())
            {
                cards.Add(new SavedCard(cardReader.GetInt64(0), cardReader.GetInt32(1), cardReader.GetString(2)));
            }
        }

        var lineup = new List<LineupSlot>();
        using (var command = Command(
            connection,
            "SELECT s.slot, s.card_id FROM lineup_slot s JOIN lineup l ON l.id = s.lineup_id "
            + "WHERE l.is_active = 1 ORDER BY s.slot"))
        using (var slotReader = command.ExecuteReader())
        {
            while (slotReader.Read())
            {
                lineup.Add(new LineupSlot(slotReader.GetInt32(0), slotReader.GetInt64(1)));
            }
        }

        return new SavedClub(name, abbreviation, coins, LedgerSum(connection), createdAt, cards, lineup);
    });

    /// <summary>
    /// Saves a new club, replacing the saved one. When one exists, the file is copied first
    /// (SQLite's backup API) to <c>backups\club-yyyyMMdd-HHmmssZ.db</c> beside it. The club,
    /// its cards, its lineup and its starting coins as a ledger row are written in one
    /// transaction: if anything fails, nothing of the new club is saved and the old one stays.
    /// </summary>
    /// <exception cref="ClubStoreException">The club was refused or could not be written.</exception>
    public CreateResult CreateClub(NewClub club) => Guard(() =>
    {
        if (club.Coins < 0)
        {
            throw new ClubStoreException("The starting coins cannot be below 0.");
        }

        var backup = Load() is null ? null : Backup();

        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        foreach (var table in new[] { "lineup_slot", "lineup", "card", "ledger", "club" })
        {
            Run(connection, transaction, $"DELETE FROM {table}");
        }

        var now = Now();
        Run(
            connection,
            transaction,
            "INSERT INTO club (id, name, abbreviation, created_at, coins) "
            + "VALUES (1, $name, $abbreviation, $at, $coins)",
            ("$name", club.Name),
            ("$abbreviation", club.Abbreviation),
            ("$at", now),
            ("$coins", club.Coins));
        Run(
            connection,
            transaction,
            "INSERT INTO ledger (at, kind, coins_delta, ref_type, note) "
            + "VALUES ($at, $kind, $coins, 'club', 'the club was created')",
            ("$at", now),
            ("$kind", StartingCoinsKind),
            ("$coins", club.Coins));
        foreach (var card in club.Cards)
        {
            Run(
                connection,
                transaction,
                "INSERT INTO card (id, catalog_id, acquired_at, source) VALUES ($id, $catalog, $at, $source)",
                ("$id", card.Id),
                ("$catalog", card.CatalogId),
                ("$at", now),
                ("$source", card.Source));
        }

        Run(
            connection,
            transaction,
            "INSERT INTO lineup (id, name, is_active, updated_at) VALUES (1, $name, 1, $at)",
            ("$name", LineupName),
            ("$at", now));
        for (var i = 0; i < club.Lineup.Count; i++)
        {
            Run(
                connection,
                transaction,
                "INSERT INTO lineup_slot (lineup_id, slot, card_id) VALUES (1, $slot, $card)",
                ("$slot", i + 1),
                ("$card", club.Lineup[i]));
        }

        transaction.Commit();
        return new CreateResult(backup);
    });

    /// <summary>Checks that the club's balance equals the ledger's sum.</summary>
    /// <exception cref="ClubStoreException">They differ.</exception>
    public void Verify()
    {
        var club = Load();
        if (club is not null && club.Coins != club.LedgerSum)
        {
            throw new ClubStoreException(
                $"The club's balance ({club.Coins}) differs from the ledger's sum ({club.LedgerSum}).");
        }
    }

    /// <summary>
    /// Copies the database to <c>backups\club-yyyyMMdd-HHmmssZ.db</c> beside it with SQLite's
    /// online backup: a consistent copy, also of a database in use.
    /// </summary>
    /// <exception cref="ClubStoreException">The copy could not be made; none is left.</exception>
    internal string Backup() => Guard(() =>
    {
        var target = NextBackupPath(path, clock);
        try
        {
            using var source = Connect();
            using var copy = Open(target);
            source.BackupDatabase(copy);
        }
        catch
        {
            File.Delete(target);
            throw;
        }

        return target;
    });

    // A name in the backups folder beside the database that no file has yet; makes the folder.
    internal static string NextBackupPath(string database, TimeProvider clock, string mark = "")
    {
        var folder = Path.Combine(Path.GetDirectoryName(database)!, "backups");
        Directory.CreateDirectory(folder);
        var stamp = clock.GetUtcNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var target = Path.Combine(folder, $"club-{stamp}Z{mark}.db");
        for (var n = 2; File.Exists(target); n++)
        {
            target = Path.Combine(folder, $"club-{stamp}Z{mark}-{n}.db");
        }

        return target;
    }

    private static T Guard<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException)
        {
            throw new ClubStoreException($"The club database failed: {e.Message}", e);
        }
    }

    private static void Guard(Action action) => Guard(() =>
    {
        action();
        return 0;
    });

    private static SqliteCommand Command(SqliteConnection connection, string sql)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        return command;
    }

    private static void Run(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string sql,
        params (string Name, object Value)[] values)
    {
        using var command = Command(connection, sql);
        command.Transaction = transaction;
        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value);
        }

        command.ExecuteNonQuery();
    }

    private static long LedgerSum(SqliteConnection connection)
    {
        using var command = Command(connection, "SELECT COALESCE(SUM(coins_delta), 0) FROM ledger");
        return (long)command.ExecuteScalar()!;
    }

    private static SqliteConnection Open(string file)
    {
        // Pooling off: the file is free for a copy or a delete the moment the call ends.
        var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private SqliteConnection Connect()
    {
        var connection = Open(path);
        try
        {
            using var pragmas = Command(
                connection, "PRAGMA journal_mode = WAL; PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;");
            pragmas.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            // A damaged file fails here; the file must not stay held.
            connection.Dispose();
            throw;
        }
    }

    private string Now() => clock.GetUtcNow().ToString("o", CultureInfo.InvariantCulture);

    private void Migrate()
    {
        using var connection = Connect();
        Run(
            connection,
            null,
            "CREATE TABLE IF NOT EXISTS schema_version (version INTEGER PRIMARY KEY, applied_at TEXT NOT NULL)");
        int current;
        using (var versionCommand = Command(connection, "SELECT COALESCE(MAX(version), 0) FROM schema_version"))
        {
            current = (int)(long)versionCommand.ExecuteScalar()!;
        }

        var newest = Migrations.All[^1].Version;
        if (current > newest)
        {
            throw new ClubStoreException(
                $"The club database is at version {current}, newer than this program knows ({newest}).");
        }

        foreach (var migration in Migrations.All.Where(m => m.Version > current))
        {
            using var transaction = connection.BeginTransaction();
            Run(connection, transaction, migration.Sql);
            Run(
                connection,
                transaction,
                "INSERT INTO schema_version (version, applied_at) VALUES ($version, $at)",
                ("$version", migration.Version),
                ("$at", Now()));
            transaction.Commit();
        }

        SchemaVersion = newest;
    }
}
