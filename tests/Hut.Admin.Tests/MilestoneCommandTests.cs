using Hut.Core.Config;
using Hut.Core.Milestones;
using Hut.Data;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Admin.Tests;

/// <summary>
/// The milestones in hut-admin (T-170, REQ-026): club lists the progress, reset-milestones clears
/// it after a backup. Everything happens in a temporary local data folder; every player is made up.
/// </summary>
public sealed class MilestoneCommandTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "hut-admin-ms-" + Guid.NewGuid().ToString("N"));

    private string DbPath => ClubStore.PathIn(root);

    private string ConfigPath => Path.Combine(root, "hut.jsonc");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Club_lists_every_milestone_with_its_count_and_state()
    {
        SaveWithProgress();

        var (code, output, error) = Run("", "club");

        Assert.Equal(0, code);
        Assert.Empty(error);
        Assert.Contains("Milestones: 1 collected, 1 waiting to be collected, of 3", output);
        Assert.Contains("  Career\n", output);
        Assert.Contains("    101  Play 10 matches: 3 of 10, in progress", output);
        Assert.Contains("    103  Win a match: 1 of 1, complete, waiting to be collected", output);
        Assert.Contains("    105  Score 2 goals: 2 of 2, collected", output);
    }

    [Fact]
    public void Club_says_when_the_settings_have_no_milestones()
    {
        SaveWithProgress();

        var (code, output, _) = Run("", "club", milestones: false);

        Assert.Equal(0, code);
        Assert.Contains("Milestones: none in the settings", output);
    }

    [Fact]
    public void Reset_milestones_clears_the_progress_after_a_backup_and_keeps_the_club()
    {
        SaveWithProgress();
        var coins = ClubStore.Open(DbPath).Load()!.Coins;

        var (code, output, error) = Run("reset\n", "reset-milestones");

        Assert.Equal(0, code);
        Assert.Empty(error);
        var kept = Assert.Single(BackupFiles());
        Assert.Contains(kept, output);
        Assert.Equal(3, ClubStore.Open(kept).MilestoneProgress().Count);
        var store = ClubStore.Open(DbPath);
        Assert.Empty(store.MilestoneProgress());
        Assert.Equal(coins, store.Load()!.Coins);
        Assert.Equal(coins, store.Load()!.LedgerSum);
        // The match counted before can be counted again, as for a new list.
        Assert.True(store.CountMatchForMilestones(1, [new MilestoneIncrement(101, 1, 10)]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("y\n")]
    public void Reset_milestones_without_the_confirmation_word_changes_nothing(string typed)
    {
        SaveWithProgress();
        var before = File.ReadAllBytes(DbPath);

        var (code, output, _) = Run(typed, "reset-milestones");

        Assert.Equal(1, code);
        Assert.Contains("Type reset", output);
        Assert.Contains("cancelled", output);
        Assert.Equal(before, File.ReadAllBytes(DbPath));
        Assert.Empty(BackupFiles());
    }

    [Fact]
    public void Reset_milestones_with_no_club_or_no_progress_asks_nothing()
    {
        var (code, output, _) = Run("", "reset-milestones");
        Assert.Equal(0, code);
        Assert.Contains("nothing to reset", output);
        Assert.False(File.Exists(DbPath));

        Save();
        (code, output, _) = Run("", "reset-milestones");

        Assert.Equal(0, code);
        Assert.Contains("nothing to reset", output);
        Assert.DoesNotContain("Type reset", output);
        Assert.Empty(BackupFiles());
    }

    [Fact]
    public void Reset_milestones_is_refused_while_the_server_runs()
    {
        SaveWithProgress();
        var before = File.ReadAllBytes(DbPath);

        using var server = ClubLock.ForServer(DbPath);
        var (code, _, error) = Run("reset\n", "reset-milestones");

        Assert.Equal(1, code);
        Assert.Contains("server is running", error);
        Assert.Equal(before, File.ReadAllBytes(DbPath));
        Assert.Empty(BackupFiles());
    }

    private void Save()
    {
        var players = MadeUpCatalog.Pool(1);
        ClubStore.Open(DbPath).CreateClub(new NewClub(
            "Keepers",
            "KEP",
            10,
            players.Select((p, at) => new NewCard(at + 1, p.GameId, "starter_pack")).ToList(),
            TestLineup.Of(1, 2)));
    }

    // 101 is at 3 of 10, 103 is complete, 105 is collected.
    private void SaveWithProgress()
    {
        Save();
        WriteConfig(milestones: true);
        var config = HutConfig.Load(ConfigPath);
        var store = ClubStore.Open(DbPath);
        store.CountMatchForMilestones(1,
        [
            new MilestoneIncrement(101, 3, 10), new MilestoneIncrement(103, 1, 1), new MilestoneIncrement(105, 2, 2),
        ]);
        new MilestoneService(store, "no-catalog-needed", config.Milestones, config.Packs, config.StarterClub).Collect([105]);
        SqliteConnection.ClearAllPools();
    }

    private void WriteConfig(bool milestones)
    {
        const string list = """
            , "milestones": { "groups": [ { "id": 1, "name": "Career", "category": 1, "milestones": [
              { "id": 101, "description": "Play 10 matches", "event": "games_played", "goal": 10, "coins": 500 },
              { "id": 103, "description": "Win a match", "event": "wins", "goal": 1, "coins": 100 },
              { "id": 105, "description": "Score 2 goals", "event": "goals", "goal": 2, "coins": 200 }
            ] } ] }
            """;
        Directory.CreateDirectory(root);
        File.WriteAllText(
            ConfigPath,
            "{ \"paths\": { \"local_root\": " + System.Text.Json.JsonSerializer.Serialize(root) + " }"
            + (milestones ? list : "") + " }");
    }

    private string[] BackupFiles()
    {
        var folder = Path.Combine(root, "data", "backups");
        return Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
    }

    private (int Code, string Output, string Error) Run(string typed, string command, bool milestones = true)
    {
        WriteConfig(milestones);
        var output = new StringWriter { NewLine = "\n" };
        var error = new StringWriter { NewLine = "\n" };
        var code = AdminCli.Run([command, "--config", ConfigPath], output, error, new StringReader(typed));
        return (code, output.ToString(), error.ToString());
    }
}
