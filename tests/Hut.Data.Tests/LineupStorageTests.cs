using Hut.Core.Lineups;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>
/// The lineup storage of T-120 (design 3.10): 75 positions in which a card may repeat and a
/// position may be empty, five values kept as given, several lineups with exactly one active, and
/// no card the club does not own. Every card and value here is made up.
/// </summary>
public sealed class LineupStorageTests : IDisposable
{
    private static readonly LineupValues Values = new([1, 2, 3], [4], [5, 0], [], [255, 6]);

    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-lineups-" + Guid.NewGuid().ToString("N"));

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
    public void Repeated_cards_empty_positions_and_the_five_values_are_read_back_unchanged()
    {
        var store = Club();
        var positions = Repeating();

        store.SaveLineup(1, positions, Values);
        SqliteConnection.ClearAllPools();

        var lineup = Assert.Single(ClubStore.Open(DbPath).Load()!.Lineups);
        Assert.Equal(positions, lineup.Positions);
        Assert.Equal((1L, "Main", true), (lineup.Id, lineup.Name, lineup.IsActive));
        Assert.Equal(Values.Strategies, lineup.Values.Strategies);
        Assert.Equal(Values.Abilities, lineup.Values.Abilities);
        Assert.Equal(Values.AudioCity, lineup.Values.AudioCity);
        // Empty is a value of its own, not "absent".
        Assert.Equal(Values.GoalHorn, lineup.Values.GoalHorn);
        Assert.Equal(Values.AudioTeam, lineup.Values.AudioTeam);
    }

    [Fact]
    public void A_new_club_s_lineup_has_no_kept_values()
    {
        var values = Club().Load()!.ActiveLineup.Values;

        Assert.Equal(LineupValues.None, values);
    }

    [Fact]
    public void A_lineup_with_every_position_empty_can_be_stored()
    {
        var store = Club();

        store.SaveLineup(1, new long[75], LineupValues.None);

        Assert.All(store.Load()!.ActiveLineup.Positions, card => Assert.Equal(0, card));
    }

    [Theory]
    [InlineData(99)]
    [InlineData(-1)]
    public void A_position_naming_a_card_the_club_does_not_own_cannot_be_stored(long card)
    {
        var store = Club();
        var before = store.Load()!.ActiveLineup;
        var bad = Repeating();
        bad[74] = card;

        Assert.Throws<ClubStoreException>(() => store.SaveLineup(1, bad, Values));
        Assert.Throws<ClubStoreException>(() => store.AddLineup("Other", bad, Values, activate: true));
        Assert.Throws<ClubStoreException>(() => store.CreateClub(Sample(bad)));

        var after = Assert.Single(store.Load()!.Lineups);
        Assert.Equal(before.Positions, after.Positions);
        Assert.Equal(LineupValues.None, after.Values);
        Assert.True(after.IsActive);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(74)]
    [InlineData(76)]
    public void A_lineup_without_75_positions_is_refused(int count)
    {
        var store = Club();

        Assert.Throws<ClubStoreException>(() => store.SaveLineup(1, new long[count], Values));
        Assert.Throws<ClubStoreException>(() => store.AddLineup("Other", new long[count], Values, activate: false));
        Assert.Throws<ClubStoreException>(() => store.CreateClub(Sample(new long[count])));

        Assert.Single(store.Load()!.Lineups);
    }

    [Fact]
    public void Several_lineups_are_kept_and_exactly_one_is_active()
    {
        var store = Club();

        var second = store.AddLineup("Second", Repeating(), Values, activate: false);
        Assert.Equal([(1L, true), (second, false)], Active(store));
        var third = store.AddLineup("Third", new long[75], LineupValues.None, activate: true);
        Assert.Equal([(1L, false), (second, false), (third, true)], Active(store));
        store.ActivateLineup(second);

        Assert.Equal([(1L, false), (second, true), (third, false)], Active(store));
        Assert.Equal("Second", store.Load()!.ActiveLineup.Name);
        Assert.Equal(Repeating(), store.Load()!.ActiveLineup.Positions);
        store.Verify();
    }

    [Fact]
    public void An_unknown_lineup_cannot_be_saved_or_activated_and_nothing_changes()
    {
        var store = Club();

        Assert.Throws<ClubStoreException>(() => store.ActivateLineup(7));
        Assert.Throws<ClubStoreException>(() => store.SaveLineup(7, Repeating(), Values));

        Assert.Equal([(1L, true)], Active(store));
        Assert.Equal(LineupValues.None, store.Load()!.ActiveLineup.Values);
    }

    [Fact]
    public void A_lineup_is_renamed_and_nothing_else_of_it_changes()
    {
        var store = Club();
        store.SaveLineup(1, Repeating(), Values);

        store.RenameLineup(1, "Renamed");

        var lineup = Assert.Single(ClubStore.Open(DbPath).Load()!.Lineups);
        Assert.Equal(("Renamed", true), (lineup.Name, lineup.IsActive));
        Assert.Equal(Repeating(), lineup.Positions);
        Assert.Equal(Values.Strategies, lineup.Values.Strategies);
    }

    [Fact]
    public void A_lineup_that_is_not_active_is_deleted_with_its_positions()
    {
        var store = Club();
        var second = store.AddLineup("Second", Repeating(), Values, activate: false);

        store.DeleteLineup(second);

        Assert.Equal([(1L, true)], Active(store));
        // Its positions are gone too: the number can be given again.
        Assert.Equal(second, store.AddLineup("Again", new long[75], LineupValues.None, activate: false));
        store.Verify();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(99)]
    public void The_active_lineup_and_an_unknown_one_cannot_be_deleted(long id)
    {
        var store = Club();
        store.AddLineup("Second", Repeating(), Values, activate: false);
        var before = store.Load()!.ActiveLineup.Positions;

        Assert.Throws<ClubStoreException>(() => store.DeleteLineup(id));

        Assert.Equal([(1L, true), (2L, false)], Active(store));
        Assert.Equal(before, store.Load()!.ActiveLineup.Positions);
    }

    [Fact]
    public void An_unknown_lineup_cannot_be_renamed()
    {
        var store = Club();

        Assert.Throws<ClubStoreException>(() => store.RenameLineup(7, "Renamed"));

        Assert.Equal("Main", Assert.Single(store.Load()!.Lineups).Name);
    }

    [Fact]
    public void The_database_itself_refuses_a_second_active_lineup()
    {
        var store = Club();
        store.AddLineup("Second", new long[75], LineupValues.None, activate: false);

        Assert.Throws<SqliteException>(() => Execute("UPDATE lineup SET is_active = 1"));
    }

    [Theory]
    [InlineData("UPDATE lineup SET is_active = 0")]
    [InlineData("DELETE FROM lineup_slot WHERE slot = 40")]
    public void A_club_without_an_active_lineup_or_with_a_lineup_that_is_not_whole_is_refused(string damage)
    {
        var store = Club();
        Execute(damage);

        Assert.Throws<ClubStoreException>(() => store.Load());
        Assert.Throws<ClubStoreException>(store.Verify);
    }

    private static List<(long, bool)> Active(ClubStore store) =>
        store.Load()!.Lineups.Select(l => (l.Id, l.IsActive)).ToList();

    // Cards repeat and every third position is empty.
    private static long[] Repeating() =>
        Enumerable.Range(0, LineupShape.Positions).Select(i => i % 3 == 2 ? 0L : 1 + (i % 2)).ToArray();

    private static NewClub Sample(IReadOnlyList<long> lineup) => new(
        "Keepers", "KEP", 10, [new NewCard(1, 101, "starter_pack"), new NewCard(2, 102, "starter_squad")], lineup);

    private ClubStore Club()
    {
        var store = ClubStore.Open(DbPath);
        store.CreateClub(Sample(TestLineup.Of(2, 1)));
        return store;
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
