using Hut.Core.Matches;
using Hut.Core.Milestones;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>
/// The stored milestones of T-165 (REQ-026): a match adds once, a reached goal becomes complete, a
/// collected milestone stays collected, and the migration that adds the tables keeps a saved club.
/// Every club here is made up.
/// </summary>
public sealed class MilestoneStorageTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-milestones-" + Guid.NewGuid().ToString("N"));

    private string DbPath => Path.Combine(folder, "data", "club.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static MilestoneIncrement Add(int id, int amount, int goal) => new(id, amount, goal);

    private ClubStore WithClub()
    {
        var store = ClubStore.Open(DbPath);
        store.CreateClub(new NewClub("Keepers", "KEP", 1000, [new NewCard(1, 11, "starter_squad")], TestLineup.Of(1)));
        return store;
    }

    [Fact]
    public void A_new_club_has_no_progress()
    {
        Assert.Empty(WithClub().MilestoneProgress());
    }

    [Fact]
    public void A_match_adds_to_each_milestone_and_a_reached_goal_is_complete()
    {
        var store = WithClub();

        Assert.True(store.CountMatchForMilestones(1, [Add(101, 1, 2), Add(106, 4, 50)]));
        var first = store.MilestoneProgress();
        Assert.Equal([(101, 1L, MilestoneState.InProgress), (106, 4L, MilestoneState.InProgress)],
            first.Select(m => (m.MilestoneId, m.Progress, m.State)));

        Assert.True(store.CountMatchForMilestones(2, [Add(101, 1, 2)]));
        var second = store.MilestoneProgress();
        Assert.Equal([(101, 2L, MilestoneState.Complete), (106, 4L, MilestoneState.InProgress)],
            second.Select(m => (m.MilestoneId, m.Progress, m.State)));
        Assert.Null(second[0].CollectedAt);
    }

    [Fact]
    public void A_match_counts_once()
    {
        var store = WithClub();
        Assert.True(store.CountMatchForMilestones(7, [Add(101, 1, 10)]));
        var before = store.MilestoneProgress();

        Assert.False(store.CountMatchForMilestones(7, [Add(101, 1, 10), Add(102, 5, 10)]));

        Assert.Equal(before, store.MilestoneProgress());
    }

    [Fact]
    public void A_match_with_nothing_to_add_is_still_counted_and_zero_amounts_make_no_row()
    {
        var store = WithClub();

        Assert.True(store.CountMatchForMilestones(3, [Add(101, 0, 5)]));
        Assert.Empty(store.MilestoneProgress());
        Assert.False(store.CountMatchForMilestones(3, [Add(101, 1, 5)]));
    }

    [Fact]
    public void The_same_milestone_twice_in_one_match_adds_both()
    {
        var store = WithClub();

        store.CountMatchForMilestones(1, [Add(101, 2, 3), Add(101, 1, 3)]);

        var row = Assert.Single(store.MilestoneProgress());
        Assert.Equal((3L, MilestoneState.Complete), (row.Progress, row.State));
    }

    [Fact]
    public void Progress_may_pass_the_goal_and_a_collected_milestone_stays_collected()
    {
        var store = WithClub();
        store.CountMatchForMilestones(1, [Add(101, 5, 3)]);
        Execute("UPDATE milestone_progress SET state = 2, collected_at = '2026-12-11T12:00:00.0000000+00:00'");

        store.CountMatchForMilestones(2, [Add(101, 1, 3)]);

        var row = Assert.Single(store.MilestoneProgress());
        Assert.Equal((6L, MilestoneState.Collected), (row.Progress, row.State));
        Assert.NotNull(row.CollectedAt);
    }

    [Fact]
    public void A_raised_goal_does_not_take_back_a_complete_milestone_and_a_lowered_one_completes_at_the_next_count()
    {
        var store = WithClub();
        store.CountMatchForMilestones(1, [Add(101, 3, 10)]);

        store.CountMatchForMilestones(2, [Add(101, 1, 4)]);

        Assert.Equal(MilestoneState.Complete, Assert.Single(store.MilestoneProgress()).State);
    }

    [Fact]
    public void A_saved_club_of_version_6_keeps_its_content_and_gets_empty_tables()
    {
        var store = WithClub();
        store.CountMatchForMilestones(1, [Add(101, 1, 10)]);
        SqliteConnection.ClearAllPools();
        Execute("DROP TABLE champions_match; DROP TABLE champions_run; DROP TABLE milestone_progress; DROP TABLE milestone_counted; DELETE FROM schema_version WHERE version >= 7");
        var before = ClubOfVersion1.Dump(DbPath);

        var opened = ClubStore.Open(DbPath);

        Assert.Equal(Migrations.All.Count, opened.SchemaVersion);
        Assert.EndsWith($"-before-v{Migrations.All.Count}.db", opened.MigrationBackupPath);
        Assert.Empty(opened.MilestoneProgress());
        Assert.Equal("Keepers", opened.Load()!.Name);
        Assert.Equal(before, ClubOfVersion1.Dump(opened.MigrationBackupPath!));
        Assert.True(opened.CountMatchForMilestones(1, [Add(101, 1, 10)]));
        opened.Verify();
    }

    private static readonly MilestoneConfig Config = new([new MilestoneGroup(1, "G", 1,
    [
        new Milestone(1, "Play", MilestoneEvent.GamesPlayed, 0, 2, 10, [], ""),
        new Milestone(2, "Goals", MilestoneEvent.Goals, 0, 100, 10, [], ""),
        new Milestone(3, "Rivals wins", MilestoneEvent.Wins, 73, 1, 10, [], ""),
    ])]);

    private static NewMatch Started(int mode) =>
        new(mode, false, new MatchOpponent(0, 2000000100, "Local Owls", "LOW", 79, [11, 12, 13]), 7, -1, 2, false);

    [Fact]
    public void A_recorded_result_adds_to_the_milestones_with_the_match()
    {
        var store = WithClub();
        var id = store.StartMatch(Started(72));

        var recording = store.RecordResult(
            new MatchResult("one", 0, new MatchScore(4, 1, false, false)), new MatchRewards(600, 400, 300), new MilestoneCounting(Config, 2));

        Assert.Equal(RecordingKind.Recorded, recording.Kind);
        Assert.Equal([(1, 1L, MilestoneState.InProgress), (2, 4L, MilestoneState.InProgress)],
            store.MilestoneProgress().Select(m => (m.MilestoneId, m.Progress, m.State)));
        Assert.False(store.CountMatchForMilestones(id, [Add(1, 1, 2)]));
    }

    [Fact]
    public void A_repeated_report_a_report_with_no_open_match_and_a_call_without_counting_add_nothing()
    {
        var store = WithClub();
        store.StartMatch(Started(73));
        var result = new MatchResult("one", 0, new MatchScore(1, 0, false, false));
        var rewards = new MatchRewards(600, 400, 300);

        Assert.Equal(RecordingKind.Recorded, store.RecordResult(result, rewards, new MilestoneCounting(Config)).Kind);
        Assert.Equal(RecordingKind.Repeated, store.RecordResult(result, rewards, new MilestoneCounting(Config)).Kind);
        Assert.Equal(RecordingKind.NoOpenMatch, store.RecordResult(result with { Hash = "two" }, rewards, new MilestoneCounting(Config)).Kind);

        Assert.Equal([(1, 1L, MilestoneState.InProgress), (2, 1L, MilestoneState.InProgress), (3, 1L, MilestoneState.Complete)],
            store.MilestoneProgress().Select(m => (m.MilestoneId, m.Progress, m.State)));
        store.StartMatch(Started(72));
        store.RecordResult(new MatchResult("three", 0, new MatchScore(1, 0, false, false)), rewards);
        Assert.Equal(3, store.MilestoneProgress().Count);
        Assert.Equal(1L, store.MilestoneProgress()[0].Progress);
    }

    [Fact]
    public void A_result_that_cannot_be_recorded_adds_nothing()
    {
        var store = WithClub();
        store.StartMatch(Started(72));

        Assert.Throws<ClubStoreException>(() => store.RecordResult(
            new MatchResult("level", 0, new MatchScore(2, 2, false, false)), new MatchRewards(1, 1, 1), new MilestoneCounting(Config)));

        Assert.Empty(store.MilestoneProgress());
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
