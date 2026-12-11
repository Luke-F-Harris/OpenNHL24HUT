using Hut.Core.Config;
using Hut.Core.Packs;

namespace Hut.Core.Tests.Config;

/// <summary>
/// Config section packs (T-125): the pack definitions with their prices, odds and quick-sell
/// values, all placeholders of our own.
/// </summary>
public class PackConfigTests
{
    private const string Bands =
        """ "rating_bands": [ { "name": "low", "overall_min": 0, "quick_sell": 5 }, { "name": "high", "overall_min": 80, "quick_sell": 40 } ] """;

    private static PackConfig Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Packs;

    private static string Shipped()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Hut.sln")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder!.FullName, "config", "hut.jsonc");
    }

    private static string Pack(string fields) => $$"""
        { "packs": { {{Bands}}, "definitions": [ { "id": 7, "name": "A pack", "description": "Made up",
          "art": "card_pack_0_0", "section": "special", "price": 90,
          "cards": [ { "count": 2, "odds": { "low": 3, "high": 1 } } ] {{fields}} } ] } }
        """;

    [Fact]
    public void The_shipped_file_holds_the_defaults_and_marks_them_as_placeholders_of_the_owners_decision()
    {
        var shipped = HutConfig.Load(Shipped()).Packs;

        Assert.Equal(Text(PackConfig.Default), Text(shipped));
        Assert.Equal(Text(PackConfig.Default), Text(Parse("{}")));
        var text = File.ReadAllText(Shipped());
        var start = text.IndexOf("// Packs", StringComparison.Ordinal);
        var section = text[start..text.IndexOf("\"packs\"", start, StringComparison.Ordinal)];
        Assert.Contains("placeholder", section);
        Assert.Contains("owner", section);
        Assert.Contains("2026-12-03", section);
        Assert.Contains("REQ-114", section);
    }

    [Fact]
    public void The_default_packs_are_for_coins_and_sell_back_for_less_than_they_cost_on_average()
    {
        var packs = PackConfig.Default;

        Assert.NotEmpty(packs.Packs);
        foreach (var pack in packs.Packs.Where(p => !p.RewardOnly))
        {
            // A group without odds (a type or a range) is valued at its best: a card at the top of its range.
            var best = pack.Cards.Sum(group => group.Odds.Count == 0
                ? group.Count * (double)packs.QuickSellValue(packs.FindType(group.TypeId ?? 0)!.OverallMax)
                : group.Count * group.Odds.Sum(o => (double)o.Weight * packs.Bands.Single(b => b.Name == o.Band).QuickSell)
                    / group.Odds.Sum(o => o.Weight));
            Assert.True(best < pack.Price, $"pack {pack.Id}");
        }
    }

    [Fact]
    public void A_definition_is_read_from_the_settings()
    {
        var config = Parse(Pack(""));

        Assert.Equal((0, 31, true), (config.FirstTeam, config.LastTeam, config.RequirePortrait));
        var pack = Assert.Single(config.Packs);
        Assert.Equal(
            (7, "A pack", "Made up", "card_pack_0_0", PackSection.Special, 90, 2),
            (pack.Id, pack.Name, pack.Description, pack.Art, pack.Section, pack.Price, pack.CardCount));
        Assert.Equal([new BandOdds("low", 3), new BandOdds("high", 1)], Assert.Single(pack.Cards).Odds);
        Assert.Same(pack, config.Find(7));
        Assert.Null(config.Find(8));
    }

    [Fact]
    public void The_card_pool_comes_from_the_settings()
    {
        var config = Parse("""{ "packs": { "card_pool": { "first_team": 3, "last_team": 4, "require_portrait": false } } }""");

        Assert.Equal((3, 4, false), (config.FirstTeam, config.LastTeam, config.RequirePortrait));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(79, 5)]
    [InlineData(80, 40)]
    [InlineData(99, 40)]
    public void The_quick_sell_value_is_that_of_the_highest_band_the_rating_reaches(int overall, int value) =>
        Assert.Equal(value, Parse(Pack("")).QuickSellValue(overall));

    [Theory]
    [InlineData("""{ "rating_bands": [] }""")]
    [InlineData("""{ "rating_bands": [ { "name": "a", "overall_min": 1, "quick_sell": 1 } ] }""")]
    [InlineData("""{ "rating_bands": [ { "name": "a", "overall_min": 0, "quick_sell": -1 } ] }""")]
    [InlineData("""{ "rating_bands": [ { "name": "a", "overall_min": 0, "quick_sell": 1 }, { "name": "a", "overall_min": 5, "quick_sell": 1 } ] }""")]
    [InlineData("""{ "rating_bands": [ { "name": "a", "overall_min": 0, "quick_sell": 1 }, { "name": "b", "overall_min": 0, "quick_sell": 1 } ] }""")]
    [InlineData("""{ "rating_bands": [ { "name": "a", "overall_min": 0, "quick_sell": 1 }, { "name": "b", "overall_min": 100, "quick_sell": 1 } ] }""")]
    [InlineData("""{ "rating_bands": [ { "name": "a", "overall_min": 0 } ] }""")]
    [InlineData("""{ "definitions": [] }""")]
    [InlineData("""{ "card_pool": { "first_team": 5, "last_team": 4 } }""")]
    public void A_wrong_setting_is_refused(string section) =>
        Assert.Throws<ConfigException>(() => Parse($$"""{ "packs": {{section}} }"""));

    [Theory]
    [InlineData(""", "id": 0 """)]
    [InlineData(""", "name": "" """)]
    [InlineData(""", "section": "points" """)]
    [InlineData(""", "section": "unopened" """)]
    [InlineData(""", "price": 0 """)]
    [InlineData(""", "price": -5 """)]
    [InlineData(""", "cards": [] """)]
    [InlineData(""", "cards": [ { "count": 0, "odds": { "low": 1 } } ] """)]
    [InlineData(""", "cards": [ { "count": 51, "odds": { "low": 1 } } ] """)]
    [InlineData(""", "cards": [ { "count": 1, "odds": {} } ] """)]
    [InlineData(""", "cards": [ { "count": 1, "odds": { "low": 0 } } ] """)]
    [InlineData(""", "cards": [ { "count": 1, "odds": { "low": -1, "high": 2 } } ] """)]
    [InlineData(""", "cards": [ { "count": 1, "odds": { "nowhere": 1 } } ] """)]
    // A later field of the same name takes the earlier one's place.
    public void A_wrong_pack_is_refused(string fields) =>
        Assert.Throws<ConfigException>(() => Parse(Pack(fields)));

    [Fact]
    public void Two_packs_with_one_number_are_refused()
    {
        const string One = """{ "id": 7, "name": "n", "description": "d", "art": "a", "section": "essentials", "price": 1, "cards": [ { "count": 1, "odds": { "low": 1 } } ] }""";

        Assert.Throws<ConfigException>(() => Parse($$"""{ "packs": { {{Bands}}, "definitions": [ {{One}}, {{One}} ] } }"""));
    }

    private const string Types =
        """ "card_types": [ { "id": 0, "name": "Base", "overall_min": 0, "overall_max": 99 }, { "id": 3, "name": "Gold Star", "overall_min": 80, "overall_max": 90 } ] """;

    [Fact]
    public void The_shipped_file_holds_about_ten_card_types_of_our_own_with_the_ordinary_card_as_type_0()
    {
        var types = HutConfig.Load(Shipped()).Packs.CardTypes;

        Assert.InRange(types.Count, 8, 12);
        Assert.Equal(0, types[0].Id);
        Assert.Equal(types.Count, types.Select(t => t.Id).Distinct().Count());
        Assert.All(types, t => Assert.InRange(t.Name.Length, 1, 24));
        Assert.Equal(PackConfig.DefaultCardTypes, types);
        Assert.Contains("PCTY", File.ReadAllText(Shipped()));
    }

    [Fact]
    public void The_shipped_special_packs_are_small_priced_and_name_defined_types()
    {
        var config = HutConfig.Load(Shipped()).Packs;

        var special = config.Packs.Where(p => p.Section == PackSection.Special && p.Cards.Any(g => g.TypeId is not null)).ToList();
        Assert.InRange(special.Count, 3, 5);
        Assert.All(special, p =>
        {
            Assert.InRange(p.Price, 1, 10000);
            Assert.All(p.Cards.Where(g => g.TypeId is not null), g => Assert.NotNull(config.FindType(g.TypeId!.Value)));
        });
    }

    [Fact]
    public void Card_types_and_typed_slots_are_read_from_the_settings()
    {
        var config = Parse($$"""
            { "packs": { {{Bands}}, {{Types}}, "definitions": [ { "id": 7, "name": "A pack", "description": "Made up",
              "art": "a", "section": "special", "price": 90, "cards": [ { "count": 1, "odds": { "low": 1 } },
              { "count": 2, "type": 3, "overall_min": 82 }, { "count": 1, "overall_max": 70 } ] } ] } }
            """);

        Assert.Equal([new CardType(0, "Base", 0, 99), new CardType(3, "Gold Star", 80, 90)], config.CardTypes);
        var groups = config.Packs[0].Cards;
        Assert.Equal((null, null, null), (groups[0].TypeId, groups[0].OverallMin, groups[0].OverallMax));
        Assert.Equal((2, 0, 3, 82, (int?)null), (groups[1].Count, groups[1].Odds.Count, groups[1].TypeId, groups[1].OverallMin, groups[1].OverallMax));
        Assert.Equal((1, 0, (int?)null, (int?)null, 70), (groups[2].Count, groups[2].Odds.Count, groups[2].TypeId, groups[2].OverallMin, groups[2].OverallMax));
        Assert.Equal(0, config.FindType(0)!.Id);
        Assert.Null(config.FindType(4));
    }

    [Theory]
    [InlineData(""" "card_types": [ { "id": 3, "name": "No base", "overall_min": 0, "overall_max": 99 } ] """)]
    [InlineData(""" "card_types": [ { "id": 0, "name": "A", "overall_min": 0, "overall_max": 99 }, { "id": 0, "name": "B", "overall_min": 0, "overall_max": 99 } ] """)]
    [InlineData(""" "card_types": [ { "id": 0, "name": "A", "overall_min": 50, "overall_max": 40 } ] """)]
    [InlineData(""" "card_types": [ { "id": 0, "name": "A", "overall_min": 0, "overall_max": 100 } ] """)]
    [InlineData(""" "card_types": [ { "id": 256, "name": "A", "overall_min": 0, "overall_max": 99 } ] """)]
    [InlineData(""" "card_types": [ { "id": 0, "name": "", "overall_min": 0, "overall_max": 99 } ] """)]
    [InlineData(""" "card_types": [ { "id": 0, "name": "A name that is far too long to send", "overall_min": 0, "overall_max": 99 } ] """)]
    [InlineData(""" "card_types": [ { "id": 0, "name": "A" } ] """)]
    [InlineData(""" "card_types": [] """)]
    public void Wrong_card_types_are_refused(string types) =>
        Assert.Throws<ConfigException>(() => Parse($$"""{ "packs": { {{types}} } }"""));

    [Theory]
    [InlineData(""", "cards": [ { "count": 1, "type": 99 } ] """)]
    [InlineData(""", "cards": [ { "count": 1, "type": 256 } ] """)]
    [InlineData(""", "cards": [ { "count": 1 } ] """)]
    [InlineData(""", "cards": [ { "count": 1, "odds": { "low": 1 }, "overall_min": 90, "overall_max": 80 } ] """)]
    [InlineData(""", "cards": [ { "count": 1, "overall_max": 100 } ] """)]
    public void A_wrong_typed_slot_is_refused(string fields) =>
        Assert.Throws<ConfigException>(() => Parse(Pack(fields)));

    [Fact]
    public void A_pick_one_reward_pack_is_read_with_no_price()
    {
        var pack = Assert.Single(Parse("""
            { "packs": { "definitions": [ { "id": 7, "name": "A pick", "description": "Made up",
              "art": "card_pack_0_0", "section": "special", "reward_only": true, "choice": { "picks": 1 },
              "cards": [ { "count": 3, "odds": { "bronze": 1 } } ] } ] } }
            """).Packs);

        Assert.Equal((0, true, 1), (pack.Price, pack.RewardOnly, pack.Choice!.Picks));
    }

    [Fact]
    public void The_shipped_pick_pack_offers_three_cards_keeps_one_and_is_not_for_sale()
    {
        var pack = HutConfig.Load(Shipped()).Packs.Find(31)!;

        Assert.Equal((3, 1, true, 0), (pack.CardCount, pack.Choice!.Picks, pack.RewardOnly, pack.Price));
    }

    [Theory]
    [InlineData(""", "choice": { "picks": 0 } """)]
    [InlineData(""", "choice": { "picks": 2 } """)]
    [InlineData(""", "choice": {} """)]
    [InlineData(""", "reward_only": 1 """)]
    public void A_wrong_choice_or_reward_flag_is_refused(string fields) =>
        Assert.Throws<ConfigException>(() => Parse(Pack(fields)));

    private static string Text(PackConfig config) => System.Text.Json.JsonSerializer.Serialize(config);
}
