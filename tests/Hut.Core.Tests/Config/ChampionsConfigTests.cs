using Hut.Core.Champions;
using Hut.Core.Config;

namespace Hut.Core.Tests.Config;

/// <summary>Config section champions (T-176, ADR-0012).</summary>
public class ChampionsConfigTests
{
    private static ChampionsConfig Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Champions;

    private static string Shipped()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Hut.sln")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder!.FullName, "config", "hut.jsonc");
    }

    // A record compares its lists by reference, so the rules are compared as text.
    private static string Text(ChampionsConfig c) =>
        $"{string.Join(',', c.QualifyModes)} {c.QualifyWins} {c.RunMatches} {c.OpponentBonus} {c.WinStep} "
        + $"{c.CpuDifficulty} {c.Match} rewards "
        + string.Join(',', c.Rewards.Select(r => $"{r.Coins}+{string.Join('+', r.Packs)}"));

    [Fact]
    public void Without_the_section_the_rules_are_those_of_the_decision_record()
    {
        var rules = Parse("{}");

        Assert.Equal([72], rules.QualifyModes);
        Assert.Equal((3, 5, 1.5, 0.5, 3), (rules.QualifyWins, rules.RunMatches, rules.OpponentBonus, rules.WinStep, rules.CpuDifficulty));
        Assert.Equal(RivalsConfig.Default.Match, rules.Match);
        Assert.Equal(
            "500+,750+11,1000+11,2000+12,4000+13,6000+13+31",
            string.Join(',', rules.Rewards.Select(r => $"{r.Coins}+{string.Join('+', r.Packs)}")));
    }

    [Fact]
    public void The_shipped_file_holds_the_defaults()
    {
        var shipped = HutConfig.Load(Shipped());

        Assert.Equal(Text(ChampionsConfig.Default), Text(shipped.Champions));
        Assert.Contains("\"champions\"", File.ReadAllText(Shipped()), StringComparison.Ordinal);
        Assert.Contains("ADR-0012", File.ReadAllText(Shipped()), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_value_comes_from_the_settings()
    {
        var rules = Parse("""
            { "champions": {
                "qualify_modes": [5, 6], "qualify_wins": 2, "run_matches": 1,
                "rewards": [ { "coins": 1 }, { "coins": 2, "packs": [11, 11] } ],
                "opponent_bonus": 4, "win_step": 0.25, "cpu_difficulty": 1,
                "match": { "skill_level": 1, "period_length": 9, "period_count": 1, "lineup_size": 3,
                           "game_type": 1, "gameplay_style": 1, "icing": 1, "offsides": 2, "penalties": 4 } } }
            """);

        Assert.Equal(
            Text(new ChampionsConfig(
                [5, 6], 2, 1, [new(1, []), new(2, [11, 11])], 4, 0.25, 1, new(1, 9, 1, 3, 1, 1, 1, 2, 4))),
            Text(rules));
    }

    [Theory]
    [InlineData("""{ "qualify_modes": [] }""", "qualify_modes")]
    [InlineData("""{ "qualify_wins": 0 }""", "qualify_wins")]
    [InlineData("""{ "run_matches": 0 }""", "run_matches")]
    [InlineData("""{ "run_matches": 6 }""", "rewards")]
    [InlineData("""{ "rewards": [ { "coins": 1 } ] }""", "rewards")]
    [InlineData("""{ "run_matches": 1, "rewards": [ { "coins": -1 }, {} ] }""", "coins")]
    [InlineData("""{ "run_matches": 1, "rewards": [ {}, { "packs": [999] } ] }""", "999")]
    [InlineData("""{ "opponent_bonus": -1 }""", "opponent_bonus")]
    [InlineData("""{ "win_step": 100 }""", "win_step")]
    [InlineData("""{ "cpu_difficulty": 5 }""", "cpu_difficulty")]
    [InlineData("""{ "match": { "penalties": 256 } }""", "match.penalties")]
    public void A_value_that_cannot_be_used_is_refused(string section, string named)
    {
        var error = Assert.Throws<ConfigException>(() => Parse($$"""{ "champions": {{section}} }"""));

        Assert.Contains("champions", error.Message, StringComparison.Ordinal);
        Assert.Contains(named, error.Message, StringComparison.Ordinal);
    }
}
