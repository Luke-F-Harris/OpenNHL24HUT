using System.Text.Json;
using Hut.Core.Config;

namespace Hut.Core.Tests;

/// <summary>The temporary player list of T-090. Every player here is made up.</summary>
public sealed class PlayerListTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("hut-players-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void The_list_stands_in_the_catalog_folder_of_the_local_data() =>
        Assert.Equal(Path.Combine("local", "catalog", "player-list.json"), PlayerList.PathIn("local"));

    [Fact]
    public void A_list_that_does_not_exist_is_no_list() =>
        Assert.Null(PlayerList.Load(Path.Combine(folder, "none.json")));

    [Fact]
    public void Players_are_read_in_file_order_with_their_values()
    {
        var list = Load(Players(12));

        Assert.Equal(12, list.Players.Count);
        var first = list.Players[0];
        Assert.Equal(("Testy1", "Madeup1"), (first.FirstName, first.LastName));
        Assert.Equal((1001, 2001, 31), (first.GameId, first.ArtId, first.TeamId));
        Assert.Equal(71, first.Overall);
        Assert.Equal([61, 62, 63, 64, 65], first.Ratings);
        Assert.True(first.InPack);
        Assert.False(list.Players[10].InPack);
    }

    [Theory]
    [InlineData("C", 0)]
    [InlineData("LW", 1)]
    [InlineData("RW", 2)]
    [InlineData("LD", 3)]
    [InlineData("RD", 4)]
    [InlineData("G", 5)]
    public void A_position_is_read_as_the_roster_number(string text, int number)
    {
        var players = Players(10);
        players[0]["position"] = text;

        Assert.Equal(number, Load(players).Players[0].Position);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(11)]
    public void Exactly_ten_players_must_be_marked_for_the_pack(int marked)
    {
        var players = Players(12);
        for (var i = 0; i < players.Count; i++)
        {
            players[i]["pack"] = i < marked;
        }

        Assert.Contains("10", Refused(players).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("first_name", "")]
    [InlineData("last_name", "  ")]
    [InlineData("last_name", 5)]
    [InlineData("position", "D")]
    [InlineData("game_id", 0)]
    [InlineData("game_id", 1.5)]
    [InlineData("game_id", 1002)] // the second player's number
    [InlineData("art_id", -1)]
    [InlineData("team_id", -1)]
    [InlineData("overall", 100)]
    [InlineData("overall", -1)]
    [InlineData("ratings", new[] { 1, 2, 3, 4 })]
    [InlineData("ratings", new[] { 1, 2, 3, 4, 5, 6 })]
    [InlineData("ratings", new[] { 1, 2, 3, 4, 100 })]
    [InlineData("pack", "yes")]
    public void A_wrong_value_is_refused_with_its_name(string key, object value)
    {
        var players = Players(10);
        players[0][key] = value;

        Assert.Contains(key, Refused(players).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("first_name")]
    [InlineData("position")]
    [InlineData("game_id")]
    [InlineData("art_id")]
    [InlineData("team_id")]
    [InlineData("overall")]
    [InlineData("ratings")]
    public void A_missing_value_is_refused(string key)
    {
        var players = Players(10);
        players[0].Remove(key);

        Assert.Contains(key, Refused(players).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{ "players": [ 1 ] }""")]
    public void A_damaged_file_is_refused_with_its_path(string text)
    {
        var path = Write(text);

        var error = Assert.Throws<ConfigException>(() => PlayerList.Load(path));

        Assert.Contains(path, error.Message, StringComparison.Ordinal);
    }

    private static List<Dictionary<string, object>> Players(int count) =>
        Enumerable.Range(1, count).Select(i => new Dictionary<string, object>
        {
            ["first_name"] = $"Testy{i}",
            ["last_name"] = $"Madeup{i}",
            ["position"] = "C",
            ["game_id"] = 1000 + i,
            ["art_id"] = 2000 + i,
            ["team_id"] = 30 + i,
            ["overall"] = 70 + i,
            ["ratings"] = new[] { 61, 62, 63, 64, 65 },
            ["pack"] = i <= 10,
        }).ToList();

    private string Write(string text)
    {
        var path = Path.Combine(folder, "player-list.json");
        File.WriteAllText(path, text);
        return path;
    }

    private string Write(List<Dictionary<string, object>> players) =>
        Write(JsonSerializer.Serialize(new { players }));

    private PlayerList Load(List<Dictionary<string, object>> players) =>
        Assert.IsType<PlayerList>(PlayerList.Load(Write(players)));

    private ConfigException Refused(List<Dictionary<string, object>> players)
    {
        var path = Write(players);
        return Assert.Throws<ConfigException>(() => PlayerList.Load(path));
    }
}
