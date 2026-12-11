using Hut.Core.Matches;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>
/// The stored matches of T-119 (design 3.6 and 3.10, REQ-011, 020, 031): a result recorded once
/// with its reward in one transaction, the end of a match without a result, and the migration that
/// adds them to a saved club. Every club, card and opponent here is made up.
/// </summary>
public sealed class MatchStorageTests : IDisposable
{
    private static readonly MatchRewards Rewards = new(600, 400, 300);

    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-matches-" + Guid.NewGuid().ToString("N"));
    private readonly Clock clock = new();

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
    public void A_started_match_is_open_and_kept_when_the_file_is_opened_again()
    {
        var store = WithClub();
        var started = Started(ranked: false, place: 2);

        var id = store.StartMatch(started);

        var open = ClubStore.Open(DbPath).OpenMatch()!;
        Assert.Equal((id, MatchState.Started, clock.Now), (open.Id, open.State, open.StartedAt));
        Assert.Equal(Text(started), Text(open.Started));
        Assert.Equal((null, null, null, 0L), (open.FinishedAt, open.Score, open.Outcome, open.Reward));
    }

    [Theory]
    [InlineData(4, 1, false, false, MatchOutcome.Win, 600)]
    [InlineData(0, 5, false, false, MatchOutcome.Loss, 300)]
    [InlineData(2, 3, true, false, MatchOutcome.OvertimeLoss, 400)]
    [InlineData(0, 1, true, true, MatchOutcome.OvertimeLoss, 400)]
    public void A_finished_match_is_stored_with_its_result_and_credits_the_reward_with_a_ledger_row(
        int goals, int against, bool overtime, bool shootout, MatchOutcome outcome, int reward)
    {
        var store = WithClub();
        var started = Started(ranked: false, place: 1);
        var id = store.StartMatch(started);
        var startedAt = clock.Now;
        clock.Now = clock.Now.AddMinutes(15);

        var recording = store.RecordResult(new MatchResult("first", 1, new(goals, against, overtime, shootout)), Rewards);

        Assert.Equal(RecordingKind.Recorded, recording.Kind);
        var match = Assert.Single(ClubStore.Open(DbPath).Load()!.Matches);
        Assert.Equal(Text(started), Text(match.Started));
        Assert.Equal(72, match.Started.Mode);
        Assert.Equal((id, MatchState.Finished, startedAt, clock.Now), (match.Id, match.State, match.StartedAt, match.FinishedAt));
        Assert.Equal((new MatchScore(goals, against, overtime, shootout), outcome, (long)reward), (match.Score, match.Outcome, match.Reward));
        Assert.Null(store.OpenMatch());
        Assert.Equal((1000 + reward, 1000 + reward), Balance(store));
        Assert.Equal(
            [$"match_reward|{reward}|match|{id}"],
            Query("SELECT kind || '|' || coins_delta || '|' || ref_type || '|' || ref_id FROM ledger WHERE ref_type = 'match'"));
        store.Verify();
    }

    [Fact]
    public void The_same_report_a_second_time_changes_nothing_also_while_the_next_match_is_open()
    {
        var store = WithClub();
        var id = store.StartMatch(Started(ranked: false, place: 1));
        var result = new MatchResult("first", 1, new(2, 0, false, false));
        store.RecordResult(result, Rewards);
        var before = Dump();

        var again = store.RecordResult(result, Rewards);

        Assert.Equal((RecordingKind.Repeated, id), (again.Kind, again.Match!.Id));
        Assert.Equal(before, Dump());

        store.StartMatch(Started(ranked: false, place: 1));
        before = Dump();
        Assert.Equal(RecordingKind.Repeated, store.RecordResult(result, Rewards).Kind);
        Assert.Equal(before, Dump());
    }

    [Fact]
    public void Another_report_without_an_open_match_changes_nothing()
    {
        var store = WithClub();
        var before = Dump();

        var recording = store.RecordResult(new MatchResult("stray", 1, new(2, 0, false, false)), Rewards);

        Assert.Equal((RecordingKind.NoOpenMatch, null), (recording.Kind, recording.Match));
        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_report_naming_another_opponent_changes_nothing_and_leaves_the_match_open()
    {
        var store = WithClub();
        var id = store.StartMatch(Started(ranked: false, place: 2));
        var before = Dump();

        var recording = store.RecordResult(new MatchResult("stray", 1, new(2, 0, false, false)), Rewards);

        Assert.Equal((RecordingKind.OtherOpponent, id), (recording.Kind, recording.Match!.Id));
        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_level_score_is_refused()
    {
        var store = WithClub();
        store.StartMatch(Started(ranked: false, place: 1));
        var before = Dump();

        Assert.Throws<ClubStoreException>(
            () => store.RecordResult(new MatchResult("level", 1, new(2, 2, true, true)), Rewards));

        Assert.Equal(before, Dump());
    }

    [Theory]
    [InlineData("UPDATE ON \"match\"")]
    [InlineData("INSERT ON ledger")]
    [InlineData("UPDATE ON club")]
    public void A_failure_part_way_through_recording_changes_nothing(string at)
    {
        var store = WithClub();
        store.StartMatch(Started(ranked: false, place: 1));
        Execute($"CREATE TRIGGER stop BEFORE {at} BEGIN SELECT RAISE(ABORT, 'made to fail'); END");
        var before = Dump();
        var result = new MatchResult("first", 1, new(1, 0, false, false));

        Assert.Throws<ClubStoreException>(() => store.RecordResult(result, Rewards));

        Assert.Equal(before, Dump());
        Execute("DROP TRIGGER stop");
        Assert.Equal(RecordingKind.Recorded, store.RecordResult(result, Rewards).Kind);
        store.Verify();
    }

    [Fact]
    public void A_ranked_match_left_without_a_result_is_an_abandoned_loss_with_no_reward_at_the_next_match()
    {
        var store = WithClub();
        var first = store.StartMatch(Started(ranked: true, place: 1));
        clock.Now = clock.Now.AddHours(1);

        var second = store.StartMatch(Started(ranked: true, place: 2));

        var matches = store.Load()!.Matches;
        Assert.Equal([(first, MatchState.Abandoned), (second, MatchState.Started)], matches.Select(m => (m.Id, m.State)));
        Assert.Equal((MatchOutcome.Loss, 0L, null, clock.Now), (matches[0].Outcome, matches[0].Reward, matches[0].Score, matches[0].FinishedAt));
        Assert.Equal((1000L, 1000L), Balance(store));
        Assert.Single(Query("SELECT kind FROM ledger"));
    }

    [Fact]
    public void An_unranked_match_left_without_a_result_records_none_and_its_number_is_not_used_again()
    {
        var store = WithClub();
        var first = store.StartMatch(Started(ranked: false, place: 1));

        var ended = store.EndOpenMatch();

        Assert.Equal(new EndedMatch(first, false), ended);
        Assert.Empty(store.Load()!.Matches);
        Assert.Equal((1000L, 1000L), Balance(store));
        var second = store.StartMatch(Started(ranked: false, place: 1));
        Assert.True(second > first);
        var third = store.StartMatch(Started(ranked: false, place: 1));
        Assert.Equal([third], store.Load()!.Matches.Select(m => m.Id));
        Assert.True(third > second);
    }

    [Fact]
    public void The_open_match_is_ended_only_when_it_is_the_one_asked_for()
    {
        var store = WithClub();
        Assert.Null(store.EndOpenMatch());
        var id = store.StartMatch(Started(ranked: false, place: 1));

        Assert.Null(store.EndOpenMatch(id + 1));
        Assert.Null(store.EndOpenMatch(rankedOnly: true));

        Assert.Equal(id, store.OpenMatch()!.Id);
        Assert.Equal(new EndedMatch(id, false), store.EndOpenMatch(id));
        Assert.Null(store.OpenMatch());
    }

    [Fact]
    public void A_recorded_match_is_never_ended()
    {
        var store = WithClub();
        var id = store.StartMatch(Started(ranked: true, place: 1));
        store.RecordResult(new MatchResult("first", 1, new(2, 0, false, false)), Rewards);
        var before = Dump();

        Assert.Null(store.EndOpenMatch(id));
        Assert.Null(store.EndOpenMatch());

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void Without_a_club_no_match_is_started()
    {
        var store = ClubStore.Open(DbPath);

        Assert.Throws<ClubStoreException>(() => store.StartMatch(Started(ranked: false, place: 1)));

        Assert.Null(store.OpenMatch());
    }

    [Fact]
    public void A_new_club_starts_without_matches()
    {
        var store = WithClub();
        store.StartMatch(Started(ranked: false, place: 1));
        store.RecordResult(new MatchResult("first", 1, new(2, 0, false, false)), Rewards);

        Create(store);

        Assert.Empty(store.Load()!.Matches);
        Assert.Equal((1000L, 1000L), Balance(store));
    }

    [Fact]
    public void Migrating_a_saved_club_of_version_2_keeps_its_data_after_a_copy()
    {
        OfVersion2();
        var before = ClubOfVersion1.Dump(DbPath);
        var rows = Rows(DbPath);

        var preview = ClubStore.Preview(DbPath)!;

        Assert.True(preview.NeedsMigration);
        Assert.Empty(preview.Club!.Matches);
        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));

        var store = ClubStore.Open(DbPath, clock);

        Assert.Equal(Migrations.All.Count, store.SchemaVersion);
        var copy = Assert.IsType<string>(store.MigrationBackupPath);
        Assert.EndsWith($"-before-v{Migrations.All.Count}.db", copy);
        Assert.Equal(before, ClubOfVersion1.Dump(copy));
        // A later migration (T-125) adds the card's pile and the club's last card number, and T-159 the card's type 0.
        Assert.Equal(
            rows.Select(row => row.StartsWith("card:", StringComparison.Ordinal) ? row + "|collection|0"
                : row.StartsWith("club:", StringComparison.Ordinal) ? row + "|1"
                : row),
            Rows(DbPath));
        Assert.Empty(store.Load()!.Matches);
        store.Verify();
    }

    [Fact]
    public void A_migration_to_the_matches_that_fails_leaves_the_club_as_it_was()
    {
        OfVersion2();
        Execute("CREATE TABLE stop (x, y); CREATE INDEX match_one_open ON stop (x)");
        var before = ClubOfVersion1.Dump(DbPath);

        Assert.Throws<ClubStoreException>(() => ClubStore.Open(DbPath));

        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));
    }

    [Fact]
    public void A_backup_of_an_earlier_version_is_still_read_and_restored()
    {
        OfVersion2();
        var before = ClubOfVersion1.Dump(DbPath);
        using var maintenance = ClubMaintenance.Begin(DbPath);
        var backup = maintenance.Backup();

        var restored = maintenance.Restore(backup);

        Assert.Empty(restored.Club!.Matches);
        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));
    }

    private static NewMatch Started(bool ranked, int place) => new(
        72, ranked, new MatchOpponent(place, 2000000100 + place, "Local Owls", "LOW", 79, [11, 12, 13]), -5, 2, 3, place == 1);

    // A record with a list compares the list by reference, so the opponent is compared as text.
    private static string Text(NewMatch match) =>
        $"{match with { Opponent = match.Opponent with { Players = [] } }} {string.Join(',', match.Opponent.Players)}";

    private static void Create(ClubStore store) => store.CreateClub(new NewClub(
        "Keepers", "KEP", 1000, [new NewCard(1, 11, "starter_squad")], TestLineup.Of(1)));

    private ClubStore WithClub()
    {
        var store = ClubStore.Open(DbPath, clock);
        Create(store);
        return store;
    }

    // A club as the program before T-119 left it: schema version 2, written here by its own SQL,
    // with a lineup and a ledger.
    private void OfVersion2()
    {
        const string At = ClubOfVersion1.CreatedAt;
        Directory.CreateDirectory(Path.GetDirectoryName(DbPath)!);
        Execute("CREATE TABLE schema_version (version INTEGER PRIMARY KEY, applied_at TEXT NOT NULL)");
        Execute(Migrations.All[0].Sql);
        Execute(Migrations.All[1].Sql);
        Execute("DROP TABLE lineup_slot_v1; CREATE UNIQUE INDEX lineup_one_active ON lineup (is_active) WHERE is_active = 1");
        Execute($"INSERT INTO schema_version VALUES (1, '{At}'), (2, '{At}')");
        Execute($"INSERT INTO club (id, name, abbreviation, created_at, coins) VALUES (1, 'Keepers', 'KEP', '{At}', 1000)");
        Execute($"INSERT INTO ledger (at, kind, coins_delta) VALUES ('{At}', 'starting_coins', 1000)");
        Execute($"INSERT INTO card (id, catalog_id, acquired_at, source) VALUES (1, 11, '{At}', 'starter_squad')");
        Execute($"INSERT INTO lineup (id, name, is_active, updated_at, stgy) VALUES (1, 'Main', 1, '{At}', x'0102')");
        Execute(
            "WITH RECURSIVE n (i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 75) "
            + "INSERT INTO lineup_slot (lineup_id, slot, card_id) SELECT 1, i, CASE i WHEN 1 THEN 1 END FROM n");
    }

    private static (long Coins, long Ledger) Balance(ClubStore store)
    {
        var club = store.Load()!;
        return (club.Coins, club.LedgerSum);
    }

    private static List<string> Rows(string path) => ClubOfVersion1.Dump(path)
        .Split('\n')
        .Where(line => new[] { "club:", "card:", "lineup:", "lineup_slot:", "ledger:" }.Any(t => line.StartsWith(t, StringComparison.Ordinal)))
        .ToList();

    private string Dump() => ClubOfVersion1.Dump(DbPath);

    private List<string> Query(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DbPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var values = new List<string>();
        while (reader.Read())
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DbPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
