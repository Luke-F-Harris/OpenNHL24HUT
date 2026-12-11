using Hut.Core.Config;
using Hut.Core.Rivals;

namespace Hut.Core.Tests.Config;

/// <summary>Config section rivals (T-152, ADR-0006): the ladder rules and the required comment.</summary>
public class LadderConfigTests
{
    private static LadderConfig Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Ladder;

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
    private static string Text(LadderConfig c) =>
        $"{c.GameMode} {c.PeriodMatches} {c.WinPoints} {c.OvertimeLossPoints} {c.LossPoints} "
        + $"{c.PromotionFraction:R} {c.RelegationFraction:R} {c.UpperTierFraction:R} {c.StreakStep} {c.StreakCap} "
        + $"bonus {string.Join(',', c.DivisionBonus)} rewards "
        + string.Join(';', c.Rewards.Select(d => string.Join(',', d.Select(r => $"{r.Coins}+{string.Join('+', r.Packs)}"))));

    [Fact]
    public void Without_the_section_the_rules_are_those_of_the_decision_record()
    {
        var rules = Parse("{}");

        Assert.Equal((73, 10, 3, 1, 0), (rules.GameMode, rules.PeriodMatches, rules.WinPoints, rules.OvertimeLossPoints, rules.LossPoints));
        Assert.Equal((30, 8, 20, 15), (rules.PeriodMaximum, rules.RelegationPoints, rules.PromotionPoints, rules.UpperTierPoints));
        Assert.Equal([2.5, 2.0, 1.5, 1.0, 0.5, 0.0], rules.DivisionBonus);
        Assert.Equal((0.4, 5), (rules.StreakStep, rules.StreakCap));
        Assert.Equal(6, rules.Rewards.Count);
        Assert.All(rules.Rewards, division => Assert.Equal(4, division.Count));
    }

    [Fact]
    public void The_shipped_file_holds_the_defaults()
    {
        var shipped = HutConfig.Load(Shipped()).Ladder;

        Assert.Equal(Text(LadderConfig.Default), Text(shipped));
        Assert.Equal(LadderConfig.Default.CpuDifficulty, shipped.CpuDifficulty);
    }

    [Fact]
    public void The_period_length_carries_the_comment_the_decision_record_requires()
    {
        var lines = File.ReadAllLines(Shipped()).Select(line => line.Trim()).ToList();
        var at = lines.FindIndex(line => line.StartsWith("\"period_matches\"", StringComparison.Ordinal));

        Assert.Equal(
            [
                "// Matches per Rivals period. Decision record: docs/requirements.md section 2.1",
                "// and docs/decisions/ADR-0006-local-rivals-ladder.md. Promotion and relegation",
                "// thresholds below are fractions of the period maximum, so they follow this value.",
                "\"period_matches\": 10,",
            ],
            lines.GetRange(at - 3, 4));
    }

    [Fact]
    public void Every_value_comes_from_the_settings()
    {
        var rewards = string.Join(',', Enumerable.Range(1, 6).Select(d =>
            $$"""
            "{{d}}": [ { "coins": {{d}} }, { "coins": 2 }, { "packs": [11, 11] }, { "coins": 4, "packs": [] } ]
            """));
        var rules = Parse($$"""
            { "rivals": {
                "game_mode": 5, "period_matches": 4,
                "points": { "win": 2, "overtime_loss": 1, "loss": 0 },
                "promotion_from": 0.75, "relegation_up_to": 0.25, "upper_reward_tier_from": 0.5,
                "rewards": { {{rewards}} },
                "opponent_bonus": {
                    "division": { "1": 6, "2": 5, "3": 4, "4": 3, "5": 2, "6": 1 },
                    "streak_step": 1.5, "streak_cap": 2 } } }
            """);

        Assert.Equal(
            "5 4 2 1 0 0.75 0.25 0.5 1.5 2 bonus 6,5,4,3,2,1 rewards "
            + string.Join(';', Enumerable.Range(1, 6).Select(d => $"{d}+,2+,0+11+11,4+")),
            Text(rules));
    }

    [Theory]
    [InlineData("""{ "period_matches": 0 }""")]
    [InlineData("""{ "period_matches": 1001 }""")]
    [InlineData("""{ "period_matches": "ten" }""")]
    [InlineData("""{ "game_mode": -1 }""")]
    [InlineData("""{ "points": { "win": 0 } }""")]
    [InlineData("""{ "points": { "loss": -1 } }""")]
    [InlineData("""{ "promotion_from": 1.5 }""")]
    [InlineData("""{ "relegation_up_to": -0.1 }""")]
    [InlineData("""{ "relegation_up_to": 0.7 }""")]
    [InlineData("""{ "upper_reward_tier_from": 0.1 }""")]
    [InlineData("""{ "upper_reward_tier_from": 0.9 }""")]
    [InlineData("""{ "rewards": { "6": [] } }""")]
    [InlineData("""{ "opponent_bonus": { "division": { "6": 1 } } }""")]
    [InlineData("""{ "opponent_bonus": { "streak_step": -1 } }""")]
    [InlineData("""{ "opponent_bonus": { "streak_cap": -1 } }""")]
    public void A_wrong_setting_is_refused(string section) =>
        Assert.Throws<ConfigException>(() => Parse($$"""{ "rivals": {{section}} }"""));

    [Theory]
    [InlineData("""{ "coins": -1 }""")]
    [InlineData("""{ "packs": [999] }""")]
    public void A_reward_must_not_be_negative_or_name_a_pack_the_store_does_not_know(string reward)
    {
        var rewards = string.Join(',', Enumerable.Range(1, 6).Select(d => $$"""
            "{{d}}": [ {{reward}}, {}, {}, {} ]
            """));

        Assert.Throws<ConfigException>(() => Parse($$"""{ "rivals": { "rewards": { {{rewards}} } } }"""));
    }

    [Fact]
    public void Default_rewards_leave_out_packs_that_the_settings_no_longer_define()
    {
        var rules = Parse("""
            { "packs": { "definitions": [ { "id": 99, "name": "Only", "description": "d", "art": "a",
                "section": "essentials", "price": 1, "cards": [ { "count": 1, "odds": { "gold": 1 } } ] } ] } }
            """);

        Assert.All(rules.Rewards.SelectMany(d => d), reward => Assert.Empty(reward.Packs));
    }

    [Fact]
    public void The_shipped_reward_table_follows_R057()
    {
        var shipped = HutConfig.Load(Shipped());
        var rules = shipped.Ladder;

        Assert.Equal(10, rules.PeriodMatches);
        Assert.Equal(6, rules.Rewards.Count);
        Assert.All(rules.Rewards, division => Assert.Equal(4, division.Count));
        Assert.All(
            rules.Rewards.SelectMany(d => d),
            reward => Assert.All(reward.Packs, id => Assert.NotNull(shipped.Packs.Find(id))));
        var top = rules.Reward(1, 4);
        Assert.Equal(8000, top.Coins);
        Assert.Equal([13, 13, 31], top.Packs);
        Assert.Equal(13, shipped.Packs.Find(13)!.Id);
        Assert.Contains("Gold", shipped.Packs.Find(13)!.Name);
        Assert.All(rules.Rewards.SelectMany(d => d), reward => Assert.NotEmpty(reward.Packs));
    }
}
