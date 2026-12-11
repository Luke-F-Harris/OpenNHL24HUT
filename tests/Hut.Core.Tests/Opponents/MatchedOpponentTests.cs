using Hut.Core.Config;
using Hut.Core.Opponents;
using Hut.Core.Starter;
using Hut.Core.Strength;

namespace Hut.Core.Tests.Opponents;

/// <summary>
/// An opponent near the player's strength (T-150, design 3.7, REQ-041, 042): the target within the
/// band, moved by the bonus; a full legal team; the same seed, the same team. Every player is made up.
/// </summary>
public sealed class MatchedOpponentTests
{
    private static readonly StarterSquadConfig Rules = StarterSquadConfig.Default;
    private static readonly StrengthWeights Weights = StrengthWeights.Default;
    private static readonly IReadOnlyList<SquadBattlesClubConfig> Clubs = SquadBattlesConfig.Default.Opponents;

    [Theory]
    [InlineData(60.0)]
    [InlineData(68.3)]
    [InlineData(75.0)]
    [InlineData(82.7)]
    [InlineData(90.0)]
    public void The_team_is_within_the_band_of_the_players_strength(double strength)
    {
        var pool = Pool();

        for (var seed = 0; seed < 40; seed++)
        {
            var opponent = Make(pool, strength, seed);

            var made = Strength(opponent);
            // The band, and the 1.0 the repair pass may stay off its target (design 3.7 step 5).
            Assert.InRange(made, strength - 3.0, strength + 3.0);
            Assert.Equal((int)Math.Round(made, MidpointRounding.AwayFromZero), opponent.Overall);
        }
    }

    [Fact]
    public void The_bonus_moves_the_target_up()
    {
        var pool = Pool();

        for (var seed = 0; seed < 20; seed++)
        {
            var made = Strength(Make(pool, 74.0, seed, band: 0, bonus: 4.5));

            Assert.InRange(made, 77.5, 79.5);
        }
    }

    [Fact]
    public void The_team_fills_every_place_with_a_player_of_its_position_and_none_twice()
    {
        var opponent = Make(Pool(), 77.0, 5);

        Assert.Equal(StarterSquad.Size, opponent.Cards.Count);
        Assert.Equal([4, 4, 4, 3, 3, 2], Enumerable.Range(0, 6).Select(p => opponent.Cards.Count(c => c.Player.Position == p)));
        Assert.Equal(StarterSquad.Size, opponent.Cards.Select(c => c.Player.GameId).Distinct().Count());
        // The better player of a position stands in the earlier line (design 3.7 step 2).
        foreach (var position in opponent.Cards.GroupBy(c => c.Player.Position))
        {
            var ratings = position.Select(c => c.Player.Overall!.Value).ToList();
            Assert.Equal(ratings.OrderDescending(), ratings);
        }
    }

    [Fact]
    public void The_same_seed_gives_the_same_team_whatever_the_order_of_the_players()
    {
        var pool = Pool();
        var first = Make(pool, 76.0, 99);

        pool.Reverse();
        var second = Make(pool, 76.0, 99);

        Assert.Equal(first.Club, second.Club);
        Assert.Equal(first.Cards.Select(c => c.Player.GameId), second.Cards.Select(c => c.Player.GameId));
        Assert.Equal(99, first.Seed);
    }

    [Fact]
    public void Different_seeds_give_different_teams_and_clubs_of_the_local_list()
    {
        var pool = Pool();

        var teams = Enumerable.Range(0, 20).Select(seed => Make(pool, 76.0, seed)).ToList();

        Assert.True(teams.Select(t => string.Join(',', t.Cards.Select(c => c.Player.GameId))).Distinct().Count() > 15);
        Assert.True(teams.Select(t => t.Club).Distinct().Count() > 3);
        Assert.All(teams, t => Assert.Contains(t.Club, Clubs));
    }

    [Fact]
    public void The_given_numbers_are_the_teams()
    {
        var opponent = MatchedOpponent.Generate(Pool(), Rules, Clubs, Weights, 75, 2, 0, 1, userId: 2100000007, poolId: 11);

        Assert.Equal((2100000007L, 11), (opponent.UserId, opponent.PoolId));
    }

    // A strength far outside what the catalog holds gives the nearest team there is.
    [Theory]
    [InlineData(0.0, 50, 60)]
    [InlineData(99.0, 90, 99)]
    public void A_strength_the_catalog_cannot_reach_gives_the_nearest_team(double strength, int least, int most)
    {
        var opponent = Make(Pool(), strength, 3);

        Assert.InRange(opponent.Overall, least, most);
    }

    [Fact]
    public void Too_few_players_of_a_position_fail()
    {
        var pool = Pool().Where(p => p.Position != 5).ToList();

        Assert.Throws<StarterSquadException>(() => Make(pool, 75.0, 1));
    }

    private static Opponent Make(
        IReadOnlyList<CatalogPlayer> pool, double strength, int seed, double band = 2, double bonus = 0) =>
        MatchedOpponent.Generate(pool, Rules, Clubs, Weights, strength, band, bonus, seed, 2100000000, 11);

    private static double Strength(Opponent opponent) =>
        TeamStrength.Of(opponent.Cards.Select(c => (c.Player.Position, c.Player.Overall!.Value)), Weights);

    // Four made-up players of every position at every overall rating from 55 to 95.
    private static List<CatalogPlayer> Pool()
    {
        string[] skater = ["skill_skate", "skill_shoot", "skill_puck", "skill_physical", "skill_defense"];
        string[] goalie = ["skill_athletics", "skill_control", "skill_reflex"];
        return (from overall in Enumerable.Range(55, 41)
                from position in Enumerable.Range(0, 6)
                from copy in Enumerable.Range(0, 4)
                let id = (overall * 100) + (position * 10) + copy
                select new CatalogPlayer(
                    id, id, $"Testy{id}", $"Madeup{id}", position, id % 32, overall, true,
                    (position == 5 ? goalie : skater).ToDictionary(n => n, _ => 50))).ToList();
    }
}
