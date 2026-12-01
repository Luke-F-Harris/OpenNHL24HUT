using Hut.Core.Config;
using Hut.Data;
using Microsoft.Data.Sqlite;

namespace Hut.Admin.Tests;

/// <summary>
/// hut-admin club (T-093): prints the saved club. Every player here is made up; the real
/// names of a real list appear on the console only.
/// </summary>
public sealed class ClubCommandTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "hut-admin-club-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void A_missing_database_says_no_club_and_creates_no_file()
    {
        var (code, output, _) = Run();

        Assert.Equal(0, code);
        Assert.Contains("No club is saved", output);
        Assert.False(File.Exists(ClubStore.PathIn(root)));
    }

    [Fact]
    public void An_empty_database_says_no_club()
    {
        ClubStore.Open(ClubStore.PathIn(root));

        var (code, output, _) = Run();

        Assert.Equal(0, code);
        Assert.Contains("No club is saved", output);
    }

    [Fact]
    public void The_saved_club_is_printed_with_name_abbreviation_coins_cards_and_lineup()
    {
        Save("Keepers", "KEP", 4321);

        var (code, output, error) = Run();

        Assert.Equal(0, code);
        Assert.Empty(error);
        Assert.Contains("Keepers [KEP]", output);
        Assert.Contains("Coins: 4321", output);
        Assert.Contains("ledger sum 4321", output);
        Assert.Contains("Cards: 12", output);
        Assert.Contains("Lineup: 3 slots", output);
        // One line per card and one per slot, the made-up names from the list.
        Assert.Contains("Madeup1", output);
        Assert.Contains("Madeup12", output);
        var lineupAt = output.IndexOf("Lineup:", StringComparison.Ordinal);
        Assert.True(output.IndexOf("Madeup2", lineupAt, StringComparison.Ordinal) > lineupAt);
    }

    [Fact]
    public void Without_a_player_list_the_cards_show_their_numbers_only()
    {
        Save("Keepers", "KEP", 10);
        File.Delete(PlayerList.PathIn(root));

        var (code, output, _) = Run();

        Assert.Equal(0, code);
        Assert.Contains("Cards: 12", output);
        Assert.DoesNotContain("Madeup", output);
        Assert.Contains("catalog 1001", output);
    }

    [Fact]
    public void A_balance_that_differs_from_the_ledger_is_reported_and_fails()
    {
        Save("Keepers", "KEP", 10);
        using (var connection = new SqliteConnection($"Data Source={ClubStore.PathIn(root)};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE club SET coins = 11";
            command.ExecuteNonQuery();
        }

        var (code, output, error) = Run();

        Assert.Equal(1, code);
        Assert.Contains("Coins: 11", output);
        Assert.Contains("differs from the ledger", error);
    }

    [Fact]
    public void Other_options_are_refused()
    {
        var error = new StringWriter();

        Assert.Equal(1, AdminCli.Run(["club", "--log", "x"], new StringWriter(), error));
        Assert.Contains("hut-admin club", error.ToString());
    }

    private void Save(string name, string abbreviation, long coins)
    {
        var players = Enumerable.Range(1, 12).Select(i => new PlayerEntry(
            $"Testy{i}", $"Madeup{i}", (i - 1) % 6, 1000 + i, 2000 + i, 30 + i, 70 + i, [1, 2, 3, 4, 5], InPack: i <= 10)).ToList();
        Directory.CreateDirectory(Path.GetDirectoryName(PlayerList.PathIn(root))!);
        File.WriteAllText(
            PlayerList.PathIn(root),
            "{ \"players\": ["
            + string.Join(",", players.Select(p =>
                $"{{\"first_name\":\"{p.FirstName}\",\"last_name\":\"{p.LastName}\",\"position\":\"{new[] { "C", "LW", "RW", "LD", "RD", "G" }[p.Position]}\","
                + $"\"game_id\":{p.GameId},\"art_id\":{p.ArtId},\"team_id\":{p.TeamId},\"overall\":{p.Overall},"
                + $"\"ratings\":[1,2,3,4,5],\"pack\":{(p.InPack ? "true" : "false")}}}"))
            + "] }");
        ClubStore.Open(ClubStore.PathIn(root)).CreateClub(new NewClub(
            name,
            abbreviation,
            coins,
            players.Select((p, at) => new NewCard(at + 1, p.GameId, p.InPack ? "starter_pack" : "starter_squad")).ToList(),
            [1, 3, 2]));
    }

    private (int Code, string Output, string Error) Run()
    {
        var config = Path.Combine(root, "hut.jsonc");
        Directory.CreateDirectory(root);
        File.WriteAllText(config, "{ \"paths\": { \"local_root\": " + System.Text.Json.JsonSerializer.Serialize(root) + " } }");
        var output = new StringWriter { NewLine = "\n" };
        var error = new StringWriter { NewLine = "\n" };
        var code = AdminCli.Run(["club", "--config", config], output, error);
        return (code, output.ToString(), error.ToString());
    }
}
