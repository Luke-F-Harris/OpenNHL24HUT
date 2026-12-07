using Hut.Blaze;
using Hut.Core.Lineups;
using Hut.Core.Strength;
using Hut.Data;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Server.Tests;

/// <summary>
/// The squad reply (707) and its rating from the lineup storage of T-120: empty positions, several
/// lineups, the values kept per lineup, and a club migrated from the earlier storage. Every player
/// and value here is made up.
/// </summary>
public sealed class LineupSquadTests : IDisposable
{
    private const ushort SquadLoad = 707;

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Fact]
    public void Empty_positions_are_sent_as_0_and_do_not_count_in_the_rating()
    {
        var session = world.Created();
        var positions = new long[LineupShape.Positions];
        positions[0] = 5;
        positions[65] = 20;
        world.Store.SaveLineup(1, positions, LineupValues.None);

        var body = session.Send(SquadLoad).Body();

        Assert.Equal(positions, Sent(body));
        Assert.Equal(23, Items(body, "LN").Count);
        // Only the lineup's cards: the game takes every card listed here to be in the lineup (T-121).
        Assert.Equal([5L, 20], Items(body, "PLRS").Select(c => Number(c, "CID")));
        var lineup = new int?[LineupShape.Positions];
        lineup[0] = OverallOf(5);
        lineup[65] = OverallOf(20);
        Assert.Equal(TeamStrength.OverallOfLineup(lineup, StrengthWeights.Default), Number(body, "RTNG"));
    }

    [Fact]
    public void A_lineup_without_any_player_is_sent_with_a_rating_of_0_and_still_opens_the_hub()
    {
        var session = world.Created();
        world.Store.SaveLineup(1, new long[LineupShape.Positions], LineupValues.None);

        var entry = session.Send(CardHouseHandlers.Login, CatalogWorld.Login(0, "", ""));

        Assert.Equal("Keepers", Text(entry.Body(), "NAME"));
        Assert.Equal(0, Number(session.Send(SquadLoad).Body(), "RTNG"));
    }

    [Fact]
    public void The_values_kept_with_a_lineup_are_sent_back_with_its_squad()
    {
        var session = world.Created();
        var strategies = new TdfField("STGY", new TdfList(
            TdfType.Integer, [new TdfInteger(3), new TdfInteger(0), new TdfInteger(7)]));
        var horn = new TdfField("AUGH", new TdfInteger(12));
        var positions = world.Store.Load()!.ActiveLineup.Positions;
        world.Store.SaveLineup(1, positions, new LineupValues(
            LineupFields.Pack(strategies), null, null, LineupFields.Pack(horn), null));

        var body = session.Send(SquadLoad).Body();

        Assert.Equal(
            ["ACTV", "AUGH", "JEAA", "JEHA", "JERA", "JERH", "LN", "LOGO", "NAME", "PLRS", "RTNG", "SQID", "STGY", "TMAB", "UID"],
            body.Fields.Select(f => f.Tag));
        Assert.Equal(12, Number(body, "AUGH"));
        Assert.Equal(
            [3L, 0, 7],
            Assert.IsType<TdfList>(Value(body, "STGY")).Items.Select(i => Assert.IsType<TdfInteger>(i).Value));
    }

    [Fact]
    public void The_squad_asked_for_by_number_is_that_lineup_and_0_is_the_active_one()
    {
        var session = world.Created();
        var other = new long[LineupShape.Positions];
        other[1] = 2;
        var id = world.Store.AddLineup("Second", other, LineupValues.None, activate: false);

        var second = session.Send(SquadLoad, Ask(id)).Body();
        Assert.Equal((id, 0L), (Number(second, "SQID"), Number(second, "ACTV")));
        Assert.Equal(other, Sent(second));
        var active = session.Send(SquadLoad, Ask(0)).Body();
        Assert.Equal((1L, 1L), (Number(active, "SQID"), Number(active, "ACTV")));

        world.Store.ActivateLineup(id);

        var now = session.Send(SquadLoad, Ask(0)).Body();
        Assert.Equal((id, 1L), (Number(now, "SQID"), Number(now, "ACTV")));
        Assert.False(session.Send(SquadLoad, Ask(99)).Handled);
    }

    [Fact]
    public void A_migrated_club_gets_the_same_squad_reply_as_before()
    {
        // A creation holds what the earlier storage held: its cards in card order, and as a lineup
        // the same cards by position. The lines it answers are those of the earlier server.
        var created = world.Created().Send(SquadLoad).Body();
        var club = world.Store.Load()!;
        using var old = new CatalogWorld();
        SqliteConnection.ClearAllPools();
        File.Delete(old.ClubPath);
        ClubOfVersion1.Write(old.ClubPath, club.Cards.Select(c => (c.Id, c.CatalogId)).ToList(), club.Coins);

        var migrated = old.Start(store: ClubStore.Open(old.ClubPath)).Send(SquadLoad).Body();

        Assert.Equal(TdfEncoder.Encode(created).ToArray(), TdfEncoder.Encode(migrated).ToArray());
    }

    private static TdfStruct Ask(long squad) => new(
        [new TdfField("SQID", new TdfInteger(squad)), new TdfField("TYPE", new TdfInteger(0))]);

    // The 75 positions as the reply's lines give them, in the order of a save.
    private static List<long> Sent(TdfStruct body) => Items(body, "LN")
        .OrderBy(l => Number(l, "LT")).ThenBy(l => Number(l, "LI"))
        .SelectMany(l => Assert.IsType<TdfList>(Value(l, "CDS")).Items.Select(i => Assert.IsType<TdfInteger>(i).Value))
        .ToList();

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static List<TdfStruct> Items(TdfStruct body, string tag) =>
        Assert.IsType<TdfList>(Value(body, tag)).Items.Select(Assert.IsType<TdfStruct>).ToList();

    private int OverallOf(long card)
    {
        var catalogId = world.Store.Load()!.Cards.Single(c => c.Id == card).CatalogId;
        return world.Pool.Single(p => p.GameId == catalogId).Overall!.Value;
    }
}
