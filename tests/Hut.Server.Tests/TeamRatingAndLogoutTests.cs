using Hut.Blaze;
using Hut.Core.Strength;
using Hut.Data;
using Microsoft.Data.Sqlite;

namespace Hut.Server.Tests;

/// <summary>
/// T-106: the squad reply (707) carries the saved squad's overall rating in RTNG, which the team
/// bar reads as its "OVR", and the card logout (102) gets a success. Every player here is made up.
/// </summary>
public sealed class TeamRatingAndLogoutTests : IDisposable
{
    private const ushort SquadLoad = 707;
    private const ushort Logout = 102;

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Fact]
    public void The_squad_reply_carries_the_rating_of_the_saved_lineup()
    {
        var body = world.Created().Send(SquadLoad).Body();

        var expected = TeamStrength.Overall(Lineup(), StrengthWeights.Default);
        Assert.Equal(expected, Rating(body));
        // The made-up players are all rated 70 to 79.
        Assert.InRange(expected, 70, 79);
    }

    [Fact]
    public void The_weights_of_the_settings_decide_which_cards_count()
    {
        world.Created();
        var goalie = Lineup().First(card => card.Position == 5).Overall;
        var changed = world.Pool.Select(p => p with { Overall = p.Position == 5 ? goalie : 40 }).ToList();
        world.Rewrite(changed);

        var body = world.Start(
            """
            { "strength": { "weights": { "forward_lines": [0, 0, 0, 0], "defense_pairs": [0, 0, 0], "goalies": [1, 0] } } }
            """).Send(SquadLoad).Body();

        Assert.Equal(goalie, Rating(body));
    }

    [Fact]
    public void A_club_saved_earlier_gets_its_rating_from_the_catalog_when_asked()
    {
        world.Created();
        // The catalog changes after the club was saved; nothing about a rating is saved in the club.
        world.Rewrite(world.Pool.Select(p => p with { Overall = 83 }).ToList());
        SqliteConnection.ClearAllPools();

        var body = world.Start(store: ClubStore.Open(world.ClubPath)).Send(SquadLoad).Body();

        Assert.Equal(83, Rating(body));
    }

    [Fact]
    public void The_logout_gets_an_empty_success()
    {
        var result = world.Created().Send(
            Logout, new TdfStruct([new TdfField("DU", new TdfInteger(0))]));

        Assert.True(result.Handled);
        Assert.Empty(result.Body().Fields);
    }

    [Fact]
    public void The_logout_succeeds_without_a_club_and_changes_nothing()
    {
        var result = world.Start().Send(Logout);

        Assert.True(result.Handled);
        Assert.Empty(result.Body().Fields);
        Assert.Null(world.Store.Load());
    }

    // The saved club's cards by position, then number: the order in which each position's players
    // fill the lines of a new club, with the catalog's position and overall.
    private List<(int Position, int Overall)> Lineup()
    {
        var club = Assert.IsType<SavedClub>(world.Store.Load());
        var cards = club.Cards.ToDictionary(c => c.Id, c => c.CatalogId);
        var players = world.Pool.ToDictionary(p => p.GameId);
        return cards.OrderBy(c => c.Key)
            .Select(c => players[(int)c.Value])
            .OrderBy(p => p.Position)
            .Select(p => (p.Position, p.Overall!.Value))
            .ToList();
    }

    private static long Rating(TdfStruct body) =>
        Assert.IsType<TdfInteger>(Assert.Single(body.Fields, f => f.Tag == "RTNG").Value).Value;
}
