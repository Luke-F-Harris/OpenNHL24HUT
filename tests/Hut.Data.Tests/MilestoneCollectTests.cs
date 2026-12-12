using Hut.Core.Milestones;
using Hut.Core.Packs;
using Hut.Core.Starter;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>
/// Collecting milestone rewards (T-168, REQ-026): coins and packs once, in one transaction, never for
/// an unfinished, unknown or collected milestone. Every club here is made up.
/// </summary>
public sealed class MilestoneCollectTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-collect-" + Guid.NewGuid().ToString("N"));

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

    private static PackDefinition Pack => PackConfig.Default.Packs[0];

    private static PackConfig Packs()
    {
        var shipped = PackConfig.Default;
        return shipped with
        {
            Bands = [new RatingBand("any", 0, 1)],
            Packs = [Pack with { Cards = [new PackCards(3, [new BandOdds("any", 1)])] }],
        };
    }

    private static readonly MilestoneConfig Config = new([new MilestoneGroup(1, "G", 1,
    [
        new Milestone(1, "Coins", MilestoneEvent.Wins, 0, 2, 500, [], ""),
        new Milestone(2, "Pack", MilestoneEvent.GamesPlayed, 0, 1, 0, [11], ""),
        new Milestone(3, "Both", MilestoneEvent.Goals, 0, 3, 250, [11], ""),
    ])]);

    private ClubStore WithClub()
    {
        MadeUpCatalog.Write(CatalogPath, MadeUpCatalog.Pool(12));
        var store = ClubStore.Open(DbPath);
        store.CreateClub(new NewClub("Keepers", "KEP", 1000, [new NewCard(1, 11, "starter_squad")], TestLineup.Of(1)));
        return store;
    }

    private MilestoneService Service(ClubStore store, MilestoneConfig? config = null) =>
        new(store, CatalogPath, config ?? Config, Packs() with { Packs = [Pack with { Id = 11, Cards = [new PackCards(3, [new BandOdds("any", 1)])] }] }, StarterSquadConfig.Default, () => 5);

    [Fact]
    public void A_finished_milestone_pays_its_coins_and_pack_once()
    {
        var store = WithClub();
        store.CountMatchForMilestones(1, [new(1, 2, 2), new(2, 1, 1), new(3, 3, 3)]);
        var service = Service(store);

        var first = service.Collect([1, 2, 3]);

        Assert.Equal([1, 2, 3], first.Collected.Select(m => m.Id));
        Assert.Equal(1750L, first.Coins);
        var club = store.Load()!;
        Assert.Equal((1750L, 1750L), (club.Coins, club.LedgerSum));
        Assert.Equal(2, club.UnopenedPacks.Count);
        Assert.Equal([MilestoneState.Collected], store.MilestoneProgress().Select(m => m.State).Distinct());
        Assert.All(store.MilestoneProgress(), m => Assert.NotNull(m.CollectedAt));
        var paid = store.Ledger().Where(e => e.Kind == "milestone_reward").ToList();
        Assert.Equal([500, 250], paid.Select(e => (int)e.CoinsDelta));
        store.Verify();

        var again = service.Collect([1, 2, 3]);

        Assert.Empty(again.Collected);
        Assert.Equal(1750L, store.Load()!.Coins);
        Assert.Equal(2, store.Load()!.UnopenedPacks.Count);
    }

    [Fact]
    public void An_unfinished_unknown_or_unlisted_milestone_pays_nothing()
    {
        var store = WithClub();
        store.CountMatchForMilestones(1, [new(1, 1, 2)]);

        var result = Service(store).Collect([1, 2, 3, 99]);

        Assert.Empty(result.Collected);
        Assert.Equal((1000L, MilestoneState.InProgress), (store.Load()!.Coins, store.MilestoneProgress().Single().State));
        Assert.Empty(store.Load()!.UnopenedPacks);
    }

    [Fact]
    public void Only_the_asked_milestones_are_collected_and_a_raised_goal_is_not_complete()
    {
        var store = WithClub();
        store.CountMatchForMilestones(1, [new(1, 2, 2), new(2, 1, 1)]);

        var one = Service(store).Collect([2, 2]);

        Assert.Equal([2], one.Collected.Select(m => m.Id));
        Assert.Equal([MilestoneState.Complete, MilestoneState.Collected], store.MilestoneProgress().Select(m => m.State));
        var raised = new MilestoneConfig([new MilestoneGroup(1, "G", 1, [new Milestone(1, "Coins", MilestoneEvent.Wins, 0, 9, 500, [], "")])]);
        Assert.Empty(Service(store, raised).Collect([1]).Collected);
        Assert.Equal(1000L, store.Load()!.Coins);
    }

    [Fact]
    public void A_pack_that_cannot_be_drawn_leaves_everything_as_it_was()
    {
        var store = WithClub();
        store.CountMatchForMilestones(1, [new(1, 2, 2), new(3, 3, 3)]);
        var broken = new MilestoneConfig([new MilestoneGroup(1, "G", 1,
        [
            new Milestone(1, "Coins", MilestoneEvent.Wins, 0, 2, 500, [], ""),
            new Milestone(3, "Both", MilestoneEvent.Goals, 0, 3, 250, [77], ""),
        ])]);

        Assert.Throws<ClubStoreException>(() => Service(store, broken).Collect([1, 3]));

        Assert.Equal(1000L, store.Load()!.Coins);
        Assert.Equal([MilestoneState.Complete, MilestoneState.Complete], store.MilestoneProgress().Select(m => m.State));
        Assert.Empty(store.Load()!.UnopenedPacks);
    }
}
