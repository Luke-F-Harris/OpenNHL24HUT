using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>
/// Backup, restore and reset of the saved club (T-105, REQ-102): a checked copy, a restore
/// that keeps the club it replaces and refuses a damaged file, a reset that leaves no club
/// after a copy, and the lock that keeps all of it away from a running server. Every card
/// here is made up.
/// </summary>
public sealed class ClubMaintenanceTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-maintenance-" + Guid.NewGuid().ToString("N"));
    private readonly FixedClock clock = new(new DateTimeOffset(2026, 12, 3, 10, 20, 30, TimeSpan.Zero));

    private string DbPath => Path.Combine(folder, "data", "club.db");

    private string Backups => Path.Combine(folder, "data", "backups");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_backup_is_a_dated_copy_that_holds_the_club()
    {
        Save("Keepers", 4321);

        var copy = Maintain(m => m.Backup());

        Assert.Equal(Path.Combine(Backups, "club-20261203-102030Z.db"), copy);
        var club = ClubStore.Open(copy).Load()!;
        Assert.Equal("Keepers", club.Name);
        Assert.Equal(4321, club.Coins);
        Assert.Equal(2, club.Cards.Count);
        Assert.Equal(TestLineup.Of(2, 1), club.ActiveLineup.Positions);
        Assert.Equal("Keepers", Saved()!.Name);
    }

    [Fact]
    public void A_backup_includes_what_is_still_in_the_write_ahead_log()
    {
        Save("Keepers", 10);
        using var held = new SqliteConnection($"Data Source={DbPath};Pooling=False");
        held.Open();
        Execute(held, "UPDATE club SET name = 'Newer'");

        var copy = Maintain(m => m.Backup());

        Assert.Equal("Newer", ClubStore.Open(copy).Load()!.Name);
    }

    [Fact]
    public void Two_backups_in_the_same_second_are_two_files()
    {
        Save("Keepers", 10);

        var first = Maintain(m => m.Backup());
        var second = Maintain(m => m.Backup());

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void A_backup_without_a_database_is_refused_and_makes_none()
    {
        Assert.Throws<ClubStoreException>(() => Maintain(m => m.Backup()));

        Assert.False(File.Exists(DbPath));
        Assert.False(Directory.Exists(Backups));
    }

    [Fact]
    public void A_backup_of_a_damaged_database_is_refused_and_leaves_no_file()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DbPath)!);
        File.WriteAllText(DbPath, "this is not a database, and it is long enough to be read as a header ...........");

        Assert.Throws<ClubStoreException>(() => Maintain(m => m.Backup()));

        Assert.Empty(BackupFiles());
    }

    [Fact]
    public void A_restore_brings_the_club_back_and_keeps_the_one_it_replaces()
    {
        Save("First", 100);
        var copy = Maintain(m => m.Backup());
        Save("Second", 200);
        File.Delete(Path.Combine(Backups, "club-20261203-102030Z-2.db"));

        var result = Maintain(m => m.Restore(copy));

        Assert.Equal("First", result.Club!.Name);
        Assert.Equal("First", Saved()!.Name);
        Assert.Equal(100, Saved()!.Coins);
        Assert.Equal("Second", ClubStore.Open(result.KeptPath!).Load()!.Name);
        // The backup that was restored is still there, unchanged.
        Assert.Equal("First", ClubStore.Open(copy).Load()!.Name);
    }

    [Fact]
    public void The_restored_file_is_the_backup_byte_for_byte_and_nothing_is_left_beside_it()
    {
        Save("First", 100);
        var copy = Maintain(m => m.Backup());
        var bytes = File.ReadAllBytes(copy);
        Save("Second", 200);

        Maintain(m => m.Restore(copy));

        Assert.Equal(bytes, File.ReadAllBytes(DbPath));
        Assert.Equal(bytes, File.ReadAllBytes(copy));
        Assert.Equal(
            ["backups", "club.db", "club.db.lock"],
            Directory.GetFileSystemEntries(Path.GetDirectoryName(DbPath)!).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void A_restore_into_a_missing_database_needs_no_copy_of_the_current_one()
    {
        Save("First", 100);
        var copy = Maintain(m => m.Backup());
        File.Delete(DbPath);

        var result = Maintain(m => m.Restore(copy));

        Assert.Null(result.KeptPath);
        Assert.Equal("First", Saved()!.Name);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("empty")]
    [InlineData("text")]
    [InlineData("truncated")]
    [InlineData("overwritten")]
    [InlineData("no schema")]
    [InlineData("newer")]
    [InlineData("balance")]
    [InlineData("dangling card")]
    [InlineData("unfinished")]
    public void A_damaged_backup_is_refused_and_the_current_club_is_unchanged(string damage)
    {
        Save("First", 100);
        // Away from the backups folder, where the next replacement would reuse a free name.
        var copy = Path.Combine(folder, "mine.db");
        File.Move(Maintain(m => m.Backup()), copy);
        Damage(copy, damage);
        Save("Second", 200);
        var before = File.ReadAllBytes(DbPath);
        var files = BackupFiles();

        Assert.Throws<ClubStoreException>(() => Maintain(m => m.Restore(copy)));

        Assert.Equal(before, File.ReadAllBytes(DbPath));
        Assert.Equal("Second", Saved()!.Name);
        Assert.Equal(files, BackupFiles());
        Assert.Equal(damage != "missing", File.Exists(copy));
        Assert.Empty(Directory.GetDirectories(Path.GetDirectoryName(DbPath)!, "restore-*"));
    }

    [Fact]
    public void A_restore_over_a_damaged_database_keeps_its_bytes_and_repairs_the_club()
    {
        Save("First", 100);
        var copy = Maintain(m => m.Backup());
        var broken = "broken beyond reading, but the owner may still want these bytes ......................"u8.ToArray();
        File.WriteAllBytes(DbPath, broken);

        var result = Maintain(m => m.Restore(copy));

        Assert.Equal("First", Saved()!.Name);
        Assert.Equal(broken, File.ReadAllBytes(result.KeptPath!));
    }

    [Fact]
    public void A_reset_leaves_no_club_after_a_copy()
    {
        Save("Keepers", 10);

        var kept = Maintain(m => m.Reset());

        Assert.False(File.Exists(DbPath));
        Assert.Equal("Keepers", ClubStore.Open(kept).Load()!.Name);
        // What the server does at its next start.
        Assert.Null(ClubStore.Open(DbPath).Load());
    }

    [Fact]
    public void A_reset_of_a_damaged_database_keeps_its_bytes()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DbPath)!);
        File.WriteAllText(DbPath, "not a database at all, but long enough to be taken for a header .................");
        var bytes = File.ReadAllBytes(DbPath);

        var kept = Maintain(m => m.Reset());

        Assert.False(File.Exists(DbPath));
        Assert.Equal(bytes, File.ReadAllBytes(kept));
    }

    [Fact]
    public void A_running_server_keeps_maintenance_out()
    {
        Save("Keepers", 10);
        using (ClubLock.ForServer(DbPath))
        {
            var refused = Assert.Throws<ClubStoreException>(() => ClubMaintenance.Begin(DbPath, clock));
            Assert.Contains("server is running", refused.Message);
        }

        Maintain(m => m.Backup());
    }

    [Fact]
    public void Maintenance_keeps_the_server_and_a_second_command_out_until_it_ends()
    {
        using (ClubMaintenance.Begin(DbPath, clock))
        {
            Assert.Throws<ClubStoreException>(() => ClubLock.ForServer(DbPath));
            Assert.Throws<ClubStoreException>(() => ClubMaintenance.Begin(DbPath, clock));
        }

        ClubLock.ForServer(DbPath).Dispose();
    }

    private T Maintain<T>(Func<ClubMaintenance, T> action)
    {
        using var maintenance = ClubMaintenance.Begin(DbPath, clock);
        return action(maintenance);
    }

    private void Save(string name, long coins) => ClubStore.Open(DbPath, clock).CreateClub(new NewClub(
        name,
        "ABC",
        coins,
        [new NewCard(1, 101, "starter_pack"), new NewCard(2, 102, "starter_squad")],
        TestLineup.Of(2, 1)));

    private SavedClub? Saved() => ClubStore.Open(DbPath).Load();

    private string[] BackupFiles() =>
        Directory.Exists(Backups) ? Directory.GetFiles(Backups).Order().ToArray() : [];

    private static void Damage(string file, string damage)
    {
        switch (damage)
        {
            case "missing":
                File.Delete(file);
                break;
            case "empty":
                File.WriteAllBytes(file, []);
                break;
            case "text":
                File.WriteAllText(file, "these are notes, not a database, and long enough to be read as a header ......");
                break;
            case "truncated":
                File.WriteAllBytes(file, File.ReadAllBytes(file)[..6000]);
                break;
            case "overwritten":
                var bytes = File.ReadAllBytes(file);
                Array.Fill(bytes, (byte)0xA5, 4096, bytes.Length - 4096);
                File.WriteAllBytes(file, bytes);
                break;
            case "no schema":
                Change(file, "DROP TABLE schema_version");
                break;
            case "newer":
                Change(file, $"INSERT INTO schema_version (version, applied_at) VALUES ({Migrations.All.Count + 1}, 'later')");
                break;
            case "balance":
                Change(file, "UPDATE club SET coins = coins + 1");
                break;
            case "dangling card":
                Change(file, "PRAGMA foreign_keys = OFF; DELETE FROM card WHERE id = 1");
                break;
            case "unfinished":
                // A copy taken by hand from a database in use: part of it is still in the log.
                File.WriteAllBytes(file + "-wal", new byte[64]);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(damage));
        }
    }

    private static void Change(string file, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={file};Pooling=False");
        connection.Open();
        Execute(connection, sql);
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
