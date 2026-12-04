using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>
/// The club database of T-093 (ADR-0002, design 3.10): migrations from an empty file, a
/// club that survives closing and reopening, one transaction for a creation, a balance
/// that equals the ledger, and the backup that a replacement makes. Every card here is
/// made up.
/// </summary>
public sealed class ClubStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-storage-" + Guid.NewGuid().ToString("N"));

    private string DbPath => Path.Combine(folder, "data", "club.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_path_is_club_db_in_the_data_folder_of_the_local_root()
    {
        Assert.Equal(Path.Combine("local", "data", "club.db"), ClubStore.PathIn("local"));
    }

    [Fact]
    public void Opening_a_missing_file_creates_the_folder_and_runs_every_migration()
    {
        var store = ClubStore.Open(DbPath);

        Assert.True(File.Exists(DbPath));
        Assert.Equal(Migrations.All.Count, store.SchemaVersion);
        Assert.Equal(
            Enumerable.Range(1, Migrations.All.Count).Select(i => (long)i),
            Query<long>("SELECT version FROM schema_version ORDER BY version"));
        var tables = Query<string>("SELECT name FROM sqlite_master WHERE type = 'table'");
        foreach (var wanted in new[] { "club", "card", "lineup", "lineup_slot", "ledger", "schema_version" })
        {
            Assert.Contains(wanted, tables);
        }
    }

    [Fact]
    public void The_migration_numbers_count_up_from_1_without_a_gap()
    {
        Assert.Equal(Enumerable.Range(1, Migrations.All.Count), Migrations.All.Select(m => m.Version));
    }

    [Fact]
    public void Write_ahead_logging_is_on()
    {
        ClubStore.Open(DbPath);

        Assert.Equal(["wal"], Query<string>("PRAGMA journal_mode"));
    }

    [Fact]
    public void Opening_again_applies_nothing_twice()
    {
        ClubStore.Open(DbPath);
        var store = ClubStore.Open(DbPath);

        Assert.Equal(Migrations.All.Count, Query<long>("SELECT version FROM schema_version").Count);
        Assert.Equal(Migrations.All.Count, store.SchemaVersion);
    }

    [Fact]
    public void A_file_from_a_newer_version_is_refused()
    {
        ClubStore.Open(DbPath);
        Execute($"INSERT INTO schema_version (version, applied_at) VALUES ({Migrations.All.Count + 1}, 'later')");

        Assert.Throws<ClubStoreException>(() => ClubStore.Open(DbPath));
    }

    [Fact]
    public void A_new_store_holds_no_club()
    {
        Assert.Null(ClubStore.Open(DbPath).Load());
    }

    [Fact]
    public void OpenExisting_does_not_create_a_missing_file()
    {
        Assert.Null(ClubStore.OpenExisting(DbPath));
        Assert.False(File.Exists(DbPath));
    }

    [Fact]
    public void The_club_is_still_there_after_closing_and_reopening()
    {
        ClubStore.Open(DbPath).CreateClub(Sample("Keepers", "KEP", 5000));
        SqliteConnection.ClearAllPools();

        var club = Assert.IsType<SavedClub>(ClubStore.Open(DbPath).Load());

        Assert.Equal(("Keepers", "KEP", 5000L), (club.Name, club.Abbreviation, club.Coins));
        Assert.Equal([1L, 2, 3, 4], club.Cards.Select(c => c.Id));
        Assert.Equal([101, 102, 103, 104], club.Cards.Select(c => c.CatalogId));
        Assert.Equal(
            ["starter_pack", "starter_pack", "starter_squad", "starter_squad"], club.Cards.Select(c => c.Source));
        Assert.Equal(TestLineup.Of(3, 1, 2, 4), club.ActiveLineup.Positions);
    }

    [Fact]
    public void The_starting_coins_are_a_ledger_row_and_the_balance_equals_the_ledger_sum()
    {
        var store = ClubStore.Open(DbPath);
        store.CreateClub(Sample("Keepers", "KEP", 5000));

        var club = Assert.IsType<SavedClub>(store.Load());

        Assert.Equal(5000, club.Coins);
        Assert.Equal(club.Coins, club.LedgerSum);
        Assert.Equal(["starting_coins"], Query<string>("SELECT kind FROM ledger"));
        Assert.Equal([5000L], Query<long>("SELECT coins_delta FROM ledger"));
        store.Verify();
    }

    [Fact]
    public void A_club_with_no_coins_has_a_balance_of_0_and_a_ledger_that_agrees()
    {
        var store = ClubStore.Open(DbPath);
        store.CreateClub(Sample("Keepers", "KEP", 0));

        Assert.Equal(0, Assert.IsType<SavedClub>(store.Load()).LedgerSum);
        store.Verify();
    }

    [Fact]
    public void Verify_refuses_a_balance_that_differs_from_the_ledger()
    {
        var store = ClubStore.Open(DbPath);
        store.CreateClub(Sample("Keepers", "KEP", 5000));
        Execute("UPDATE club SET coins = 4999");

        Assert.Throws<ClubStoreException>(store.Verify);
    }

    [Fact]
    public void Verify_passes_on_an_empty_store()
    {
        ClubStore.Open(DbPath).Verify();
    }

    [Fact]
    public void A_failed_creation_leaves_no_club_and_no_part_of_one()
    {
        var store = ClubStore.Open(DbPath);

        // The second card repeats the first card's number: the insert fails after the club was written.
        var broken = Sample("Keepers", "KEP", 5000) with
        {
            Cards = [new NewCard(1, 101, "starter_pack"), new NewCard(1, 102, "starter_pack")],
            Lineup = TestLineup.Of(1),
        };

        Assert.Throws<ClubStoreException>(() => store.CreateClub(broken));

        Assert.Null(store.Load());
        foreach (var table in new[] { "club", "card", "lineup", "lineup_slot", "ledger" })
        {
            Assert.Equal([0L], Query<long>($"SELECT COUNT(*) FROM {table}"));
        }
    }

    [Fact]
    public void A_lineup_that_names_a_card_the_club_does_not_have_fails_the_creation()
    {
        var store = ClubStore.Open(DbPath);
        var broken = Sample("Keepers", "KEP", 5000) with { Lineup = TestLineup.Of(1, 99) };

        Assert.Throws<ClubStoreException>(() => store.CreateClub(broken));

        Assert.Null(store.Load());
    }

    [Fact]
    public void A_negative_balance_is_refused_and_leaves_no_club()
    {
        var store = ClubStore.Open(DbPath);

        Assert.Throws<ClubStoreException>(() => store.CreateClub(Sample("Keepers", "KEP", -1)));

        Assert.Null(store.Load());
    }

    [Fact]
    public void A_failed_replacement_keeps_the_saved_club()
    {
        var store = ClubStore.Open(DbPath);
        store.CreateClub(Sample("Keepers", "KEP", 5000));
        var broken = Sample("Others", "OTH", 1) with { Lineup = TestLineup.Of(1, 99) };

        Assert.Throws<ClubStoreException>(() => store.CreateClub(broken));

        var club = Assert.IsType<SavedClub>(store.Load());
        Assert.Equal(("Keepers", 5000L, 4), (club.Name, club.Coins, club.Cards.Count));
        store.Verify();
    }

    [Fact]
    public void The_first_creation_makes_no_backup()
    {
        var result = ClubStore.Open(DbPath).CreateClub(Sample("Keepers", "KEP", 5000));

        Assert.Null(result.BackupPath);
        Assert.False(Directory.Exists(Path.Combine(folder, "data", "backups")));
    }

    [Fact]
    public void A_second_creation_copies_the_old_club_to_a_dated_backup_and_replaces_it()
    {
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 1, 21, 5, 9, TimeSpan.Zero));
        var store = ClubStore.Open(DbPath, clock);
        store.CreateClub(Sample("Keepers", "KEP", 5000));
        var other = Sample("Others", "OTH", 700) with { Cards = [new NewCard(1, 201, "starter_pack")], Lineup = TestLineup.Of(1) };

        var result = store.CreateClub(other);

        var backup = Assert.IsType<string>(result.BackupPath);
        Assert.Equal(Path.Combine(folder, "data", "backups", "club-20261201-210509Z.db"), backup);

        // The backup is a club database of its own with the old club in it.
        var old = Assert.IsType<SavedClub>(ClubStore.Open(backup).Load());
        Assert.Equal(("Keepers", 5000L, 4), (old.Name, old.Coins, old.Cards.Count));

        // The saved club is the new one, whole: one ledger row, one card, balance equal.
        var club = Assert.IsType<SavedClub>(store.Load());
        Assert.Equal(("Others", "OTH", 700L, 1), (club.Name, club.Abbreviation, club.Coins, club.Cards.Count));
        Assert.Equal(club.Coins, club.LedgerSum);
        Assert.Equal([1L], Query<long>("SELECT COUNT(*) FROM ledger"));
        store.Verify();
    }

    [Fact]
    public void Two_replacements_in_the_same_second_do_not_overwrite_a_backup()
    {
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 1, 21, 5, 9, TimeSpan.Zero));
        var store = ClubStore.Open(DbPath, clock);
        store.CreateClub(Sample("One", "ONE", 1));
        var first = store.CreateClub(Sample("Two", "TWO", 2)).BackupPath;
        var second = store.CreateClub(Sample("Three", "THR", 3)).BackupPath;

        Assert.NotEqual(first, second);
        Assert.Equal("One", ClubStore.Open(first!).Load()!.Name);
        Assert.Equal("Two", ClubStore.Open(second!).Load()!.Name);
    }

    [Fact]
    public void A_name_with_quotes_and_unusual_characters_is_stored_as_given()
    {
        const string Name = "O'Brien \"Ice\"; DROP TABLE club;--";
        var store = ClubStore.Open(DbPath);
        store.CreateClub(Sample(Name, "O'B", 1));

        Assert.Equal(Name, store.Load()!.Name);
    }

    private static NewClub Sample(string name, string abbreviation, long coins) => new(
        name,
        abbreviation,
        coins,
        [
            new NewCard(1, 101, "starter_pack"),
            new NewCard(2, 102, "starter_pack"),
            new NewCard(3, 103, "starter_squad"),
            new NewCard(4, 104, "starter_squad"),
        ],
        TestLineup.Of(3, 1, 2, 4));

    private List<T> Query<T>(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DbPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(reader.GetFieldValue<T>(0));
        }

        return rows;
    }

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DbPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
