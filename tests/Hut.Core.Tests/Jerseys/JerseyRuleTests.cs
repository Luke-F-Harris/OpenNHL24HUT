using Hut.Core.Config;
using Hut.Core.Jerseys;

namespace Hut.Core.Tests.Jerseys;

/// <summary>The jersey rule and its two settings (T-137, R-043). Every jersey here is made up.</summary>
public sealed class JerseyRuleTests
{
    // Team 3: two default pairs and jerseys that are not default. Team 4: only a default dark one.
    // Team 9: a pair, the fallback.
    private static readonly StockJersey[] Stock =
    [
        new(3, 0, false, false), new(3, 1, false, true), new(3, 17, true, false), new(3, 9, true, false),
        new(3, 18, true, true), new(3, 10, true, true),
        new(4, 5, true, false), new(4, 6, false, true),
        new(9, 2, true, false), new(9, 3, true, true),
    ];

    [Fact]
    public void Home_is_the_default_dark_and_away_the_default_light_jersey_with_the_lowest_number() =>
        Assert.Equal(new SquadJerseys(3, 9, 3, 10), JerseyRule.For(3, Stock, 9));

    [Theory]
    [InlineData(4)]
    [InlineData(777)]
    public void A_team_without_both_wears_the_fallback_teams(int team) =>
        Assert.Equal(new SquadJerseys(9, 2, 9, 3), JerseyRule.For(team, Stock, 9));

    [Fact]
    public void Without_any_usable_team_jerseys_0_and_1_of_team_0_are_used() =>
        Assert.Equal(new SquadJerseys(0, 0, 0, 1), JerseyRule.For(4, Stock, 4));

    [Fact]
    public void No_sides_home_jersey_is_any_sides_away_jersey()
    {
        int[] teams = [3, 4, 9, 777];
        foreach (var home in teams)
        {
            foreach (var away in teams)
            {
                var one = JerseyRule.For(home, Stock, 9);
                var other = JerseyRule.For(away, Stock, 9);
                Assert.NotEqual((one.HomeTeam, one.HomeJersey), (other.AwayTeam, other.AwayJersey));
            }
        }
    }

    [Fact]
    public void The_teams_come_from_the_settings()
    {
        var config = HutConfig.Parse(
            """{ "blaze": { "card_house": { "jerseys": { "club_team": 4, "fallback_team": 9 } } } }""",
            Path.GetTempPath());

        Assert.Equal(new JerseyConfig(4, 9), config.Blaze.Jerseys);
    }

    [Fact]
    public void The_shipped_settings_are_the_defaults()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Hut.sln")))
        {
            folder = folder.Parent;
        }

        var config = HutConfig.Load(Path.Combine(folder!.FullName, "config", "hut.jsonc"));

        Assert.Equal(JerseyConfig.Default, config.Blaze.Jerseys);
    }

    [Theory]
    [InlineData("club_team", -1)]
    [InlineData("fallback_team", 70000)]
    public void A_number_that_is_no_team_number_is_refused(string key, int value) =>
        Assert.Throws<ConfigException>(() => HutConfig.Parse(
            $$"""{ "blaze": { "card_house": { "jerseys": { "{{key}}": {{value}} } } } }""", Path.GetTempPath()));
}
