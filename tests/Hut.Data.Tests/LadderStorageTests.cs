using Hut.Core.Matches;
using Hut.Core.Packs;
using Hut.Core.Rivals;
using Hut.Core.Starter;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>
/// The stored ladder of T-152 (ADR-0006, REQ-031, REQ-050): a finished match is applied once, a
/// period closes with its rewards in the same transaction, and the migration that adds it keeps a
/// saved club. Every club, card and opponent here is made up.
/// </summary>
public sealed class LadderStorageTests : IDisposable
{
    private const int Rivals = 73;

    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-ladder-" + Guid.NewGuid().ToString("N"));
    private readonly Clock clock = new();
    private LadderConfig rules = LadderConfig.Default with { PeriodMatches = 3, Rewards = Same(new PeriodReward(700, [])) };

    private string DbPath => Path.Combine(folder, "data", "club.db");

    private string CatalogPath => Path.Combine(folder, "data", "catalog.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_club_without_a_ranked_match_stands_at_the_start()
    {
        var store = WithClub();

        Assert.Equal(LadderState.Start, Service(store).Standing());
        Assert.Equal(new OpponentStanding(6, 0, 0.0), Service(store).ForOpponent());
        var saved = store.Load()!.Rivals;
        Assert.Equal(LadderState.Start, saved.State);
        Assert.Empty(saved.Matches);
        Assert.Empty(saved.Periods);
    }

    [Theory]
    [InlineData(LadderResult.Win, MatchState.Finished, MatchOutcome.Win, 3)]
    [InlineData(LadderResult.RegulationLoss, MatchState.Finished, MatchOutcome.Loss, 0)]
    [InlineData(LadderResult.OvertimeLoss, MatchState.Finished, MatchOutcome.OvertimeLoss, 1)]
    [InlineData(LadderResult.Abandoned, MatchState.Abandoned, MatchOutcome.Loss, 0)]
    public void Applying_a_result_to_the_open_match_closes_it_and_counts_it(
        LadderResult result, MatchState state, MatchOutcome outcome, int points)
    {
        var store = WithClub();
        var id = store.StartMatch(Started());
        clock.Now = clock.Now.AddMinutes(20);

        var applied = Service(store).Apply(id, result);

        Assert.Equal(LadderApplicationKind.Applied, applied.Kind);
        Assert.Equal((points, 1), (applied.Standing.Points, applied.Standing.MatchesPlayed));
        Assert.Empty(applied.Closed);
        var club = ClubStore.Open(DbPath).Load()!;
        var match = Assert.Single(club.Matches);
        Assert.Equal((state, outcome, clock.Now), (match.State, match.Outcome, match.FinishedAt));
        Assert.Equal(applied.Standing, club.Rivals.State);
        Assert.Equal(new LadderMatch(id, 1, result, points, clock.Now), Assert.Single(club.Rivals.Matches));
        // The ladder itself credits no coins for a single match.
        Assert.Equal((1000L, 1000L), (club.Coins, club.LedgerSum));
    }

    [Fact]
    public void A_result_recorded_with_its_score_first_is_applied_and_keeps_score_and_coins()
    {
        var store = WithClub();
        var id = store.StartMatch(Started());
        store.RecordResult(new MatchResult("first", 0, new(4, 2, false, false)), new MatchRewards(600, 400, 300));

        var applied = Service(store).Apply(id, LadderResult.Win);

        Assert.Equal((LadderApplicationKind.Applied, 3), (applied.Kind, applied.Standing.Points));
        var club = store.Load()!;
        Assert.Equal(new MatchScore(4, 2, false, false), Assert.Single(club.Matches).Score);
        Assert.Equal((1600L, 1600L), (club.Coins, club.LedgerSum));
    }

    [Fact]
    public void A_match_is_applied_only_once_whatever_is_said_the_second_time()
    {
        var store = WithClub();
        var id = store.StartMatch(Started());
        var first = Service(store).Apply(id, LadderResult.Win);
        var before = Dump();

        foreach (var again in new[] { LadderResult.Win, LadderResult.RegulationLoss, LadderResult.Abandoned })
        {
            var applied = Service(ClubStore.Open(DbPath, clock)).Apply(id, again);

            Assert.Equal((LadderApplicationKind.AlreadyApplied, first.Standing), (applied.Kind, applied.Standing));
            Assert.Empty(applied.Closed);
        }

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_match_that_closed_a_period_pays_its_reward_only_once()
    {
        var store = WithClub();
        Play(store, LadderResult.Win, LadderResult.Win);
        var id = store.StartMatch(Started());
        Service(store).Apply(id, LadderResult.Win);
        var before = Dump();

        Assert.Equal(LadderApplicationKind.AlreadyApplied, Service(store).Apply(id, LadderResult.Win).Kind);

        Assert.Equal(before, Dump());
        Assert.Equal(1700, store.Load()!.Coins);
    }

    [Fact]
    public void A_result_that_contradicts_the_stored_one_changes_nothing()
    {
        var store = WithClub();
        var id = store.StartMatch(Started());
        store.RecordResult(new MatchResult("first", 0, new(1, 2, false, false)), new MatchRewards(0, 0, 0));
        var before = Dump();

        Assert.Equal(LadderApplicationKind.OtherResult, Service(store).Apply(id, LadderResult.Win).Kind);
        Assert.Equal(LadderApplicationKind.OtherResult, Service(store).Apply(id, LadderResult.Abandoned).Kind);

        Assert.Equal(before, Dump());
        Assert.Equal(LadderApplicationKind.Applied, Service(store).Apply(id, LadderResult.RegulationLoss).Kind);
    }

    [Theory]
    [InlineData(72, true)]
    [InlineData(73, false)]
    public void Only_a_ranked_match_of_the_rivals_mode_counts(int mode, bool ranked)
    {
        var store = WithClub();
        var id = store.StartMatch(Started(mode, ranked));
        var before = Dump();

        Assert.Equal(LadderApplicationKind.NotRivals, Service(store).Apply(id, LadderResult.Win).Kind);

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_match_the_club_does_not_have_changes_nothing()
    {
        var store = WithClub();
        var before = Dump();

        Assert.Equal(LadderApplicationKind.NoSuchMatch, Service(store).Apply(42, LadderResult.Win).Kind);

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_match_abandoned_by_the_store_is_applied_when_asked()
    {
        var store = WithClub();
        var id = store.StartMatch(Started());
        Assert.True(store.EndOpenMatch(rankedOnly: true)!.Abandoned);

        var applied = Service(store).Apply(id, LadderResult.Abandoned);

        Assert.Equal((LadderApplicationKind.Applied, 1, 1), (applied.Kind, applied.Standing.Losses, applied.Standing.MatchesPlayed));
    }

    [Fact]
    public void Earlier_matches_nobody_applied_are_counted_first_in_their_order()
    {
        var store = WithClub();
        var won = store.StartMatch(Started());
        store.RecordResult(new MatchResult("first", 0, new(2, 0, false, false)), new MatchRewards(0, 0, 0));
        var left = store.StartMatch(Started());
        var now = store.StartMatch(Started()); // abandons the one before

        var applied = Service(store).Apply(now, LadderResult.Win);

        Assert.Equal(LadderApplicationKind.Applied, applied.Kind);
        var saved = store.Load()!.Rivals;
        Assert.Equal(
            [(won, LadderResult.Win), (left, LadderResult.Abandoned), (now, LadderResult.Win)],
            saved.Matches.Select(m => (m.MatchId, m.Result)));
        // The abandoned match between the two wins ended the streak, and the third match closed the period.
        var closed = Assert.Single(applied.Closed);
        Assert.Equal((6, 2, 1, 0), (closed.Points, closed.Wins, closed.Losses, closed.OvertimeLosses));
        Assert.Equal(1, saved.State.Streak);
        Assert.Equal(LadderApplicationKind.AlreadyApplied, Service(store).Apply(left, LadderResult.Abandoned).Kind);
    }

    [Fact]
    public void The_last_match_of_a_period_promotes_and_pays_coins_and_packs_in_one_go()
    {
        MadeUpCatalog.Write(CatalogPath, MadeUpCatalog.Pool(12));
        rules = rules with { Rewards = Same(new PeriodReward(700, [Pack.Id, Pack.Id])) };
        var store = WithClub();
        Play(store, LadderResult.Win, LadderResult.Win);

        var applied = Service(store).Apply(store.StartMatch(Started()), LadderResult.Win);

        var closed = Assert.Single(applied.Closed);
        Assert.Equal((1, 6, 5, 9, 4, Movement.Promoted), (closed.Period, closed.Division, closed.NewDivision, closed.Points, closed.Tier, closed.Movement));
        Assert.Equal(new LadderState(5, 0, 3, 2, 0, 0, 0), applied.Standing);
        var club = ClubStore.Open(DbPath).Load()!;
        Assert.Equal((1700L, 1700L), (club.Coins, club.LedgerSum));
        var paid = Assert.Single(store.Ledger(), e => e.Kind == "period_reward");
        Assert.Equal(700, paid.CoinsDelta);
        Assert.Equal([Pack.Id, Pack.Id], club.UnopenedPacks.Select(p => p.Definition));
        Assert.All(club.UnopenedPacks, p => Assert.Equal(Pack.Cards.Sum(c => c.Count), p.Cards.Count));
        // The packs' card numbers are new ones.
        var numbers = club.Cards.Select(c => c.Id).Concat(club.UnopenedPacks.SelectMany(p => p.Cards).Select(c => c.Id)).ToList();
        Assert.Equal(numbers.Count, numbers.Distinct().Count());
        Assert.Equal(OpeningKind.Opened, store.OpenPack(club.UnopenedPacks[0].Ticket).Kind);
        var period = Assert.Single(club.Rivals.Periods);
        Assert.Equal((1, 5, 9, clock.Now), (period.Close.Period, period.Close.NewDivision, period.Close.Points, period.ClosedAt));
        Assert.Equal(700, period.Close.Reward.Coins);
        Assert.Equal([Pack.Id, Pack.Id], period.Close.Reward.Packs);
        Assert.Equal(new OpponentStanding(5, 3, 0.5 + (3 * 0.4)), Service(store).ForOpponent());
        store.Verify();
    }

    [Fact]
    public void A_period_reward_without_coins_writes_no_ledger_row()
    {
        rules = rules with { Rewards = Same(new PeriodReward(0, [])) };
        var store = WithClub();

        Play(store, LadderResult.Win, LadderResult.Win, LadderResult.Win);

        Assert.Single(store.Ledger());
        Assert.Single(store.Load()!.Rivals.Periods);
    }

    [Fact]
    public void A_reward_that_cannot_be_given_changes_nothing_and_can_be_tried_again()
    {
        rules = rules with { Rewards = Same(new PeriodReward(700, [Pack.Id])) };
        var store = WithClub();
        Play(store, LadderResult.Win, LadderResult.Win);
        var id = store.StartMatch(Started());
        var before = Dump();

        // There is no catalog to draw the pack's cards from.
        Assert.Throws<CatalogReadException>(() => Service(store).Apply(id, LadderResult.Win));

        Assert.Equal(before, Dump());
        MadeUpCatalog.Write(CatalogPath, MadeUpCatalog.Pool(12));
        Assert.Equal(LadderApplicationKind.Applied, Service(store).Apply(id, LadderResult.Win).Kind);
    }

    [Theory]
    [InlineData("INSERT ON ladder_match")]
    [InlineData("INSERT ON period_history")]
    [InlineData("UPDATE ON club")]
    public void A_failure_part_way_through_changes_nothing(string at)
    {
        var store = WithClub();
        Play(store, LadderResult.Win, LadderResult.Win);
        var id = store.StartMatch(Started());
        Execute($"CREATE TRIGGER stop BEFORE {at} BEGIN SELECT RAISE(ABORT, 'made to fail'); END");
        var before = Dump();

        Assert.Throws<ClubStoreException>(() => Service(store).Apply(id, LadderResult.Win));

        Assert.Equal(before, Dump());
        Execute("DROP TRIGGER stop");
        Assert.Equal(LadderApplicationKind.Applied, Service(store).Apply(id, LadderResult.Win).Kind);
        store.Verify();
    }

    [Fact]
    public void A_new_club_starts_the_ladder_again()
    {
        var store = WithClub();
        Play(store, LadderResult.Win, LadderResult.Win, LadderResult.Win, LadderResult.Win);

        Create(store);

        var saved = store.Load()!.Rivals;
        Assert.Equal(LadderState.Start, saved.State);
        Assert.Empty(saved.Matches);
        Assert.Empty(saved.Periods);
    }

    [Fact]
    public void A_saved_club_of_version_4_keeps_its_content_after_a_copy_and_starts_the_ladder()
    {
        OfVersion4();
        var before = ClubOfVersion1.Dump(DbPath);
        var rows = Rows();

        var preview = ClubStore.Preview(DbPath)!;

        Assert.True(preview.NeedsMigration);
        Assert.Equal(LadderState.Start, preview.Club!.Rivals.State);
        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));

        var store = ClubStore.Open(DbPath, clock);

        Assert.Equal(Migrations.All.Count, store.SchemaVersion);
        var copy = Assert.IsType<string>(store.MigrationBackupPath);
        Assert.EndsWith($"-before-v{Migrations.All.Count}.db", copy);
        Assert.Equal(before, ClubOfVersion1.Dump(copy));
        // T-159 adds the card type, 0 for every card there was.
        Assert.Equal(rows.Select(row => row.StartsWith("card:", StringComparison.Ordinal) ? row + "|0" : row), Rows());
        Assert.Equal(LadderState.Start, store.Load()!.Rivals.State);
        store.Verify();
    }

    [Fact]
    public void A_migration_to_the_ladder_that_fails_leaves_the_club_as_it_was()
    {
        OfVersion4();
        Execute("CREATE TABLE period_history (x, y)");
        var before = ClubOfVersion1.Dump(DbPath);

        Assert.Throws<ClubStoreException>(() => ClubStore.Open(DbPath));

        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));
    }

    [Fact]
    public void A_backup_of_version_4_is_still_read_and_restored()
    {
        OfVersion4();
        var before = ClubOfVersion1.Dump(DbPath);
        using var maintenance = ClubMaintenance.Begin(DbPath);
        var backup = maintenance.Backup();

        var restored = maintenance.Restore(backup);

        Assert.Equal(LadderState.Start, restored.Club!.Rivals.State);
        Assert.Equal(before, ClubOfVersion1.Dump(DbPath));
    }

    private static PackDefinition Pack => PackConfig.Default.Packs[0];

    private static IReadOnlyList<IReadOnlyList<PeriodReward>> Same(PeriodReward reward) =>
        Enumerable.Repeat((IReadOnlyList<PeriodReward>)Enumerable.Repeat(reward, 4).ToList(), 6).ToList();

    private static NewMatch Started(int mode = Rivals, bool ranked = true) =>
        new(mode, ranked, new MatchOpponent(0, 2000000100, "Local Owls", "LOW", 79, [11, 12, 13]), 7, -1, 2, false);

    private static void Create(ClubStore store) => store.CreateClub(new NewClub(
        "Keepers", "KEP", 1000, [new NewCard(1, 11, "starter_squad")], TestLineup.Of(1)));

    // Packs of one band of any rating, so that a small made-up catalog fills them.
    private static PackConfig Packs()
    {
        var shipped = PackConfig.Default;
        return shipped with
        {
            Bands = [new RatingBand("any", 0, 1)],
            Packs = [Pack with { Cards = [new PackCards(3, [new BandOdds("any", 1)])] }],
        };
    }

    private RivalsLadder Service(ClubStore store) =>
        new(store, CatalogPath, rules, Packs(), StarterSquadConfig.Default, () => 5);

    private void Play(ClubStore store, params LadderResult[] results)
    {
        foreach (var result in results)
        {
            Assert.Equal(LadderApplicationKind.Applied, Service(store).Apply(store.StartMatch(Started()), result).Kind);
        }
    }

    private ClubStore WithClub()
    {
        var store = ClubStore.Open(DbPath, clock);
        Create(store);
        return store;
    }

    // A club as the program before T-152 left it: the first four migrations' SQL and some content.
    private void OfVersion4()
    {
        const string At = ClubOfVersion1.CreatedAt;
        Directory.CreateDirectory(Path.GetDirectoryName(DbPath)!);
        Execute("CREATE TABLE schema_version (version INTEGER PRIMARY KEY, applied_at TEXT NOT NULL)");
        Execute(Migrations.All[0].Sql);
        Execute(Migrations.All[1].Sql);
        Execute("DROP TABLE lineup_slot_v1; CREATE UNIQUE INDEX lineup_one_active ON lineup (is_active) WHERE is_active = 1");
        Execute(Migrations.All[2].Sql);
        Execute(Migrations.All[3].Sql);
        Execute($"INSERT INTO schema_version VALUES (1, '{At}'), (2, '{At}'), (3, '{At}'), (4, '{At}')");
        Execute($"INSERT INTO club (id, name, abbreviation, created_at, coins, last_card) VALUES (1, 'Keepers', 'KEP', '{At}', 1600, 1)");
        Execute($"INSERT INTO ledger (at, kind, coins_delta) VALUES ('{At}', 'starting_coins', 1000), ('{At}', 'match_reward', 600)");
        Execute($"INSERT INTO card (id, catalog_id, acquired_at, source) VALUES (1, 11, '{At}', 'starter_squad')");
        Execute($"INSERT INTO lineup (id, name, is_active, updated_at, stgy) VALUES (1, 'Main', 1, '{At}', x'0102')");
        Execute(
            "WITH RECURSIVE n (i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 75) "
            + "INSERT INTO lineup_slot (lineup_id, slot, card_id) SELECT 1, i, CASE i WHEN 1 THEN 1 END FROM n");
        Execute(
            "INSERT INTO \"match\" (mode, ranked, state, seed, opponent_json, difficulty, period_length, home, started_at, "
            + "finished_at, score_for, score_against, overtime, shootout, outcome, reward, report_hash) VALUES (72, 0, 'finished', 1, "
            + "'{\"Place\":1,\"UserId\":5,\"Name\":\"Made up\",\"Abbreviation\":\"MU\",\"Overall\":75,\"Players\":[]}', 2, 5, 1, "
            + $"'{At}', '{At}', 3, 1, 0, 0, 'win', 600, 'hash')");
    }

    // Every row of the tables a version 4 database has, apart from the schema's own.
    private List<string> Rows() => ClubOfVersion1.Dump(DbPath)
        .Split('\n')
        .Where(line => new[] { "club:", "card:", "lineup:", "lineup_slot:", "ledger:", "match:", "pack_open:" }
            .Any(t => line.StartsWith(t, StringComparison.Ordinal)))
        .ToList();

    private string Dump() => ClubOfVersion1.Dump(DbPath);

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
        public DateTimeOffset Now { get; set; } = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
