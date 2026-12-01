using Hut.Core.Config;
using Hut.Core.Starter;

namespace Hut.Core.Tests.Starter;

public sealed class StarterClubConfigTests
{
    private static readonly string Base = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "hut-base"));

    private static StarterSquadConfig Parse(string json) => HutConfig.Parse(json, Base).StarterClub;

    private static string FindRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "config", "hut.jsonc")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("repository not found");
    }

    [Fact]
    public void Without_the_section_the_defaults_apply()
    {
        Assert.Equal(StarterSquadConfig.Default, Parse("{}"));
    }

    [Fact]
    public void The_shipped_file_holds_the_defaults()
    {
        var shipped = HutConfig.Load(Path.Combine(FindRepository(), "config", "hut.jsonc")).StarterClub;

        Assert.Equal(1, shipped.Seed);
        Assert.Equal(0, shipped.FirstTeam);
        Assert.Equal(31, shipped.LastTeam);
        Assert.True(shipped.RequirePortrait);
        Assert.Equal(70, shipped.OverallMin);
        Assert.Equal(79, shipped.OverallMax);
        AssertSame(StarterSquadConfig.Default.SkaterRatings, shipped.SkaterRatings);
        AssertSame(StarterSquadConfig.Default.GoalieRatings, shipped.GoalieRatings);
    }

    private static void AssertSame(RatingFormula expected, RatingFormula actual)
    {
        Assert.Equal(5, actual.Ratings.Count);
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(expected.Ratings[i], actual.Ratings[i]);
        }
    }

    [Fact]
    public void Values_in_the_file_replace_the_defaults()
    {
        var config = Parse("""
            { "starter_club": {
                "seed": 42, "first_team": 2, "last_team": 9, "require_portrait": false,
                "overall_min": 60, "overall_max": 70,
                "skater_ratings": {
                  "skating": { "a": 1, "b": 3 }, "shooting": { "a": 1 }, "hands": { "a": 1 },
                  "checking": { "a": 1 }, "defense": { "a": 0.5 } } } }
            """);

        Assert.Equal(42, config.Seed);
        Assert.Equal((2, 9), (config.FirstTeam, config.LastTeam));
        Assert.False(config.RequirePortrait);
        Assert.Equal((60, 70), (config.OverallMin, config.OverallMax));
        Assert.Equal([new AttributeWeight("a", 1), new AttributeWeight("b", 3)], config.SkaterRatings.Ratings[0]);
        Assert.Equal(0.5, config.SkaterRatings.Ratings[4][0].Weight);
        Assert.Equal(StarterSquadConfig.Default.GoalieRatings, config.GoalieRatings);
    }

    [Theory]
    [InlineData("""{ "starter_club": 1 }""")]
    [InlineData("""{ "starter_club": { "seed": "x" } }""")]
    [InlineData("""{ "starter_club": { "require_portrait": 1 } }""")]
    [InlineData("""{ "starter_club": { "first_team": 5, "last_team": 4 } }""")]
    [InlineData("""{ "starter_club": { "overall_min": 80, "overall_max": 70 } }""")]
    [InlineData("""{ "starter_club": { "overall_min": -1 } }""")]
    [InlineData("""{ "starter_club": { "overall_max": 100 } }""")]
    [InlineData("""{ "starter_club": { "skater_ratings": 1 } }""")]
    [InlineData("""{ "starter_club": { "skater_ratings": { "skating": { "a": 1 } } } }""")]
    [InlineData("""{ "starter_club": { "skater_ratings": { "speed": { "a": 1 }, "skating": { "a": 1 }, "shooting": { "a": 1 }, "hands": { "a": 1 }, "checking": { "a": 1 }, "defense": { "a": 1 } } } }""")]
    [InlineData("""{ "starter_club": { "goalie_ratings": { "skating": {}, "shooting": { "a": 1 }, "hands": { "a": 1 }, "checking": { "a": 1 }, "defense": { "a": 1 } } } }""")]
    [InlineData("""{ "starter_club": { "goalie_ratings": { "skating": { "a": 0 }, "shooting": { "a": 1 }, "hands": { "a": 1 }, "checking": { "a": 1 }, "defense": { "a": 1 } } } }""")]
    [InlineData("""{ "starter_club": { "goalie_ratings": { "skating": { "a": "1" }, "shooting": { "a": 1 }, "hands": { "a": 1 }, "checking": { "a": 1 }, "defense": { "a": 1 } } } }""")]
    public void A_wrong_setting_is_refused(string json)
    {
        Assert.Throws<ConfigException>(() => HutConfig.Parse(json, Base));
    }
}
