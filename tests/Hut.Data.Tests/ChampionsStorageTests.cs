using Hut.Core.Champions;
using Hut.Core.Matches;
using Hut.Core.Packs;
using Hut.Core.Rivals;
using Hut.Core.Starter;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>
/// The stored Champions runs of T-176 (ADR-0012, REQ-051): qualifying wins open a run, a match
/// counts once, and the last one pays the reward once. Every club, card and opponent is made up.
/// The mode of a Champions match is not known yet (T-175): the tests use 99.
/// </summary>
public sealed class ChampionsStorageTests : IDisposable
{
    private const int SquadBattles = 72;
    private const int ChampionsMode = 99;

    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-champions-" + Guid.NewGuid().ToString("N"));
    private int reports;

    // The coins of a reward are 100 and the number of wins.
    private ChampionsConfig rules = ChampionsConfig.Default with { Rewards = Table(5) };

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
    public void Without_three_wins_there_is_no_run()
    {
        var store = WithClub();
        SquadBattlesMatch(store, won: true);
        SquadBattlesMatch(store, won: false);
        SquadBattlesMatch(store, won: true);
        store.StartMatch(Started(SquadBattles, ranked: false));
        store.EndOpenMatch(); // quit: changes nothing

        var standing = Service(store).Standing();

        Assert.Null(standing.Open);
        Assert.Equal(2, standing.QualifyingWins);
        Assert.Empty(standing.Ended);
    }

    [Fact]
    public void The_third_win_opens_a_run_which_is_kept_in_the_file()
    {
        var store = WithClub();
        Qualify(store);

        var run = Service(store).Standing().Open!;

        Assert.Equal((1, 5, 0), (run.Number, run.Length, run.Played));
        Assert.Equal(1, Service(ClubStore.Open(DbPath)).Standing().Open!.Number);
    }

    [Fact]
    public void Wins_stored_before_champions_count_towards_the_first_run()
    {
        var store = WithClub();
        for (var i = 0; i < 7; i++)
        {
            SquadBattlesMatch(store, won: true);
        }

        var standing = Service(store).Standing();

        Assert.Equal(1, standing.Open!.Number);
        Assert.Empty(standing.Ended);
    }

    [Fact]
    public void A_match_counts_once_and_the_last_one_pays_once()
    {
        var store = WithClub();
        Qualify(store);
        var service = Service(store);
        for (var i = 0; i < 4; i++)
        {
            Play(service, store, LadderResult.Win);
        }

        var coins = store.Load()!.Coins;
        var id = Enter(service, store);

        var applied = service.Apply(id, LadderResult.RegulationLoss);

        Assert.Equal(ChampionsApplicationKind.Applied, applied.Kind);
        var ended = Assert.Single(applied.Closed);
        Assert.Equal((4, 1, 104), (ended.Wins, ended.Losses, ended.Reward!.Coins));
        Assert.Equal(coins + 104, store.Load()!.Coins);
        var paid = Assert.Single(store.Ledger(), e => e.Kind == "champions_reward");
        Assert.Equal((104L, "champions_run", 1L), (paid.CoinsDelta, paid.RefType, paid.RefId));
        var before = Dump();

        var again = Service(ClubStore.Open(DbPath)).Apply(id, LadderResult.RegulationLoss);

        Assert.Equal(ChampionsApplicationKind.AlreadyApplied, again.Kind);
        Assert.Empty(again.Closed);
        Assert.Equal(before, Dump());
        Assert.Null(service.Standing().Open);
        store.Verify();
    }

    [Fact]
    public void A_reward_gives_its_packs_unopened()
    {
        MadeUpCatalog.Write(CatalogPath, MadeUpCatalog.Pool(12));
        rules = rules with { RunMatches = 1, Rewards = [new(0, []), new(50, [Pack.Id, Pack.Id])] };
        var store = WithClub();
        Qualify(store);

        Play(Service(store), store, LadderResult.Win);

        Assert.Equal([Pack.Id, Pack.Id], store.Load()!.UnopenedPacks.Select(p => p.Definition));
        store.Verify();
    }

    [Fact]
    public void A_reward_that_cannot_be_given_changes_nothing_and_can_be_tried_again()
    {
        rules = rules with { RunMatches = 1, Rewards = [new(0, []), new(50, [Pack.Id])] };
        var store = WithClub();
        Qualify(store);
        var id = Enter(Service(store), store);
        var before = Dump();

        // There is no catalog to draw the pack's cards from.
        Assert.Throws<CatalogReadException>(() => Service(store).Apply(id, LadderResult.Win));

        Assert.Equal(before, Dump());
        MadeUpCatalog.Write(CatalogPath, MadeUpCatalog.Pool(12));
        Assert.Single(Service(store).Apply(id, LadderResult.Win).Closed);
    }

    [Fact]
    public void Wins_during_a_run_do_not_count_towards_the_next()
    {
        rules = rules with { RunMatches = 1, Rewards = Table(1) };
        var store = WithClub();
        Qualify(store);
        for (var i = 0; i < 5; i++)
        {
            SquadBattlesMatch(store, won: true);
        }

        Play(Service(store), store, LadderResult.Win);

        var standing = Service(store).Standing();
        Assert.Equal((null, 0), (standing.Open, standing.QualifyingWins));

        Qualify(store);
        Assert.Equal(2, Service(store).Standing().Open!.Number);
    }

    [Fact]
    public void A_match_of_a_run_quit_or_lost_with_the_server_counts_as_a_loss()
    {
        var store = WithClub();
        Qualify(store);
        var service = Service(store);
        var quit = Enter(service, store);
        store.EndOpenMatch(); // quit, or the server started again

        var standing = service.Standing();

        Assert.Equal((0, 1), (standing.Open!.Wins, standing.Open.Losses));
        Assert.Equal(ChampionsApplicationKind.AlreadyApplied, service.Apply(quit, LadderResult.Abandoned).Kind);
        Assert.Equal(1, service.Standing().Open!.Played);
    }

    [Fact]
    public void A_recorded_result_counts_and_the_other_result_is_refused()
    {
        var store = WithClub();
        Qualify(store);
        var service = Service(store);
        var id = Enter(service, store);
        store.RecordResult(new MatchResult("run", 0, new(1, 2, true, false)), new MatchRewards(600, 400, 300));
        var before = Dump();

        Assert.Equal(ChampionsApplicationKind.OtherResult, service.Apply(id, LadderResult.Win).Kind);
        Assert.Equal(before, Dump());

        var applied = service.Apply(id, LadderResult.OvertimeLoss);
        Assert.Equal((ChampionsApplicationKind.Applied, 1), (applied.Kind, applied.Standing.Open!.Losses));
    }

    [Fact]
    public void Only_a_match_entered_in_the_run_counts_on_it()
    {
        var store = WithClub();
        var service = Service(store);
        var early = store.StartMatch(Started());

        Assert.Equal(ChampionsEntry.NoRun, service.Enter(early));

        Qualify(store);
        var unranked = store.StartMatch(Started(SquadBattles, ranked: false));
        Assert.Equal(ChampionsEntry.NotThisMatch, service.Enter(unranked));
        var other = store.StartMatch(Started());
        Assert.Equal(ChampionsEntry.NotThisMatch, service.Enter(other + 1));
        var before = Dump();

        Assert.Equal(ChampionsApplicationKind.NotChampions, service.Apply(other, LadderResult.Win).Kind);
        Assert.Equal(ChampionsApplicationKind.NoSuchMatch, service.Apply(other + 1, LadderResult.Win).Kind);

        Assert.Equal(before, Dump());
        Assert.Equal(ChampionsEntry.Entered, service.Enter(other));
        Assert.Equal(ChampionsEntry.Entered, service.Enter(other));
    }

    [Fact]
    public void A_champions_win_is_no_qualifying_win_even_in_a_qualifying_mode()
    {
        rules = rules with { RunMatches = 1, QualifyWins = 1, Rewards = Table(1) };
        var store = WithClub();
        SquadBattlesMatch(store, won: true);
        var service = Service(store);
        var id = store.StartMatch(Started(SquadBattles));
        Assert.Equal(ChampionsEntry.Entered, service.Enter(id));

        service.Apply(id, LadderResult.Win);

        Assert.Equal((null, 0), (service.Standing().Open, service.Standing().QualifyingWins));
    }

    [Fact]
    public void The_rivals_ladder_never_counts_a_champions_match()
    {
        var store = WithClub();
        Qualify(store);
        var id = store.StartMatch(Started(LadderConfig.Default.GameMode));
        Assert.Equal(ChampionsEntry.Entered, Service(store).Enter(id));
        Service(store).Apply(id, LadderResult.Win);
        var ladder = new RivalsLadder(store, CatalogPath, LadderConfig.Default, Packs(), StarterSquadConfig.Default);

        Assert.Equal(LadderApplicationKind.NotRivals, ladder.Apply(id, LadderResult.Win).Kind);
        var rivals = store.StartMatch(Started(LadderConfig.Default.GameMode));
        Assert.Equal(LadderApplicationKind.Applied, ladder.Apply(rivals, LadderResult.Win).Kind);

        Assert.Equal(rivals, Assert.Single(store.Load()!.Rivals.Matches).MatchId);
    }

    [Fact]
    public void A_new_length_and_new_rewards_apply_from_the_next_run()
    {
        var store = WithClub();
        Qualify(store);
        Assert.Equal(5, Service(store).Standing().Open!.Length);

        rules = rules with { RunMatches = 1, Rewards = [new(1, []), new(2, [])] };

        for (var i = 0; i < 5; i++)
        {
            Play(Service(store), store, LadderResult.Win);
        }

        Assert.Equal(105, Assert.Single(Service(store).Standing().Ended).Reward!.Coins);
        Qualify(store);
        Assert.Equal(1, Service(store).Standing().Open!.Length);
    }

    [Fact]
    public void The_opponent_is_stronger_for_each_win_of_the_run()
    {
        var store = WithClub();
        Qualify(store);
        var service = Service(store);
        Assert.Equal(1.5, service.OpponentBonus());

        Play(service, store, LadderResult.Win);
        Play(service, store, LadderResult.RegulationLoss);

        Assert.Equal(2.0, service.OpponentBonus());
    }

    [Fact]
    public void A_new_club_has_no_run()
    {
        var store = WithClub();
        Qualify(store);
        Play(Service(store), store, LadderResult.Win);

        Create(store);

        var standing = Service(store).Standing();
        Assert.Equal((null, 0), (standing.Open, standing.QualifyingWins));
        Assert.Empty(standing.Ended);
    }

    [Fact]
    public void Property_over_any_history_the_runs_add_up_and_each_pays_once()
    {
        var random = new Random(176);
        for (var trial = 0; trial < 12; trial++)
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            var length = random.Next(1, 5);
            var needed = random.Next(1, 4);
            rules = ChampionsConfig.Default with { RunMatches = length, QualifyWins = needed, Rewards = Table(length) };
            var store = WithClub();
            var service = Service(store);

            // What a plain model of the rules expects: the wins so far, or the open run's record.
            var qualifying = 0;
            (int Wins, int Played)? open = null;
            var ended = new List<(int Wins, int Played)>();
            var counted = new List<(long Id, LadderResult Result)>();
            for (var step = 0; step < 40; step++)
            {
                if (random.Next(2) == 0)
                {
                    var won = random.Next(3) > 0;
                    SquadBattlesMatch(store, won);
                    if (open is null && won && ++qualifying == needed)
                    {
                        (open, qualifying) = ((0, 0), 0);
                    }
                }
                else if (open is { } run)
                {
                    var result = (LadderResult)random.Next(4);
                    var id = Enter(service, store);
                    Assert.Equal(ChampionsApplicationKind.Applied, service.Apply(id, result).Kind);
                    counted.Add((id, result));
                    open = (run.Wins + (result == LadderResult.Win ? 1 : 0), run.Played + 1);
                    if (open.Value.Played == length)
                    {
                        ended.Add(open.Value);
                        open = null;
                    }
                }

                if (counted.Count > 0)
                {
                    var (id, result) = counted[random.Next(counted.Count)];
                    Assert.Equal(ChampionsApplicationKind.AlreadyApplied, service.Apply(id, result).Kind);
                }

                var standing = service.Standing();
                Assert.Equal(open, standing.Open is { } o ? (o.Wins, o.Played) : ((int, int)?)null);
                Assert.Equal(qualifying, standing.QualifyingWins);
                Assert.Equal(ended, standing.Ended.Select(r => (r.Wins, r.Played)));
                Assert.All(standing.Ended, r => Assert.Equal((length, r.Played), (r.Length, r.Wins + r.Losses)));
                Assert.Equal(
                    ended.Select(r => 100L + r.Wins),
                    store.Ledger().Where(e => e.Kind == "champions_reward").Select(e => e.CoinsDelta));
            }

            store.Verify();
        }
    }

    [Fact]
    public void A_saved_club_of_version_7_gets_the_champions_tables_after_a_copy()
    {
        var store = WithClub();
        Qualify(store);
        Execute("DROP TABLE champions_match; DROP TABLE champions_run; DELETE FROM schema_version WHERE version = 8");
        SqliteConnection.ClearAllPools();

        var moved = ClubStore.Open(DbPath);

        Assert.Equal(Migrations.All.Count, moved.SchemaVersion);
        Assert.EndsWith($"-before-v{Migrations.All.Count}.db", moved.MigrationBackupPath);
        Assert.Equal(1, Service(moved).Standing().Open!.Number);
        moved.Verify();
    }

    private static PackDefinition Pack => PackConfig.Default.Packs[0];

    private static List<ChampionsReward> Table(int length) =>
        Enumerable.Range(0, length + 1).Select(wins => new ChampionsReward(100 + wins, [])).ToList();

    private static NewMatch Started(int mode = ChampionsMode, bool ranked = true) =>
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

    private ChampionsRuns Service(ClubStore store) =>
        new(store, CatalogPath, rules, Packs(), StarterSquadConfig.Default, () => 5);

    private void SquadBattlesMatch(ClubStore store, bool won)
    {
        store.StartMatch(Started(SquadBattles, ranked: false));
        var score = won ? new MatchScore(3, 1, false, false) : new MatchScore(1, 3, false, false);
        var recording = store.RecordResult(
            new MatchResult($"sb-{++reports}", 0, score), new MatchRewards(600, 400, 300));
        Assert.Equal(RecordingKind.Recorded, recording.Kind);
    }

    private void Qualify(ClubStore store)
    {
        for (var i = 0; i < rules.QualifyWins; i++)
        {
            SquadBattlesMatch(store, won: true);
        }
    }

    private static long Enter(ChampionsRuns service, ClubStore store)
    {
        var id = store.StartMatch(Started());
        Assert.Equal(ChampionsEntry.Entered, service.Enter(id));
        return id;
    }

    private static void Play(ChampionsRuns service, ClubStore store, LadderResult result) =>
        Assert.Equal(ChampionsApplicationKind.Applied, service.Apply(Enter(service, store), result).Kind);

    private ClubStore WithClub()
    {
        var store = ClubStore.Open(DbPath);
        Create(store);
        return store;
    }

    private string Dump() => ClubOfVersion1.Dump(DbPath);

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DbPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
