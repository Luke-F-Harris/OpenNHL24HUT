using Hut.Core.Starter;

namespace Hut.Core.Tests.Starter;

public sealed class StarterSquadTests
{
    private static readonly StarterSquadConfig Config = StarterSquadConfig.Default;

    private static readonly string[] SkaterAttributes =
        ["skill_skate", "skill_shoot", "skill_puck", "skill_physical", "skill_defense", "skill_sense"];

    private static readonly string[] GoalieAttributes = ["skill_athletics", "skill_control", "skill_reflex"];

    // Made-up players only: names are "First<n>" and "Last<n>".
    private static CatalogPlayer Player(Random random, int id, int position, int team, int overall, bool portrait = true)
    {
        var names = position == 5 ? GoalieAttributes : SkaterAttributes;
        return new CatalogPlayer(
            id, 5000 + id, $"First{id}", $"Last{id}", position, team, overall, portrait,
            names.ToDictionary(n => n, _ => random.Next(30, 100)));
    }

    // A pool with players inside and outside every limit, in a mixed order.
    private static List<CatalogPlayer> Pool(Random random, int perPosition)
    {
        var players = new List<CatalogPlayer>();
        var id = 1;
        for (var position = 0; position < 6; position++)
        {
            for (var i = 0; i < perPosition; i++)
            {
                players.Add(Player(random, id++, position, random.Next(0, 32), random.Next(Config.OverallMin, Config.OverallMax + 1)));
            }

            // Not eligible: too weak, too strong, another league, no club, no portrait, no rating,
            // a missing attribute.
            players.Add(Player(random, id++, position, 5, Config.OverallMin - 1));
            players.Add(Player(random, id++, position, 5, Config.OverallMax + 1));
            players.Add(Player(random, id++, position, 40, 75));
            players.Add(Player(random, id++, position, -1, 75));
            players.Add(Player(random, id++, position, 5, 75, portrait: false));
            players.Add(Player(random, id++, position, 5, 75) with { Overall = null });
            var broken = Player(random, id++, position, 5, 75);
            players.Add(broken with { Attributes = broken.Attributes.Where(a => a.Key != "skill_reflex" && a.Key != "skill_skate").ToDictionary() });
        }

        return players.OrderBy(_ => random.Next()).ToList();
    }

    private static List<string> Describe(StarterSquad squad) =>
        squad.Cards.Select(c => $"{c.Player.GameId} {c.InPack} {string.Join("/", c.Ratings)}").ToList();

    private static int[] CountByPosition(IEnumerable<StarterCard> cards) =>
        Enumerable.Range(0, 6).Select(position => cards.Count(c => c.Player.Position == position)).ToArray();

    [Fact]
    public void Every_squad_is_legal_complete_and_inside_the_limits()
    {
        for (var run = 0; run < 200; run++)
        {
            var random = new Random(run);
            var pool = Pool(random, random.Next(4, 12));
            var config = Config with { Seed = random.Next() };

            var squad = StarterSquad.Choose(pool, config);

            Assert.Equal(20, squad.Cards.Count);
            Assert.Equal([4, 4, 4, 3, 3, 2], CountByPosition(squad.Cards));
            Assert.Equal(20, squad.Cards.Select(c => c.Player.GameId).Distinct().Count());
            Assert.Equal(12, squad.Cards.Count(c => c.Player.Position <= 2));
            Assert.Equal(6, squad.Cards.Count(c => c.Player.Position is 3 or 4));
            foreach (var card in squad.Cards)
            {
                Assert.True(StarterSquad.IsEligible(card.Player, config));
                Assert.InRange(card.Player.Team, config.FirstTeam, config.LastTeam);
                Assert.InRange(card.Player.Overall!.Value, config.OverallMin, config.OverallMax);
                Assert.True(card.Player.HasPortrait);
                Assert.Equal(5, card.Ratings.Count);
                Assert.All(card.Ratings, r => Assert.InRange(r, 0, 99));
            }
        }
    }

    [Fact]
    public void Exactly_ten_are_marked_for_the_pack_with_the_right_positions()
    {
        for (var run = 0; run < 100; run++)
        {
            var random = new Random(run);
            var squad = StarterSquad.Choose(Pool(random, 8), Config with { Seed = random.Next() });

            var pack = squad.Pack.ToList();

            Assert.Equal(10, pack.Count);
            Assert.Equal([2, 2, 2, 2, 1, 1], CountByPosition(pack));
            Assert.Equal(pack, squad.Cards.Where(c => c.InPack).ToList());
        }
    }

    [Fact]
    public void One_seed_gives_one_squad_whatever_the_order_of_the_input()
    {
        for (var run = 0; run < 50; run++)
        {
            var random = new Random(run);
            var pool = Pool(random, 9);
            var config = Config with { Seed = random.Next() };

            var first = StarterSquad.Choose(pool, config);
            var again = StarterSquad.Choose(pool, config);
            var reversed = StarterSquad.Choose(Enumerable.Reverse(pool), config);

            Assert.Equal(Describe(first), Describe(again));
            Assert.Equal(Describe(first), Describe(reversed));
        }
    }

    [Fact]
    public void Other_seeds_give_other_squads_when_there_are_enough_players()
    {
        var pool = Pool(new Random(7), 30);

        var squads = Enumerable.Range(1, 20)
            .Select(seed => StarterSquad.Choose(pool, Config with { Seed = seed }))
            .Select(s => string.Join(",", s.Cards.Select(c => c.Player.GameId)))
            .Distinct()
            .Count();

        Assert.Equal(20, squads);
    }

    [Fact]
    public void A_pool_with_exactly_enough_players_gives_all_of_them()
    {
        var pool = Pool(new Random(3), 0);
        var random = new Random(4);
        var exact = new List<CatalogPlayer>();
        var id = 1000;
        foreach (var (position, count) in new[] { (0, 4), (1, 4), (2, 4), (3, 3), (4, 3), (5, 2) })
        {
            exact.AddRange(Enumerable.Range(0, count).Select(_ => Player(random, id++, position, 3, 75)));
        }

        var squad = StarterSquad.Choose(pool.Concat(exact), Config);

        Assert.Equal(exact.Select(p => p.GameId).Order(), squad.Cards.Select(c => c.Player.GameId).Order());
    }

    [Fact]
    public void A_player_listed_twice_counts_once()
    {
        var random = new Random(5);
        var pool = Pool(random, 8);

        var squad = StarterSquad.Choose(pool.Concat(pool), Config);

        Assert.Equal(20, squad.Cards.Select(c => c.Player.GameId).Distinct().Count());
        Assert.Equal(Describe(StarterSquad.Choose(pool, Config)), Describe(squad));
    }

    [Fact]
    public void A_pool_that_is_too_small_gives_a_clear_error_that_names_the_positions_and_no_players()
    {
        var random = new Random(1);
        var pool = Pool(random, 8).Where(p => p.Position != 5 || p.GameId % 2 == 0).ToList();
        // Leave one eligible goalie and three eligible right defense.
        pool = pool.Where(p => !(p.Position == 5 && StarterSquad.IsEligible(p, Config))).Append(Player(random, 9001, 5, 1, 75)).ToList();
        pool = pool.Where(p => !(p.Position == 4 && StarterSquad.IsEligible(p, Config))).ToList();

        var error = Assert.Throws<StarterSquadException>(() => StarterSquad.Choose(pool, Config));

        Assert.Contains("RD: 0 of 3", error.Message);
        Assert.Contains("G: 1 of 2", error.Message);
        Assert.DoesNotContain("C:", error.Message);
        Assert.DoesNotContain("Last", error.Message);
    }

    [Fact]
    public void An_empty_pool_is_an_error_too()
    {
        Assert.Throws<StarterSquadException>(() => StarterSquad.Choose([], Config));
    }

    [Theory]
    [InlineData(31, true)]
    [InlineData(0, true)]
    [InlineData(32, false)]
    [InlineData(-1, false)]
    [InlineData(777, false)]
    [InlineData(500, false)]
    public void Eligibility_follows_the_team_range(int team, bool expected)
    {
        Assert.Equal(expected, StarterSquad.IsEligible(Player(new Random(1), 1, 0, team, 75), Config));
    }

    [Theory]
    [InlineData(69, false)]
    [InlineData(70, true)]
    [InlineData(79, true)]
    [InlineData(80, false)]
    public void Eligibility_follows_the_overall_band_inclusive(int overall, bool expected)
    {
        Assert.Equal(expected, StarterSquad.IsEligible(Player(new Random(1), 1, 0, 3, overall), Config));
    }

    [Fact]
    public void A_portrait_is_needed_only_when_the_setting_says_so()
    {
        var player = Player(new Random(1), 1, 0, 3, 75, portrait: false);

        Assert.False(StarterSquad.IsEligible(player, Config));
        Assert.True(StarterSquad.IsEligible(player, Config with { RequirePortrait = false }));
    }

    [Fact]
    public void A_position_outside_the_six_is_not_eligible()
    {
        Assert.False(StarterSquad.IsEligible(Player(new Random(1), 1, 0, 3, 75) with { Position = 6 }, Config));
        Assert.False(StarterSquad.IsEligible(Player(new Random(1), 1, 0, 3, 75) with { Position = -1 }, Config));
    }

    [Fact]
    public void A_skater_needs_the_skater_attributes_and_a_goalie_the_goalie_ones()
    {
        var skater = Player(new Random(1), 1, 0, 3, 75);
        var goalie = Player(new Random(1), 2, 5, 3, 75);

        Assert.False(StarterSquad.IsEligible(skater with { Attributes = goalie.Attributes }, Config));
        Assert.False(StarterSquad.IsEligible(goalie with { Attributes = skater.Attributes }, Config));
    }

    [Fact]
    public void Ratings_follow_the_formula_in_the_cards_order()
    {
        var skater = new CatalogPlayer(1, 1, "A", "B", 0, 3, 75, true, new Dictionary<string, int>
        {
            ["skill_skate"] = 71,
            ["skill_shoot"] = 72,
            ["skill_puck"] = 73,
            ["skill_physical"] = 74,
            ["skill_defense"] = 75,
        });
        var goalie = new CatalogPlayer(2, 2, "A", "B", 5, 3, 75, true, new Dictionary<string, int>
        {
            ["skill_athletics"] = 61,
            ["skill_control"] = 62,
            ["skill_reflex"] = 63,
        });

        Assert.Equal([71, 72, 73, 74, 75], StarterSquad.Ratings(skater, Config));
        Assert.Equal([61, 62, 62, 61, 63], StarterSquad.Ratings(goalie, Config));
    }

    [Fact]
    public void A_weighted_formula_averages_and_rounds_and_ratings_stay_from_0_to_99()
    {
        RatingFormula One(params (string, double)[] parts) =>
            new([[.. parts.Select(p => new AttributeWeight(p.Item1, p.Item2))], [new("a", 1)], [new("a", 1)], [new("a", 1)], [new("a", 1)]]);

        var player = new CatalogPlayer(1, 1, "A", "B", 0, 3, 75, true, new Dictionary<string, int> { ["a"] = 100, ["b"] = 51, ["c"] = -20 });

        // (3 * 100 + 1 * 51) / 4 = 87.75
        Assert.Equal(88, StarterSquad.Ratings(player, Config with { SkaterRatings = One(("a", 3), ("b", 1)) })[0]);
        // Half rounds away from zero: (100 + 51) / 2 = 75.5
        Assert.Equal(76, StarterSquad.Ratings(player, Config with { SkaterRatings = One(("a", 1), ("b", 1)) })[0]);
        Assert.Equal(99, StarterSquad.Ratings(player, Config with { SkaterRatings = One(("a", 1)) })[1]);
        Assert.Equal(0, StarterSquad.Ratings(player, Config with { SkaterRatings = One(("c", 1)) })[0]);
    }

    [Fact]
    public void Random_attributes_always_give_ratings_from_0_to_99()
    {
        var random = new Random(11);
        for (var i = 0; i < 500; i++)
        {
            var attributes = SkaterAttributes.Concat(GoalieAttributes).ToDictionary(n => n, _ => random.Next(-50, 200));
            foreach (var position in new[] { 0, 5 })
            {
                var player = new CatalogPlayer(i, i, "A", "B", position, 3, 75, true, attributes);
                Assert.All(StarterSquad.Ratings(player, Config), r => Assert.InRange(r, 0, 99));
            }
        }
    }
}
