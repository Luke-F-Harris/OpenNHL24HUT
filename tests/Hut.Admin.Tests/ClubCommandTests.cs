using Hut.Core.Champions;
using Hut.Core.Matches;
using Hut.Core.Packs;
using Hut.Core.Rivals;
using Hut.Core.Starter;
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

    [Fact]
    public void The_rivals_standing_ended_periods_and_recent_results_are_printed()
    {
        Save("Keepers", "KEP", 1000);
        var store = ClubStore.Open(ClubStore.PathIn(root), new Clock());
        var rules = LadderConfig.Default with
        {
            PeriodMatches = 2,
            Rewards = Enumerable.Repeat(
                (IReadOnlyList<PeriodReward>)Enumerable.Repeat(new PeriodReward(700, []), 4).ToList(), 6).ToList(),
        };
        var ladder = new RivalsLadder(
            store, CatalogReader.PathIn(root), rules, PackConfig.Default, StarterSquadConfig.Default);
        foreach (var result in new[] { LadderResult.Win, LadderResult.Win, LadderResult.Win, LadderResult.Abandoned, LadderResult.OvertimeLoss })
        {
            var id = store.StartMatch(new NewMatch(
                73, true, new MatchOpponent(0, 2000000100, "Local Owls", "LOW", 79, []), 1, -1, 2, false));
            ladder.Apply(id, result);
        }

        var (code, output, error) = Run();

        Assert.Equal(0, code);
        Assert.Empty(error);
        Assert.Contains("Rivals: Division 5, 1 points, win streak 0", output);
        // The command shows the period length of its own settings, here the default of 10.
        Assert.Contains("period 3: 1 of 10 matches played, 9 left; 0 won, 0 lost, 1 lost in overtime", output);
        Assert.Contains("at the end of the period: 20 points or more promote, 8 or fewer relegate", output);
        Assert.Contains("next opponent's strength bonus: +0.5", output);
        Assert.Contains("ended periods: 2", output);
        Assert.Contains(
            "period 1: Division 6, 6 points, 2 won, 0 lost, 0 lost in overtime; promoted to Division 5; "
            + "reward 700 coins; ended 2026-12-04 12:00:00Z",
            output);
        Assert.Contains("recent results, newest first: 5 of 5", output);
        Assert.Contains("match 5  period 3  overtime loss, 1 points", output);
        Assert.Contains("match 4  period 2  abandoned (a loss), 0 points", output);
    }

    [Fact]
    public void A_club_without_a_rivals_match_shows_the_start_of_the_ladder()
    {
        Save("Keepers", "KEP", 1000);

        var (_, output, _) = Run();

        Assert.Contains("Rivals: Division 6, 0 points, win streak 0", output);
        Assert.Contains("period 1: 0 of 10 matches played, 10 left", output);
        Assert.Contains("at the end of the period: 20 points or more promote\n", output);
    }

    [Fact]
    public void A_club_without_a_champions_run_shows_its_qualifying_wins()
    {
        Save("Keepers", "KEP", 1000);
        var store = ClubStore.Open(ClubStore.PathIn(root), new Clock());
        SquadBattles(store, 2);

        var (_, output, _) = Run();

        Assert.Contains("Champions: no run open, 2 of 3 qualifying wins", output);
        Assert.Contains("ended runs: 0", output);
    }

    [Fact]
    public void The_open_champions_run_its_record_and_the_ended_runs_are_printed()
    {
        Save("Keepers", "KEP", 1000);
        var store = ClubStore.Open(ClubStore.PathIn(root), new Clock());
        var rules = ChampionsConfig.Default with
        {
            RunMatches = 2,
            Rewards = [new ChampionsReward(100, []), new ChampionsReward(200, []), new ChampionsReward(300, [])],
        };
        var runs = new ChampionsRuns(
            store, CatalogReader.PathIn(root), rules, PackConfig.Default, StarterSquadConfig.Default);
        SquadBattles(store, 3);
        foreach (var result in new[] { LadderResult.Win, LadderResult.Abandoned })
        {
            var id = store.StartMatch(Champions());
            runs.Enter(id);
            runs.Apply(id, result);
        }

        SquadBattles(store, 3);
        runs.Standing();
        var open = store.StartMatch(Champions());
        runs.Enter(open);
        runs.Apply(open, LadderResult.OvertimeLoss);

        var (code, output, error) = Run();

        Assert.Equal(0, code);
        Assert.Empty(error);
        Assert.Contains("Champions: run 2 open, 0 won, 1 lost, 1 of 2 matches to play", output);
        Assert.Contains($"match {open}  loss", output);
        Assert.Contains("ended runs: 1", output);
        Assert.Contains("run 1: 1 won, 1 lost; reward 200 coins; ended 2026-12-04 12:00:00Z", output);
    }

    private static NewMatch Champions() => new(
        73, true, new MatchOpponent(0, 2000000100, "Local Owls", "LOW", 79, []), 1, 3, 2, false);

    private static void SquadBattles(ClubStore store, int wins)
    {
        for (var i = 0; i < wins; i++)
        {
            var id = store.StartMatch(new NewMatch(
                72, false, new MatchOpponent(1, 2000000101, "Local Owls", "LOW", 79, []), 1, 2, 3, true));
            var report = "sb" + id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            store.RecordResult(new MatchResult(report, 1, new(2, 1, false, false)), new MatchRewards(0, 0, 0));
        }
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
