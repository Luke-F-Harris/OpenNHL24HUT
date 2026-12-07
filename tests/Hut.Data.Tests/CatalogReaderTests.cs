using System.Security.Cryptography;
using Hut.Core.Jerseys;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>The read-only reader of catalog.db (T-100). Every catalog here is made up.</summary>
public sealed class CatalogReaderTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-catalog-" + Guid.NewGuid().ToString("N"));

    private string CatalogPath => CatalogReader.PathIn(folder);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_catalog_stands_in_the_data_folder_beside_the_club()
    {
        Assert.Equal(Path.Combine(folder, "data", "catalog.db"), CatalogPath);
        Assert.Equal(Path.GetDirectoryName(ClubStore.PathIn(folder)), Path.GetDirectoryName(CatalogPath));
    }

    [Fact]
    public void A_missing_file_is_reported_and_not_created()
    {
        var error = Assert.Throws<CatalogReadException>(() => CatalogReader.Open(CatalogPath));

        Assert.Contains("does not exist", error.Message);
        Assert.False(File.Exists(CatalogPath));
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void A_file_that_is_not_a_catalog_is_reported()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath)!);
        File.WriteAllText(CatalogPath, "this is not a database file, only text that is long enough to look odd");

        Assert.Throws<CatalogReadException>(() => CatalogReader.Open(CatalogPath));
    }

    [Theory]
    [InlineData("1")] // a catalog from before the jersey data (T-136)
    [InlineData("3")]
    public void Another_format_version_is_reported(string version)
    {
        MadeUpCatalog.Write(CatalogPath, MadeUpCatalog.Pool(1), version: version);

        var error = Assert.Throws<CatalogReadException>(() => CatalogReader.Open(CatalogPath));

        Assert.Contains($"has format version {version}; this program reads version 2.", error.Message);
    }

    [Fact]
    public void The_jersey_numbers_and_the_stock_jerseys_come_back()
    {
        var pool = MadeUpCatalog.Pool(1).Select((p, i) => p with { JerseyNumber = i == 0 ? null : i }).ToList();
        StockJersey[] jerseys = [new(3, 7, true, false), new(3, 8, false, true)];
        MadeUpCatalog.Write(CatalogPath, pool, jerseys: jerseys);
        var reader = CatalogReader.Open(CatalogPath);

        Assert.Equal([null, 1, 2, 3, 4, 5], reader.Players().Select(p => p.JerseyNumber));
        Assert.Equal(1, reader.Players([1002]).Single().JerseyNumber);
        Assert.Equal(jerseys, reader.StockJerseys());
    }

    [Fact]
    public void The_players_come_back_with_their_columns_and_attributes()
    {
        var pool = MadeUpCatalog.Pool(2);
        MadeUpCatalog.Write(CatalogPath, pool);

        var players = CatalogReader.Open(CatalogPath).Players();

        Assert.Equal(pool.Count, players.Count);
        Assert.Equal(pool.Select(p => p.ToCatalogPlayer()).Select(Describe), players.Select(Describe));
        var skater = players[0];
        Assert.Equal(pool[0].Attributes, skater.Attributes);
    }

    [Fact]
    public void A_player_without_a_rating_record_has_no_overall_and_a_team_of_minus_one_is_kept()
    {
        var player = MadeUpCatalog.Pool(1)[0] with { Overall = null, Team = -1, HasPortrait = false };
        MadeUpCatalog.Write(CatalogPath, [player]);

        var read = Assert.Single(CatalogReader.Open(CatalogPath).Players());

        Assert.Null(read.Overall);
        Assert.Equal(-1, read.Team);
        Assert.False(read.HasPortrait);
    }

    [Fact]
    public void A_player_without_attributes_has_an_empty_map()
    {
        var player = MadeUpCatalog.Pool(1)[0] with { Attributes = new Dictionary<string, int>() };
        MadeUpCatalog.Write(CatalogPath, [player]);

        Assert.Empty(Assert.Single(CatalogReader.Open(CatalogPath).Players()).Attributes);
    }

    [Fact]
    public void Players_by_game_number_return_only_those_the_catalog_holds()
    {
        var pool = MadeUpCatalog.Pool(3);
        MadeUpCatalog.Write(CatalogPath, pool);

        var players = CatalogReader.Open(CatalogPath).Players([pool[4].GameId, 999999, pool[1].GameId, pool[4].GameId]);

        Assert.Equal([pool[4].GameId, pool[1].GameId], players.Select(p => p.GameId));
        Assert.Equal(pool[4].Attributes, players[0].Attributes);
    }

    [Fact]
    public void The_team_numbers_and_the_player_count_are_counted()
    {
        MadeUpCatalog.Write(CatalogPath, MadeUpCatalog.Pool(2), teams: [3, 5, 7]);
        var reader = CatalogReader.Open(CatalogPath);

        Assert.Equal(12, reader.PlayerCount());
        Assert.Equal(new HashSet<int> { 3, 5, 7 }, reader.TeamIds());
    }

    [Fact]
    public void Reading_changes_nothing_and_leaves_no_side_files()
    {
        MadeUpCatalog.Write(CatalogPath, MadeUpCatalog.Pool(2));
        var before = SHA256.HashData(File.ReadAllBytes(CatalogPath));
        var reader = CatalogReader.Open(CatalogPath);

        _ = reader.Players();
        _ = reader.TeamIds();
        SqliteConnection.ClearAllPools();

        Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(CatalogPath)));
        Assert.Equal([CatalogPath], Directory.GetFiles(Path.GetDirectoryName(CatalogPath)!));
    }

    private static string Describe(Hut.Core.Starter.CatalogPlayer p) =>
        $"{p.GameId}/{p.ArtId}/{p.FirstName}/{p.LastName}/{p.Position}/{p.Team}/{p.Overall}/{p.HasPortrait}/"
        + string.Join(",", p.Attributes.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => $"{a.Key}={a.Value}"));
}
