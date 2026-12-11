using System.Globalization;
using Hut.Core.Lineups;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>
/// The migration of a club of schema version 1 to the lineup storage of T-120: it keeps the club,
/// puts the players where the squad reply had them, takes a copy first, leaves the database as it
/// was when it fails, and leaves backups of the earlier version usable. Every card is made up.
/// </summary>
public sealed class LineupMigrationTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-migration-" + Guid.NewGuid().ToString("N"));
    private readonly List<MadeUpCatalog.Player> pool = MadeUpCatalog.Pool(4);

    private string DbPath => Path.Combine(folder, "data", "club.db");

    private string CatalogPath => Path.Combine(folder, "data", "catalog.db");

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
    public void The_migrated_club_keeps_everything_and_the_players_stand_in_their_line_positions()
    {
        OldClub();
        var ledger = Rows(DbPath, "ledger");
        var cards = Rows(DbPath, "card");

        var store = ClubStore.Open(DbPath);

        Assert.Equal(Migrations.All.Count, store.SchemaVersion);
        var club = store.Load()!;
        Assert.Equal(("Keepers", "KEP", 5000L, 5000L), (club.Name, club.Abbreviation, club.Coins, club.LedgerSum));
        Assert.Equal(DateTimeOffset.Parse(ClubOfVersion1.CreatedAt, CultureInfo.InvariantCulture), club.CreatedAt);
        Assert.Equal(Cards(), club.Cards.Select(c => (c.Id, c.CatalogId)));
        Assert.Equal(ledger, Rows(DbPath, "ledger"));
        // A later migration (T-125) puts every card into the collection and adds nothing else to it.
        Assert.Equal(cards.Select(row => row + "|collection|0"), Rows(DbPath, "card"));
        var lineup = Assert.Single(club.Lineups);
        Assert.Equal((1L, "Main", true), (lineup.Id, lineup.Name, lineup.IsActive));
        Assert.Equal(LineupValues.None, lineup.Values);
        var position = pool.ToDictionary(p => p.GameId, p => p.Position);
        Assert.Equal(LineupShape.Fill(Cards().Select(c => (c.Id, position[c.CatalogId])).ToList()), lineup.Positions);
        Assert.Equal([5L, 1, 9], lineup.Positions.Take(3));
        Assert.Equal([19L, 20], lineup.Positions.Skip(64).Take(2));
        Assert.Equal([3L, 7], lineup.Positions.Skip(62).Take(2));
        Assert.Equal(20, lineup.Positions.Distinct().Count(card => card != 0));
        store.Verify();
    }

    [Fact]
    public void A_copy_of_the_database_is_taken_first_and_only_once()
    {
        OldClub();
        var before = ClubOfVersion1.Dump(DbPath);

        var store = ClubStore.Open(DbPath);

        var copy = Assert.IsType<string>(store.MigrationBackupPath);
        Assert.Equal(copy, Assert.Single(Directory.GetFiles(Backups)));
        Assert.EndsWith($"-before-v{Migrations.All.Count}.db", copy);
        Assert.Equal(before, ClubOfVersion1.Dump(copy));
        Assert.Null(ClubStore.Open(DbPath).MigrationBackupPath);
        Assert.Single(Directory.GetFiles(Backups));
    }

    [Fact]
    public void A_new_database_needs_no_catalog_and_no_copy()
    {
        var store = ClubStore.Open(DbPath);

        Assert.Null(store.MigrationBackupPath);
        Assert.False(Directory.Exists(Backups));
    }

    [Theory]
    [InlineData("no catalog")]
    [InlineData("a player gone")]
    [InlineData("a failing write")]
    public void A_migration_that_fails_leaves_the_database_as_it_was(string failure)
    {
        OldClub();
        switch (failure)
        {
            case "no catalog":
                File.Delete(CatalogPath);
                break;
            case "a player gone":
                MadeUpCatalog.Write(CatalogPath, pool.Where(p => p.GameId != Cards()[19].CatalogId));
                break;
            default:
                // The migration's last step, after the new positions are written, meets a name in its way.
                Execute("CREATE TABLE stop (x, y); CREATE INDEX lineup_one_active ON stop (x)");
                break;
        }

        var before = ClubOfVersion1.Dump(DbPath);

        var refused = Assert.Throws<ClubStoreException>(() => ClubStore.Open(DbPath));

        Assert.DoesNotContain("Madeup", refused.Message);
        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));
    }

    [Fact]
    public void A_backup_made_before_the_migration_can_still_be_restored_and_read()
    {
        OldClub();
        var before = ClubOfVersion1.Dump(DbPath);
        string backup;
        using (var maintenance = ClubMaintenance.Begin(DbPath))
        {
            backup = maintenance.Backup();
            Assert.Equal("Keepers", maintenance.Current()!.Name);
        }

        // Backing up changed neither the club nor the copy's version.
        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));
        Assert.Equal(before, ClubOfVersion1.Dump(backup));
        var migrated = ClubStore.Open(DbPath).Load()!;

        using (var maintenance = ClubMaintenance.Begin(DbPath))
        {
            var restored = maintenance.Restore(backup);
            Assert.Equal(("Keepers", 20), (restored.Club!.Name, restored.Club.Cards.Count));
        }

        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));
        var again = ClubStore.Open(DbPath).Load()!;
        Assert.Equal(migrated.Cards, again.Cards);
        Assert.Equal(migrated.ActiveLineup.Positions, again.ActiveLineup.Positions);
    }

    [Fact]
    public void A_reset_of_a_club_not_yet_migrated_keeps_it_as_it_was()
    {
        OldClub();
        var before = ClubOfVersion1.Dump(DbPath);
        using var maintenance = ClubMaintenance.Begin(DbPath);

        var kept = maintenance.Reset();

        Assert.Equal(before, ClubOfVersion1.Dump(kept));
    }

    [Fact]
    public void A_preview_shows_the_migrated_club_and_changes_nothing()
    {
        OldClub();
        var before = ClubOfVersion1.Dump(DbPath);

        var preview = ClubStore.Preview(DbPath)!;

        Assert.True(preview.NeedsMigration);
        Assert.Equal(75, preview.Club!.ActiveLineup.Positions.Count);
        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));
        Assert.False(Directory.Exists(Backups));
        ClubStore.Open(DbPath);
        Assert.False(ClubStore.Preview(DbPath)!.NeedsMigration);
    }

    private static List<string> Rows(string path, string table) => ClubOfVersion1.Dump(path)
        .Split('\n').Where(line => line.StartsWith(table + ":", StringComparison.Ordinal)).ToList();

    // Cards in the order a creation numbered them: by position, 4, 4, 4, 3, 3 and 2 players.
    private List<(long Id, int CatalogId)> Cards() => new[] { 4, 4, 4, 3, 3, 2 }
        .SelectMany((count, position) => pool.Where(p => p.Position == position).Take(count))
        .Select((p, at) => ((long)at + 1, p.GameId))
        .ToList();

    private void OldClub()
    {
        MadeUpCatalog.Write(CatalogPath, pool);
        ClubOfVersion1.Write(DbPath, Cards(), 5000);
    }

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DbPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
