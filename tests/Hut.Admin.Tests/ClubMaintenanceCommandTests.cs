using Hut.Data;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Admin.Tests;

/// <summary>
/// hut-admin backup, restore and reset (T-105, REQ-102). Everything happens in a temporary
/// local data folder; every player is made up.
/// </summary>
public sealed class ClubMaintenanceCommandTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "hut-admin-keep-" + Guid.NewGuid().ToString("N"));

    private string DbPath => ClubStore.PathIn(root);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Backup_writes_a_copy_and_names_it()
    {
        Save("Keepers");

        var (code, output, error) = Run("", "backup");

        Assert.Equal(0, code);
        Assert.Empty(error);
        var copy = Assert.Single(BackupFiles());
        Assert.Contains(copy, output);
        Assert.Contains("Keepers [KEP]", output);
        Assert.Equal("Keepers", ClubStore.Open(copy).Load()!.Name);
    }

    [Fact]
    public void Backup_without_a_database_fails_and_creates_none()
    {
        var (code, _, error) = Run("", "backup");

        Assert.Equal(1, code);
        Assert.Contains("no club database", error);
        Assert.False(File.Exists(DbPath));
    }

    [Fact]
    public void Restore_brings_the_club_back_and_names_the_copy_of_the_one_it_replaced()
    {
        Save("First");
        Run("", "backup");
        var copy = Assert.Single(BackupFiles());
        File.Move(copy, copy = Path.Combine(root, "mine.db"));
        File.Delete(DbPath);
        Save("Second");

        var (code, output, error) = Run("", "restore", copy);

        Assert.Equal(0, code);
        Assert.Empty(error);
        Assert.Equal("First", ClubStore.Open(DbPath).Load()!.Name);
        var kept = Assert.Single(BackupFiles());
        Assert.Contains(kept, output);
        Assert.Contains("First [KEP]", output);
        Assert.Equal("Second", ClubStore.Open(kept).Load()!.Name);
    }

    [Fact]
    public void Restore_of_a_damaged_file_fails_with_the_current_club_unchanged()
    {
        Save("Keepers");
        var damaged = Path.Combine(root, "damaged.db");
        File.WriteAllText(damaged, "not a database, only some text that is long enough for a header ..........");
        var before = File.ReadAllBytes(DbPath);

        var (code, _, error) = Run("", "restore", damaged);

        Assert.Equal(1, code);
        Assert.Contains("damaged.db", error);
        Assert.Contains("unchanged", error);
        Assert.Equal(before, File.ReadAllBytes(DbPath));
        Assert.Empty(BackupFiles());
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("no\n")]
    [InlineData("y\n")]
    public void Reset_without_the_confirmation_word_changes_nothing(string typed)
    {
        Save("Keepers");
        var before = File.ReadAllBytes(DbPath);

        var (code, output, _) = Run(typed, "reset");

        Assert.Equal(1, code);
        Assert.Contains("Keepers [KEP]", output);
        Assert.Contains("Type reset", output);
        Assert.Contains("cancelled", output);
        Assert.Equal(before, File.ReadAllBytes(DbPath));
        Assert.Empty(BackupFiles());
    }

    [Theory]
    [InlineData("reset\n")]
    // What Windows PowerShell 5.1 sends for 'reset' | dotnet run: a byte order mark first.
    [InlineData("\uFEFFreset\r\n")]
    public void Reset_after_the_confirmation_word_backs_up_and_leaves_no_club(string typed)
    {
        Save("Keepers");

        var (code, output, error) = Run(typed, "reset");

        Assert.Equal(0, code);
        Assert.Empty(error);
        var kept = Assert.Single(BackupFiles());
        Assert.Contains(kept, output);
        Assert.Equal("Keepers", ClubStore.Open(kept).Load()!.Name);
        Assert.Contains("No club is saved", Run("", "club").Output);
    }

    [Fact]
    public void Reset_with_no_club_asks_nothing()
    {
        var (code, output, _) = Run("", "reset");

        Assert.Equal(0, code);
        Assert.Contains("No club is saved", output);
        Assert.DoesNotContain("Type reset", output);
        Assert.False(File.Exists(DbPath));
        Assert.Empty(BackupFiles());
    }

    [Theory]
    [InlineData("backup")]
    [InlineData("restore")]
    [InlineData("reset")]
    public void While_the_server_runs_the_command_is_refused(string command)
    {
        Save("Keepers");
        var copy = Path.Combine(root, "mine.db");
        File.Copy(DbPath, copy);
        var before = File.ReadAllBytes(DbPath);

        using var server = ClubLock.ForServer(DbPath);
        var (code, _, error) = command == "restore" ? Run("", command, copy) : Run("reset\n", command);

        Assert.Equal(1, code);
        Assert.Contains("server is running", error);
        Assert.Contains("stop-server.ps1", error);
        Assert.Equal(before, File.ReadAllBytes(DbPath));
        Assert.Empty(BackupFiles());
    }

    [Theory]
    [InlineData("restore")]
    [InlineData("restore", "--config", "x")]
    [InlineData("backup", "extra")]
    [InlineData("reset", "--yes", "1")]
    public void Wrong_arguments_show_the_usage(params string[] args)
    {
        var error = new StringWriter();

        Assert.Equal(1, AdminCli.Run(args, new StringWriter(), error));
        Assert.Contains("hut-admin restore <backup file>", error.ToString());
    }

    private void Save(string name)
    {
        var players = MadeUpCatalog.Pool(1);
        ClubStore.Open(DbPath).CreateClub(new NewClub(
            name,
            "KEP",
            10,
            players.Select((p, at) => new NewCard(at + 1, p.GameId, "starter_pack")).ToList(),
            TestLineup.Of(1, 2)));
    }

    private string[] BackupFiles()
    {
        var folder = Path.Combine(root, "data", "backups");
        return Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
    }

    private (int Code, string Output, string Error) Run(string typed, params string[] args)
    {
        var config = Path.Combine(root, "hut.jsonc");
        Directory.CreateDirectory(root);
        File.WriteAllText(config, "{ \"paths\": { \"local_root\": " + System.Text.Json.JsonSerializer.Serialize(root) + " } }");
        var output = new StringWriter { NewLine = "\n" };
        var error = new StringWriter { NewLine = "\n" };
        var code = AdminCli.Run([.. args, "--config", config], output, error, new StringReader(typed));
        return (code, output.ToString(), error.ToString());
    }
}
