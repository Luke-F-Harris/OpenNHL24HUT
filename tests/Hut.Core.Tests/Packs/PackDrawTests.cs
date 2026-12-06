using Hut.Core.Packs;
using Hut.Core.Starter;

namespace Hut.Core.Tests.Packs;

/// <summary>The drawing of a pack's cards (T-125, REQ-021). Every player is made up.</summary>
public class PackDrawTests
{
    private static readonly StarterSquadConfig Rules = StarterSquadConfig.Default;

    [Fact]
    public void Every_draw_gives_the_packs_number_of_different_eligible_players_from_the_bands_of_its_odds()
    {
        var pool = Pool();
        var random = new Random(125);
        for (var run = 0; run < 400; run++)
        {
            var config = Config(Enumerable.Range(0, random.Next(1, 4)).Select(_ => Group(random)).ToArray());
            var pack = config.Packs[0];

            var drawn = PackDraw.Draw(pack, config, Rules, pool, random.Next());

            Assert.Equal(pack.CardCount, drawn.Count);
            Assert.Equal(drawn.Count, drawn.Select(p => p.GameId).Distinct().Count());
            var at = 0;
            foreach (var group in pack.Cards)
            {
                foreach (var player in drawn.Skip(at).Take(group.Count))
                {
                    Assert.InRange(player.Team, 0, 31);
                    Assert.True(player.HasPortrait);
                    var band = config.BandOf(player.Overall!.Value).Name;
                    Assert.Contains(group.Odds, o => o.Band == band && o.Weight > 0);
                }

                at += group.Count;
            }
        }
    }

    [Fact]
    public void The_same_seed_gives_the_same_cards_whatever_the_players_order()
    {
        var config = Config(new PackCards(5, [new("low", 1), new("high", 1)]));

        var one = Numbers(PackDraw.Draw(config.Packs[0], config, Rules, Pool(), 9));

        Assert.Equal(one, Numbers(PackDraw.Draw(config.Packs[0], config, Rules, Pool().AsEnumerable().Reverse(), 9)));
        Assert.NotEqual(one, Numbers(PackDraw.Draw(config.Packs[0], config, Rules, Pool(), 10)));
    }

    [Fact]
    public void The_bands_come_out_about_as_often_as_their_odds_say()
    {
        var config = Config(new PackCards(1, [new("low", 80), new("middle", 15), new("high", 5)]));
        var pool = Pool();
        const int Draws = 20000;

        var counts = Enumerable.Range(0, Draws)
            .Select(seed => config.BandOf(PackDraw.Draw(config.Packs[0], config, Rules, pool, seed)[0].Overall!.Value).Name)
            .GroupBy(name => name)
            .ToDictionary(g => g.Key, g => g.Count() / (double)Draws);

        Assert.InRange(counts["low"], 0.78, 0.82);
        Assert.InRange(counts["middle"], 0.13, 0.17);
        Assert.InRange(counts["high"], 0.04, 0.06);
    }

    [Fact]
    public void A_band_of_weight_0_gives_nothing_and_needs_no_players()
    {
        var config = Config(new PackCards(3, [new("low", 1), new("high", 0)]));
        var pool = Pool().Where(p => p.Overall < 80).ToList();

        Assert.All(PackDraw.Draw(config.Packs[0], config, Rules, pool, 1), p => Assert.True(p.Overall < 80));
    }

    [Fact]
    public void A_pool_that_cannot_fill_a_band_of_the_odds_is_refused_whatever_the_seed()
    {
        // Three cards could come from the high band, which holds two players.
        var config = Config(new PackCards(3, [new("low", 1000000), new("high", 1)]));
        var pool = Pool().Where(p => p.Overall < 85).Concat(Pool().Where(p => p.Overall >= 85).Take(2)).ToList();

        for (var seed = 0; seed < 20; seed++)
        {
            var refused = Assert.Throws<PackDrawException>(() => PackDraw.Draw(config.Packs[0], config, Rules, pool, seed));
            Assert.Contains("high", refused.Message);
            Assert.DoesNotContain("Madeup", refused.Message);
        }
    }

    private static PackCards Group(Random random)
    {
        var odds = new[] { "low", "middle", "high" }.Select(b => new BandOdds(b, random.Next(0, 4))).ToList();
        if (odds.All(o => o.Weight == 0))
        {
            odds[random.Next(3)] = odds[0] with { Weight = 1 };
            odds = odds.GroupBy(o => o.Band).Select(g => g.Last()).ToList();
        }

        return new PackCards(random.Next(1, 5), odds);
    }

    private static PackConfig Config(params PackCards[] groups) => new(
        0,
        31,
        true,
        [new("low", 0, 10), new("middle", 80, 20), new("high", 85, 30)],
        [new(1, "A pack", "Made up", "art", PackSection.Essentials, 100, groups)]);

    private static IEnumerable<int> Numbers(IEnumerable<CatalogPlayer> players) => players.Select(p => p.GameId);

    // 600 made-up players, overall 70 to 99, some outside the pool: another league's team, no
    // portrait, no overall.
    private static List<CatalogPlayer> Pool() => Enumerable.Range(0, 600).Select(i =>
    {
        var position = i % 6;
        var names = position == 5
            ? new[] { "skill_athletics", "skill_control", "skill_reflex" }
            : ["skill_skate", "skill_shoot", "skill_puck", "skill_physical", "skill_defense"];
        return new CatalogPlayer(
            1000 + i,
            i,
            "Testy",
            $"Madeup{i}",
            position,
            i % 17 == 0 ? 40 : i % 32,
            i % 19 == 0 ? null : 70 + (i / 6 % 30),
            i % 23 != 0,
            names.ToDictionary(n => n, _ => 50));
    }).ToList();
}
