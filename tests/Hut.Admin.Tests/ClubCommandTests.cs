using Hut.Core.Matches;
using Hut.Data;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Admin.Tests;

/// <summary>
/// hut-admin club (T-093, T-100): prints the saved club, its players from the catalog. Every player
/// here is made up; the real names of a real catalog appear on the console only.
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
        Assert.Contains("Lineups: 1", output);
        Assert.Contains("Lineup 1 \"Main\" (active): 3 of 75 positions filled, 3 different cards", output);
        Assert.Contains("kept values: none", output);
        // One line per card and one per slot, the made-up names from the catalog.
        Assert.Contains("Madeup1001", output);
        Assert.Contains("Madeup1012", output);
        var lineupAt = output.IndexOf("Lineups:", StringComparison.Ordinal);
        Assert.True(output.IndexOf("Madeup1002", lineupAt, StringComparison.Ordinal) > lineupAt);
    }

    [Fact]
    public void Without_a_catalog_the_cards_show_their_numbers_only()
    {
        Save("Keepers", "KEP", 10);
        File.Delete(CatalogReader.PathIn(root));

        var (code, output, _) = Run();

        Assert.Equal(0, code);
        Assert.Contains("Cards: 12", output);
        Assert.DoesNotContain("Madeup", output);
        Assert.Contains("catalog 1001", output);
    }

    [Fact]
    public void A_catalog_of_an_earlier_format_is_refused_with_the_usual_message()
    {
        Save("Keepers", "KEP", 10);
        MadeUpCatalog.Write(CatalogReader.PathIn(root), MadeUpCatalog.Pool(2), version: "1");

        var (code, _, error) = Run();

        Assert.Equal(1, code);
        Assert.Contains("has format version 1; this program reads version 2.", error);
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
    public void A_club_of_the_earlier_schema_is_shown_as_it_will_be_and_the_file_is_not_changed()
    {
        var players = MadeUpCatalog.Pool(2);
        MadeUpCatalog.Write(CatalogReader.PathIn(root), players);
        var path = ClubStore.PathIn(root);
        ClubOfVersion1.Write(path, players.Select((p, at) => ((long)at + 1, p.GameId)).ToList(), 4321);
        var before = ClubOfVersion1.Dump(path);

        var (code, output, error) = Run();

        Assert.Equal(0, code);
        Assert.Empty(error);
        Assert.Contains("earlier schema", output);
        Assert.Contains("Coins: 4321", output);
        Assert.Contains("Cards: 12", output);
        Assert.Contains("Lineups: 1", output);
        Assert.Contains("goalies 1:", output);
        Assert.Equal(before, ClubOfVersion1.Dump(path));
    }

    [Fact]
    public void The_stored_matches_are_printed_with_opponent_score_outcome_time_and_coins()
    {
        Save("Keepers", "KEP", 1000);
        var clock = new Clock();
        var store = ClubStore.Open(ClubStore.PathIn(root), clock);
        var rewards = new MatchRewards(600, 400, 300);
        NewMatch Against(bool ranked, int place) => new(
            72, ranked, new MatchOpponent(place, 2000000100 + place, "Local Owls", "LOW", 79, []), 1, 2, 3, place == 1);
        store.StartMatch(Against(false, 1));
        store.RecordResult(new MatchResult("a", 1, new(2, 1, false, false)), rewards);
        store.StartMatch(Against(false, 2));
        store.RecordResult(new MatchResult("b", 2, new(0, 1, true, true)), rewards);
        store.StartMatch(Against(true, 2));
        store.EndOpenMatch();
        store.StartMatch(Against(false, 1));

        var (code, output, error) = Run();

        Assert.Equal(0, code);
        Assert.Empty(error);
        Assert.Contains("Coins: 2000 (ledger sum 2000)", output);
        Assert.Contains("Matches: 4", output);
        Assert.Contains(
            "match 1  mode 72 (unranked)  against Local Owls [LOW], opponent 1, overall 79  home  difficulty 2  period 3", output);
        Assert.Contains("started 2026-12-04 12:00:00Z; finished 2026-12-04 12:00:00Z: win 2-1, 600 coins", output);
        Assert.Contains("overtime loss 0-1 after a shootout, 400 coins", output);
        Assert.Contains("abandoned 2026-12-04 12:00:00Z: loss, 0 coins", output);
        Assert.Contains("open: no result yet", output);
    }

    [Fact]
    public void Bought_packs_and_the_cards_in_the_inbox_are_printed()
    {
        Save("Keepers", "KEP", 1000);
        var store = ClubStore.Open(ClubStore.PathIn(root), new Clock());
        var first = store.BuyPack(11, 100, () => [1001, 1002]).Pack!;
        store.OpenPack(first.Ticket);
        var second = store.BuyPack(13, 200, () => [1003]).Pack!;

        var (code, output, error) = Run();

        Assert.Equal(0, code);
        Assert.Empty(error);
        Assert.Contains("Coins: 700 (ledger sum 700)", output);
        Assert.Contains("Cards: 14 (2 in the inbox)", output);
        Assert.Contains("card 13  bought_pack  inbox  catalog 1001", output);
        Assert.Contains("Unopened packs: 1", output);
        Assert.Contains($"ticket {second.Ticket}  pack 13  bought 2026-12-04 12:00:00Z", output);
        Assert.Contains("    card 15  catalog 1003  Madeup1003", output);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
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
        var players = MadeUpCatalog.Pool(2);
        MadeUpCatalog.Write(CatalogReader.PathIn(root), players);
        ClubStore.Open(ClubStore.PathIn(root)).CreateClub(new NewClub(
            name,
            abbreviation,
            coins,
            players.Select((p, at) => new NewCard(at + 1, p.GameId, at < 10 ? "starter_pack" : "starter_squad")).ToList(),
            TestLineup.Of(1, 3, 2)));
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
