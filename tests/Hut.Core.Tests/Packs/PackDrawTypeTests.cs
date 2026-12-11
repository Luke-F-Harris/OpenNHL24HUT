using Hut.Core.Packs;
using Hut.Core.Starter;

namespace Hut.Core.Tests.Packs;

/// <summary>Type rules in the draw (T-159, R-060): a slot names a card type and a rating range. Every player is made up.</summary>
public class PackDrawTypeTests
{
    private static readonly StarterSquadConfig Rules = StarterSquadConfig.Default;

    private static readonly IReadOnlyList<CardType> Types =
    [
        new(0, "Base", 0, 99),
        new(1, "Wide", 75, 99),
        new(2, "Narrow", 80, 84),
    ];

    [Fact]
    public void Every_card_of_a_typed_slot_has_the_type_and_a_rating_in_the_types_range_cut_by_the_slots_own()
    {
        var pool = Pool();
        var random = new Random(159);
        for (var run = 0; run < 300; run++)
        {
            var type = random.Next(0, 3);
            int? from = random.Next(2) == 0 ? null : random.Next(70, 90);
            int? to = random.Next(2) == 0 ? null : random.Next(85, 100);
            var count = random.Next(1, 5);
            var odds = random.Next(2) == 0 ? [] : new List<BandOdds> { new("low", 1), new("high", 1) };
            var config = Config(new PackCards(2, [new("low", 1), new("high", 1)]), new PackCards(count, odds, type, from, to));
            var range = (Min: Math.Max(Types[type].OverallMin, from ?? 0), Max: Math.Min(Types[type].OverallMax, to ?? 99));
            bool Holds(Func<CatalogPlayer, bool> band) =>
                pool.Count(p => p.Overall >= range.Min && p.Overall <= range.Max && band(p)) >= count;
            var feasible = odds.Count == 0 ? Holds(_ => true) : Holds(p => p.Overall < 85) && Holds(p => p.Overall >= 85);
            if (!feasible)
            {
                Assert.Throws<PackDrawException>(() => PackDraw.DrawCards(config.Packs[0], config, Rules, pool, run));
                continue;
            }

            var drawn = PackDraw.DrawCards(config.Packs[0], config, Rules, pool, random.Next());

            Assert.Equal(2 + count, drawn.Count);
            Assert.Equal(drawn.Count, drawn.Select(c => c.Player.GameId).Distinct().Count());
            Assert.All(drawn.Take(2), c => Assert.Equal(0, c.Type));
            Assert.All(drawn.Skip(2), c =>
            {
                Assert.Equal(type, c.Type);
                Assert.InRange(c.Player.Overall!.Value, range.Min, range.Max);
                Assert.Contains(c.Player.Team, Enumerable.Range(0, 32));
            });
        }
    }

    [Fact]
    public void A_typed_slot_with_odds_keeps_to_the_chosen_band_inside_the_range()
    {
        var config = Config(new PackCards(5, [new("high", 1)], 1));

        var drawn = PackDraw.DrawCards(config.Packs[0], config, Rules, Pool(), 3);

        Assert.All(drawn, c => Assert.InRange(c.Player.Overall!.Value, 85, 99));
    }

    [Fact]
    public void The_same_seed_gives_the_same_typed_cards_whatever_the_players_order()
    {
        var config = Config(new PackCards(4, [], 1));

        var one = PackDraw.DrawCards(config.Packs[0], config, Rules, Pool(), 7);

        Assert.Equal(Key(one), Key(PackDraw.DrawCards(config.Packs[0], config, Rules, Pool().AsEnumerable().Reverse(), 7)));
        Assert.NotEqual(Key(one), Key(PackDraw.DrawCards(config.Packs[0], config, Rules, Pool(), 8)));
    }

    [Fact]
    public void Draw_gives_the_players_of_the_typed_cards_too()
    {
        var config = Config(new PackCards(3, [], 2));

        var players = PackDraw.Draw(config.Packs[0], config, Rules, Pool(), 5);

        Assert.Equal(3, players.Count);
        Assert.All(players, p => Assert.InRange(p.Overall!.Value, 80, 84));
    }

    [Fact]
    public void A_type_range_that_holds_too_few_players_is_refused_whatever_the_seed()
    {
        var pool = Pool().Where(p => p.Overall is < 80 or > 84).Concat(Pool().Where(p => p.Overall is >= 80 and <= 84).Take(2)).ToList();
        var config = Config(new PackCards(3, [], 2));

        for (var seed = 0; seed < 10; seed++)
        {
            var refused = Assert.Throws<PackDrawException>(() => PackDraw.DrawCards(config.Packs[0], config, Rules, pool, seed));
            Assert.DoesNotContain("Madeup", refused.Message);
        }
    }

    [Fact]
    public void A_type_the_config_does_not_define_is_refused()
    {
        var config = Config(new PackCards(1, [], 9));

        Assert.Throws<PackDrawException>(() => PackDraw.DrawCards(config.Packs[0], config, Rules, Pool(), 1));
    }

    [Fact]
    public void A_pack_without_types_draws_what_it_drew_before_and_every_card_is_of_type_0()
    {
        var config = Config(new PackCards(5, [new("low", 3), new("high", 1)]));

        var cards = PackDraw.DrawCards(config.Packs[0], config, Rules, Pool(), 21);

        Assert.Equal(PackDraw.Draw(config.Packs[0], config, Rules, Pool(), 21).Select(p => p.GameId), cards.Select(c => c.Player.GameId));
        Assert.All(cards, c => Assert.Equal(0, c.Type));
    }

    [Fact]
    public void The_shipped_special_packs_can_be_filled_from_a_pool_of_the_roster_s_size()
    {
        var config = PackConfig.Default;
        foreach (var pack in config.Packs.Where(p => p.Id >= 21))
        {
            var drawn = PackDraw.DrawCards(pack, config, Rules, Pool(), 1);

            Assert.Equal(pack.CardCount, drawn.Count);
            foreach (var (group, cards) in Split(pack, drawn).Where(x => x.Group.TypeId is not null))
            {
                var type = config.FindType(group.TypeId!.Value)!;
                Assert.All(cards, c => Assert.Equal((type.Id, true), (c.Type, c.Player.Overall >= type.OverallMin && c.Player.Overall <= type.OverallMax)));
            }
        }
    }

    private static List<(int, int)> Key(IEnumerable<DrawnCard> cards) => cards.Select(c => (c.Player.GameId, c.Type)).ToList();

    private static IEnumerable<(PackCards Group, List<DrawnCard> Cards)> Split(PackDefinition pack, IReadOnlyList<DrawnCard> drawn)
    {
        var at = 0;
        foreach (var group in pack.Cards)
        {
            yield return (group, drawn.Skip(at).Take(group.Count).ToList());
            at += group.Count;
        }
    }

    private static PackConfig Config(params PackCards[] groups) => new(
        0,
        31,
        true,
        [new("low", 0, 10), new("high", 85, 30)],
        [new(1, "A pack", "Made up", "art", PackSection.Essentials, 100, groups)])
    {
        CardTypes = Types,
    };

    // 600 made-up players, overall 70 to 99.
    private static List<CatalogPlayer> Pool() => Enumerable.Range(0, 600).Select(i =>
    {
        var position = i % 6;
        var names = position == 5
            ? new[] { "skill_athletics", "skill_control", "skill_reflex" }
            : ["skill_skate", "skill_shoot", "skill_puck", "skill_physical", "skill_defense"];
        return new CatalogPlayer(
            1000 + i, i, "Testy", $"Madeup{i}", position, i % 32, 70 + (i / 6 % 30), true, names.ToDictionary(n => n, _ => 50));
    }).ToList();
}
