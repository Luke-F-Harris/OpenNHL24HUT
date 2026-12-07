using Hut.Data;
using Hut.Extract.Catalog;
using Hut.Extract.Database;
using Microsoft.Data.Sqlite;

namespace Hut.Extract.Tests;

/// <summary>The catalog reader of the server (T-100) reads what the writer of hut-extract writes (T-098). All made up.</summary>
public sealed class CatalogReaderAgreementTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-agree-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_reader_gets_back_the_players_attributes_teams_and_portrait_flags_the_writer_wrote()
    {
        var path = Path.Combine(folder, "data", "catalog.db");
        var skater = new PlayerRecord(
            100, 5000, "Anna", "Alder", 0, 3, 81, new Dictionary<string, int> { ["skill_skate"] = 70, ["skill_shoot"] = 64 });
        var unrated = new PlayerRecord(101, 5001, "Bo", "Birch", 5, -1, null, new Dictionary<string, int>());
        CatalogWriter.Write(
            path, [unrated, skater], new HashSet<int> { 5000 }, [new TeamRecord(3, "Made Up Foxes", "MUF", 0, 0)], [new JerseyRecord(3, 0, 1, 0, 0, 0)]);

        var reader = CatalogReader.Open(path);
        var players = reader.Players();

        Assert.Equal(2, reader.PlayerCount());
        Assert.Equal([100, 101], players.Select(p => p.GameId));
        Assert.Equal((5000, "Anna", "Alder", 0, 3, 81, true), (
            players[0].ArtId, players[0].FirstName, players[0].LastName, players[0].Position, players[0].Team, players[0].Overall, players[0].HasPortrait));
        Assert.Equal(new Dictionary<string, int> { ["skill_skate"] = 70, ["skill_shoot"] = 64 }, players[0].Attributes);
        Assert.Equal((-1, null, false), (players[1].Team, players[1].Overall, players[1].HasPortrait));
        Assert.Equal(new HashSet<int> { 3 }, reader.TeamIds());
    }
}
