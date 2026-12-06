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
        foreach (var pack in packs.Packs)
        {
            var best = pack.Cards.Sum(group =>
                group.Count * group.Odds.Sum(o => (double)o.Weight * packs.Bands.Single(b => b.Name == o.Band).QuickSell)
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

    private static string Text(PackConfig config) => System.Text.Json.JsonSerializer.Serialize(config);
}
