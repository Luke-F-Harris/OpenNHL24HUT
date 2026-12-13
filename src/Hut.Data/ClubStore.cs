using System.Globalization;
using Hut.Core.Lineups;
using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>
/// club.db: the player's club (ADR-0002, design 3.10). Every call opens its own connection
/// (no pooling), so the server and hut-admin can read the file at the same time (write-ahead
/// logging). Only one club exists; saving a new one replaces it after copying the file to a
/// dated backup.
/// </summary>
public sealed partial class ClubStore
{
    private const string StartingCoinsKind = "starting_coins";
    private const string LineupName = "Main";

    // The first schema with 75 positions per lineup, and the first with matches.
    private const int PositionsVersion = 2;
    private const int MatchesVersion = 3;

    // The first schema with packs and with cards in the inbox or the collection.
    private const int PacksVersion = 4;

    // The first schema with the Rivals ladder.
    private const int LadderVersion = 5;

    // The first schema with the card type of a card.
    private const int CardTypeVersion = 6;
    private const int MilestonesVersion = 7;
    private const int ChampionsVersion = 8;

    private readonly string path;
    private readonly TimeProvider clock;

    private ClubStore(string path, TimeProvider clock)
    {
        this.path = path;
        this.clock = clock;
    }

    /// <summary>
    /// The copy taken before this opening moved an existing database to a newer schema; null when
    /// it did not.
    /// </summary>
    public string? MigrationBackupPath { get; private set; }

    /// <summary>The newest migration this file has had applied.</summary>
    public int SchemaVersion { get; private set; }

    /// <summary>club.db in the data folder of the local data folder.</summary>
    public static string PathIn(string localRoot) => Path.Combine(localRoot, "data", "club.db");

    /// <summary>
    /// Opens the file, creating it (and its folder) and applying the migrations it lacks. An
    /// existing database is copied to the backups folder before it is moved to a newer schema.
    /// </summary>
    /// <param name="catalogPath">
    /// catalog.db, which moving a saved club to 75 lineup positions needs; if null, the one beside
    /// the database.
    /// </param>
    /// <exception cref="ClubStoreException">
    /// The file cannot be used, is from a newer version, or could not be migrated (it is then as it was).
    /// </exception>
    public static ClubStore Open(string path, TimeProvider? clock = null, string? catalogPath = null)
    {
        var store = new ClubStore(Path.GetFullPath(path), clock ?? TimeProvider.System);
        Guard(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(store.path)!);
            store.Migrate(catalogPath ?? CatalogBeside(store.path));
        });
        return store;
    }

    /// <summary>
    /// The saved club without changing the file; one of an earlier schema is migrated in a
    /// temporary copy. Null when the file does not exist.
    /// </summary>
    /// <exception cref="ClubStoreException">As <see cref="Open"/>.</exception>
    public static ClubPreview? Preview(string path, string? catalogPath = null)
    {
        var full = Path.GetFullPath(path);
        if (!File.Exists(full))
        {
            return null;
        }

        return Guard(() =>
        {
            int version;
            using (var connection = Open(full))
            {
                version = Version(connection);
            }

            if (version >= Migrations.All[^1].Version)
            {
                return new ClubPreview(Open(full, null, catalogPath).Load(), false);
            }

            var folder = Directory.CreateTempSubdirectory("hut-preview-").FullName;
            try
            {
                var copy = Path.Combine(folder, "club.db");
                CopyTo(full, copy);
                var club = Open(copy, null, catalogPath ?? CatalogBeside(full)).Load();
                return new ClubPreview(club, version > 0);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    /// <summary>Like <see cref="Open"/>, but null when the file does not exist (nothing is created).</summary>
    public static ClubStore? OpenExisting(string path, TimeProvider? clock = null) =>
        File.Exists(path) ? Open(path, clock) : null;

    /// <summary>The saved club, or null when there is none.</summary>
    /// <exception cref="ClubStoreException">
    /// The database cannot be read, a lineup does not have its 75 positions, or not exactly one
    /// lineup is active.
    /// </exception>
    public SavedClub? Load() => Guard(() =>
    {
        using var connection = Connect();
        return Read(connection, Migrations.All[^1].Version);
    });

    // The club of a database of any schema this program knows, left as it is: an earlier schema's
    // lineups are not read (the list is empty).
    internal static SavedClub? ReadAsIs(string file) => Guard(() =>
    {
        using var connection = Open(file);
        var version = Version(connection);
        if (version < 1 || version > Migrations.All[^1].Version)
        {
            throw new ClubStoreException(
                version < 1
                    ? "It is not a club database."
                    : $"The club database is at version {version}, newer than this program knows ({Migrations.All[^1].Version}).");
        }

        return Read(connection, version);
    });

    private static SavedClub? Read(SqliteConnection connection, int version)
    {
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

        var cards = ReadCards(connection, null, version);

        IReadOnlyList<SavedLineup> lineups = [];
        if (version >= PositionsVersion)
        {
            lineups = ReadLineups(connection);
        }
        else
        {
            // Not read, but their tables must be there.
            using var command = Command(
                connection, "SELECT (SELECT COUNT(*) FROM lineup) + (SELECT COUNT(*) FROM lineup_slot)");
            command.ExecuteScalar();
        }

        return new SavedClub(name, abbreviation, coins, LedgerSum(connection), createdAt, cards, lineups)
        {
            Matches = version >= MatchesVersion ? ReadMatches(connection, null) : [],
            Packs = version >= PacksVersion ? ReadPacks(connection, null) : [],
            Rivals = version >= LadderVersion ? ReadLadder(connection) : SavedLadder.Empty,
            ChampionsRuns = version >= ChampionsVersion ? ReadStoredRuns(connection) : [],
            Milestones = version >= MilestonesVersion ? ReadMilestones(connection, null) : [],
        };
    }

    private static List<SavedCard> ReadCards(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        int version,
        string where = "",
        params (string Name, object Value)[] values)
    {
        var pile = version >= PacksVersion ? "pile" : "'collection'";
        var type = version >= CardTypeVersion ? "card_type" : "0";
        using var command = Command(
            connection, $"SELECT id, catalog_id, source, {pile}, {type} FROM card {where} ORDER BY id");
        command.Transaction = transaction;
        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value);
        }

        using var reader = command.ExecuteReader();
        var cards = new List<SavedCard>();
        while (reader.Read())
        {
            cards.Add(new SavedCard(reader.GetInt64(0), reader.GetInt32(1), reader.GetString(2))
            {
                Pile = Enum.Parse<CardPile>(reader.GetString(3), ignoreCase: true),
                CardType = reader.GetInt32(4),
            });
        }

        return cards;
    }

    private static List<SavedLineup> ReadLineups(SqliteConnection connection)
    {
        var slots = new Dictionary<long, List<(int Slot, long Card)>>();
        using (var command = Command(
            connection, "SELECT lineup_id, slot, COALESCE(card_id, 0) FROM lineup_slot ORDER BY lineup_id, slot"))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                if (!slots.TryGetValue(reader.GetInt64(0), out var list))
                {
                    slots.Add(reader.GetInt64(0), list = []);
                }

                list.Add((reader.GetInt32(1), reader.GetInt64(2)));
            }
        }

        var lineups = new List<SavedLineup>();
        using (var command = Command(
            connection, "SELECT id, name, is_active, stgy, abty, auct, augh, autm FROM lineup ORDER BY id"))
        using (var reader = command.ExecuteReader())
        {
            byte[]? Value(int column) => reader.IsDBNull(column) ? null : reader.GetFieldValue<byte[]>(column);
            while (reader.Read())
            {
                var id = reader.GetInt64(0);
                var rows = slots.GetValueOrDefault(id) ?? [];
                if (!rows.Select(r => r.Slot).SequenceEqual(Enumerable.Range(1, LineupShape.Positions)))
                {
                    throw new ClubStoreException(
                        $"Lineup {id} of the club does not have its {LineupShape.Positions} positions.");
                }

                lineups.Add(new SavedLineup(
                    id,
                    reader.GetString(1),
                    reader.GetInt64(2) == 1,
                    rows.Select(r => r.Card).ToList(),
                    new LineupValues(Value(3), Value(4), Value(5), Value(6), Value(7))));
            }
        }

        var active = lineups.Count(l => l.IsActive);
        return active == 1
            ? lineups
            : throw new ClubStoreException($"The club has {active} active lineups instead of one.");
    }

    /// <summary>Adds a lineup after the others.</summary>
    /// <param name="positions">75 positions: a card number of the club, or 0 for an empty one.</param>
    /// <param name="activate">Whether it becomes the active lineup in place of the present one.</param>
    /// <returns>The new lineup's number.</returns>
    /// <exception cref="ClubStoreException">Refused or not written; nothing changed.</exception>
    public long AddLineup(string name, IReadOnlyList<long> positions, LineupValues values, bool activate) => Guard(() =>
    {
        CheckCount(positions);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var next = Command(connection, "SELECT COALESCE(MAX(id), 0) + 1 FROM lineup");
        next.Transaction = transaction;
        var id = (long)next.ExecuteScalar()!;
        InsertLineup(connection, transaction, id, name, Now());
        WriteLineup(connection, transaction, id, positions, values);
        if (activate)
        {
            Activate(connection, transaction, id);
        }

        transaction.Commit();
        return id;
    });

    /// <summary>Replaces a lineup's positions and kept values, in one transaction.</summary>
    /// <exception cref="ClubStoreException">No such lineup, refused or not written; nothing changed.</exception>
    public void SaveLineup(long id, IReadOnlyList<long> positions, LineupValues values) => Guard(() =>
    {
        CheckCount(positions);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        WriteLineup(connection, transaction, id, positions, values);
        transaction.Commit();
    });

    /// <summary>Makes a lineup the one active lineup.</summary>
    /// <exception cref="ClubStoreException">No such lineup; nothing changed.</exception>
    public void ActivateLineup(long id) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        Activate(connection, transaction, id);
        transaction.Commit();
    });

    /// <summary>Gives a lineup another name.</summary>
    /// <exception cref="ClubStoreException">No such lineup; nothing changed.</exception>
    public void RenameLineup(long id, string name) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        var found = Run(
            connection,
            transaction,
            "UPDATE lineup SET name = $name, updated_at = $at WHERE id = $id",
            ("$name", name),
            ("$at", Now()),
            ("$id", id));
        if (found == 0)
        {
            throw new ClubStoreException($"The club has no lineup {id}.");
        }

        transaction.Commit();
    });

    /// <summary>Removes a lineup that is not the active one, with its positions, in one transaction.</summary>
    /// <exception cref="ClubStoreException">No such lineup, or the active one; nothing changed.</exception>
    public void DeleteLineup(long id) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        Run(connection, transaction, "DELETE FROM lineup_slot WHERE lineup_id = $id", ("$id", id));
        if (Run(connection, transaction, "DELETE FROM lineup WHERE id = $id AND is_active = 0", ("$id", id)) == 0)
        {
            throw new ClubStoreException($"The club has no lineup {id} that is not the active one.");
        }

        transaction.Commit();
    });

    internal static void InsertPositions(
        SqliteConnection connection, SqliteTransaction transaction, long lineup, IReadOnlyList<long> positions)
    {
        for (var i = 0; i < positions.Count; i++)
        {
            // The foreign key refuses a number that is no card of the club; 0 is stored as null.
            Run(
                connection,
                transaction,
                "INSERT INTO lineup_slot (lineup_id, slot, card_id) VALUES ($lineup, $slot, $card)",
                ("$lineup", lineup),
                ("$slot", i + 1),
                ("$card", positions[i] == 0 ? DBNull.Value : positions[i]));
        }
    }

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

        CheckCount(club.Lineup);
        var backup = Load() is null ? null : Backup();

        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        foreach (var table in new[] { "lineup_slot", "lineup", "card", "pack_open", "ledger", "\"match\"", "ladder", "ladder_match", "period_history", "champions_match", "champions_run", "club" })
        {
            Run(connection, transaction, $"DELETE FROM {table}");
        }

        var now = Now();
        Run(
            connection,
            transaction,
            "INSERT INTO club (id, name, abbreviation, created_at, coins, last_card) "
            + "VALUES (1, $name, $abbreviation, $at, $coins, $last)",
            ("$last", club.Cards.Select(c => c.Id).DefaultIfEmpty().Max()),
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

        InsertLineup(connection, transaction, 1, LineupName, now);
        InsertPositions(connection, transaction, 1, club.Lineup);
        Activate(connection, transaction, 1);

        transaction.Commit();
        return new CreateResult(backup);
    });

    /// <summary>Checks that the club reads (<see cref="Load"/>) and its balance equals the ledger's sum.</summary>
    /// <exception cref="ClubStoreException">It does not.</exception>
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
    private string Backup() => Copy(path, clock);

    // A dated copy of the database as it is, whatever its schema, in the backups folder beside it.
    internal static string Copy(string database, TimeProvider clock, string mark = "") => Guard(() =>
    {
        var target = NextBackupPath(database, clock, mark);
        try
        {
            CopyTo(database, target);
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

    private static void CopyTo(string database, string target)
    {
        using var source = Connect(database);
        using var copy = Open(target);
        source.BackupDatabase(copy);
    }

    private static string CatalogBeside(string database) =>
        Path.Combine(Path.GetDirectoryName(database)!, "catalog.db");

    private static void CheckCount(IReadOnlyList<long> positions)
    {
        if (positions.Count != LineupShape.Positions)
        {
            throw new ClubStoreException($"A lineup has {LineupShape.Positions} positions, not {positions.Count}.");
        }
    }

    private static void InsertLineup(
        SqliteConnection connection, SqliteTransaction transaction, long id, string name, string at) => Run(
        connection,
        transaction,
        "INSERT INTO lineup (id, name, is_active, updated_at) VALUES ($id, $name, 0, $at)",
        ("$id", id),
        ("$name", name),
        ("$at", at));

    private static void Activate(SqliteConnection connection, SqliteTransaction transaction, long id)
    {
        Run(connection, transaction, "UPDATE lineup SET is_active = 0");
        if (Run(connection, transaction, "UPDATE lineup SET is_active = 1 WHERE id = $id", ("$id", id)) == 0)
        {
            throw new ClubStoreException($"The club has no lineup {id}.");
        }
    }

    // The newest migration applied; 0 for a database with none, also an empty file.
    private static int Version(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        using var table = Command(connection, "SELECT COUNT(*) FROM sqlite_master WHERE name = 'schema_version'");
        table.Transaction = transaction;
        if ((long)table.ExecuteScalar()! == 0)
        {
            return 0;
        }

        using var command = Command(connection, "SELECT COALESCE(MAX(version), 0) FROM schema_version");
        command.Transaction = transaction;
        return (int)(long)command.ExecuteScalar()!;
    }

    private void WriteLineup(
        SqliteConnection connection, SqliteTransaction transaction, long id, IReadOnlyList<long> positions, LineupValues values)
    {
        var found = Run(
            connection,
            transaction,
            "UPDATE lineup SET stgy = $stgy, abty = $abty, auct = $auct, augh = $augh, autm = $autm, updated_at = $at "
            + "WHERE id = $id",
            ("$stgy", (object?)values.Strategies ?? DBNull.Value),
            ("$abty", (object?)values.Abilities ?? DBNull.Value),
            ("$auct", (object?)values.AudioCity ?? DBNull.Value),
            ("$augh", (object?)values.GoalHorn ?? DBNull.Value),
            ("$autm", (object?)values.AudioTeam ?? DBNull.Value),
            ("$at", Now()),
            ("$id", id));
        if (found == 0)
        {
            throw new ClubStoreException($"The club has no lineup {id}.");
        }

        Run(connection, transaction, "DELETE FROM lineup_slot WHERE lineup_id = $id", ("$id", id));
        InsertPositions(connection, transaction, id, positions);
    }

    private static int Run(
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

        return command.ExecuteNonQuery();
    }

    // A script of several statements, every one of whose errors is thrown. ExecuteNonQuery loses the
    // errors of the statements after one that returns rows, which adding a column with a CHECK does.
    private static void RunAll(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = Command(connection, sql);
        command.Transaction = transaction;
        using var reader = command.ExecuteReader();
        while (reader.NextResult())
        {
        }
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

    private SqliteConnection Connect() => Connect(path);

    private static SqliteConnection Connect(string file)
    {
        var connection = Open(file);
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

    private void Migrate(string catalogPath)
    {
        using var connection = Connect();
        Run(
            connection,
            null,
            "CREATE TABLE IF NOT EXISTS schema_version (version INTEGER PRIMARY KEY, applied_at TEXT NOT NULL)");
        var current = Version(connection);
        var newest = Migrations.All[^1].Version;
        if (current > newest)
        {
            throw new ClubStoreException(
                $"The club database is at version {current}, newer than this program knows ({newest}).");
        }

        if (current > 0 && current < newest)
        {
            MigrationBackupPath = Copy(path, clock, $"-before-v{newest}");
        }

        foreach (var migration in Migrations.All.Where(m => m.Version > current))
        {
            using var transaction = connection.BeginTransaction();
            // Another program may have applied it while this one waited for the transaction.
            if (Version(connection, transaction) >= migration.Version)
            {
                continue;
            }

            RunAll(connection, transaction, migration.Sql);
            migration.Rewrite?.Invoke(connection, transaction, catalogPath);
            if (migration.Finish is { } finish)
            {
                RunAll(connection, transaction, finish);
            }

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
