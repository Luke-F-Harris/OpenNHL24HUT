using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>
/// The migration of T-125 (schema 4): a saved club keeps its data and its cards are in the
/// collection. Made-up clubs of version 1, which runs the whole chain, and of version 3.
/// </summary>
public sealed class PackMigrationTests : IDisposable
{
    private const string At = ClubOfVersion1.CreatedAt;

    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-pack-migration-" + Guid.NewGuid().ToString("N"));
    private readonly List<MadeUpCatalog.Player> pool = MadeUpCatalog.Pool(4);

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
    public void A_club_of_version_1_keeps_its_data_with_every_card_in_the_collection()
    {
        MadeUpCatalog.Write(Path.Combine(folder, "data", "catalog.db"), pool);
        ClubOfVersion1.Write(DbPath, pool.Select((p, i) => ((long)i + 1, p.GameId)).ToList(), 5000);
        var ledger = Rows("ledger");

        var store = ClubStore.Open(DbPath);

        var club = store.Load()!;
        Assert.Equal(Migrations.All.Count, store.SchemaVersion);
        Assert.Equal(("Keepers", "KEP", 5000L, 5000L), (club.Name, club.Abbreviation, club.Coins, club.LedgerSum));
        Assert.Equal(pool.Select((p, i) => ((long)i + 1, p.GameId, "starter_squad", CardPile.Collection)), Cards(club));
        Assert.Equal(ledger, Rows("ledger"));
        Assert.Empty(club.Packs);
        Assert.Equal(pool.Count, LastCard());
        Assert.EndsWith($"-before-v{Migrations.All.Count}.db", store.MigrationBackupPath);
    }

    [Fact]
    public void A_club_of_version_3_keeps_its_lineups_values_matches_and_ledger()
    {
        Version3();
        string[] tables = ["club", "ledger", "lineup", "lineup_slot", "match"];
        var before = tables.ToDictionary(t => t, Rows);
        var preview = ClubStore.Preview(DbPath)!;
        Assert.True(preview.NeedsMigration);

        var store = ClubStore.Open(DbPath);

        var club = store.Load()!;
        Assert.Equal(Migrations.All.Count, store.SchemaVersion);
        Assert.Equal([(1L, 1001, "starter_squad", CardPile.Collection), (7L, 1002, "starter_pack", CardPile.Collection)], Cards(club));
        Assert.Equal([7L, 1], club.ActiveLineup.Positions.Take(2));
        Assert.Equal([1, 2, 3], club.ActiveLineup.Values.Strategies!);
        Assert.Equal(600, Assert.Single(club.Matches).Reward);
        Assert.Equal((5600L, 5600L), (club.Coins, club.LedgerSum));
        // The club row gains the last card number; everything else is as it was.
        Assert.NotEmpty(before["match"]);
        Assert.Equal(before["club"].Select(row => row + "|7"), Rows("club"));
        Assert.All(tables.Skip(1), t => Assert.Equal(before[t], Rows(t)));
        Assert.Equal(7, LastCard());
        Assert.Equal(Cards(preview.Club!), Cards(club));
        store.Verify();
    }

    [Fact]
    public void A_migration_that_fails_leaves_the_database_as_it_was()
    {
        Version3();
        Execute("CREATE TABLE pack_open (x, y)");
        var before = ClubOfVersion1.Dump(DbPath);

        Assert.Throws<ClubStoreException>(() => ClubStore.Open(DbPath));

        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));
    }

    [Fact]
    public void A_backup_of_version_3_is_still_restored_and_read()
    {
        Version3();
        var before = ClubOfVersion1.Dump(DbPath);
        string backup;
        using (var maintenance = ClubMaintenance.Begin(DbPath))
        {
            backup = maintenance.Backup();
        }

        ClubStore.Open(DbPath);
        using (var maintenance = ClubMaintenance.Begin(DbPath))
        {
            Assert.Equal(2, maintenance.Restore(backup).Club!.Cards.Count);
        }

        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));
    }

    private static IReadOnlyList<(long, int, string, CardPile)> Cards(SavedClub club) =>
        club.Cards.Select(c => (c.Id, c.CatalogId, c.Source, c.Pile)).ToList();

    // A database as the program before T-125 left it: the first three migrations (the second one's
    // two parts of SQL around no rows to rewrite) and a club.
    private void Version3()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DbPath)!);
        Execute("PRAGMA journal_mode = WAL");
        Execute("CREATE TABLE schema_version (version INTEGER PRIMARY KEY, applied_at TEXT NOT NULL)");
        Execute(Migrations.All[0].Sql);
        Execute(Migrations.All[1].Sql);
        Execute("DROP TABLE lineup_slot_v1; CREATE UNIQUE INDEX lineup_one_active ON lineup (is_active) WHERE is_active = 1");
        Execute(Migrations.All[2].Sql);
        Execute($"INSERT INTO schema_version VALUES (1, '{At}'), (2, '{At}'), (3, '{At}')");
        Execute($"INSERT INTO club (id, name, abbreviation, created_at, coins) VALUES (1, 'Keepers', 'KEP', '{At}', 5600)");
        Execute($"INSERT INTO card (id, catalog_id, acquired_at, source) VALUES (1, 1001, '{At}', 'starter_squad'), (7, 1002, '{At}', 'starter_pack')");
        Execute($"INSERT INTO lineup (id, name, is_active, updated_at, stgy) VALUES (1, 'Main', 1, '{At}', x'010203')");
        for (var slot = 1; slot <= 75; slot++)
        {
            var card = slot switch { 1 => "7", 2 => "1", _ => "NULL" };
            Execute($"INSERT INTO lineup_slot VALUES (1, {slot}, {card})");
        }

        Execute($"INSERT INTO ledger (at, kind, coins_delta) VALUES ('{At}', 'starting_coins', 5000), ('{At}', 'match_reward', 600)");
        Execute(
            "INSERT INTO \"match\" (mode, ranked, state, seed, opponent_json, difficulty, period_length, home, started_at, "
            + "finished_at, score_for, score_against, overtime, shootout, outcome, reward, report_hash) VALUES (72, 0, 'finished', 1, "
            + "'{\"Place\":1,\"UserId\":5,\"Name\":\"Made up\",\"Abbreviation\":\"MU\",\"Overall\":75,\"Players\":[]}', 2, 5, 1, "
            + $"'{At}', '{At}', 3, 1, 0, 0, 'win', 600, 'hash')");
    }

    private List<string> Rows(string table) => ClubOfVersion1.Dump(DbPath)
        .Split('\n').Where(line => line.StartsWith(table + ":", StringComparison.Ordinal)).ToList();

    private long LastCard() => (long)Execute("SELECT last_card FROM club")!;

    private object? Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DbPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
