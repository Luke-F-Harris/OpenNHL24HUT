using Hut.Core.Config;
using Hut.Core.Matches;

namespace Hut.Core.Tests.Config;

/// <summary>Config section matches (T-119): the kind of each mode and the reward table.</summary>
public class MatchConfigTests
{
    private static MatchConfig Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Matches;

    private static string Shipped()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Hut.sln")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder!.FullName, "config", "hut.jsonc");
    }

    [Fact]
    public void Without_the_section_squad_battles_is_unranked_rivals_ranked_and_each_outcome_has_a_placeholder_reward()
    {
        var matches = Parse("{}");

        Assert.Equal([(51, true), (72, false), (73, true)], matches.RankedByMode.OrderBy(m => m.Key).Select(m => (m.Key, m.Value)));
        Assert.Equal(new MatchRewards(600, 400, 300), matches.Rewards);
        Assert.Equal(1, matches.RefusalErrorCode);
        Assert.Equal((3480, 120), (matches.RivalsFinishedAfterSeconds, matches.RivalsRemovalAfterSeconds));
    }

    [Fact]
    public void The_shipped_file_holds_the_defaults_and_cites_the_owners_decision()
    {
        var matches = HutConfig.Load(Shipped()).Matches;

        Assert.Equal(MatchConfig.Default.RankedByMode.ToList(), matches.RankedByMode.ToList());
        Assert.Equal(MatchConfig.Default.Rewards, matches.Rewards);
        Assert.Equal((3480, 120), (matches.RivalsFinishedAfterSeconds, matches.RivalsRemovalAfterSeconds));
        var text = File.ReadAllText(Shipped());
        var section = text[text.IndexOf("\"matches\"", StringComparison.Ordinal)..text.IndexOf("\"72\"", StringComparison.Ordinal)];
        Assert.Contains("owner", section);
        Assert.Contains("2026-12-04", section);
        Assert.Contains("ADR-0011", section);
    }

    [Fact]
    public void The_kinds_and_rewards_come_from_the_settings()
    {
        var matches = Parse("""
            { "matches": {
                "mode_kinds": { "72": "ranked", "5": "unranked" },
                "rewards": { "win": 7, "overtime_loss": 0, "loss": 3 },
                "refusal_error_code": 9, "rivals_finished_after_seconds": 100, "rivals_removal_after_seconds": 7 } }
            """);

        Assert.Equal([(5, false), (72, true)], matches.RankedByMode.OrderBy(m => m.Key).Select(m => (m.Key, m.Value)));
        Assert.Equal(new MatchRewards(7, 0, 3), matches.Rewards);
        Assert.Equal(9, matches.RefusalErrorCode);
        Assert.Equal((100, 7), (matches.RivalsFinishedAfterSeconds, matches.RivalsRemovalAfterSeconds));
    }

    [Theory]
    [InlineData("""{ "mode_kinds": { "72": "maybe" } }""")]
    [InlineData("""{ "mode_kinds": { "72": 1 } }""")]
    [InlineData("""{ "mode_kinds": { "squad": "ranked" } }""")]
    [InlineData("""{ "mode_kinds": [] }""")]
    [InlineData("""{ "rewards": { "win": -1 } }""")]
    [InlineData("""{ "rewards": { "loss": 1000001 } }""")]
    [InlineData("""{ "rewards": { "overtime_loss": "many" } }""")]
    [InlineData("""{ "refusal_error_code": 0 }""")]
    [InlineData("""{ "rivals_finished_after_seconds": -1 }""")]
    [InlineData("""{ "rivals_removal_after_seconds": 3601 }""")]
    public void A_wrong_setting_is_refused(string section) =>
        Assert.Throws<ConfigException>(() => Parse($$"""{ "matches": {{section}} }"""));
}
