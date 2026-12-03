using Hut.Core.Config;

namespace Hut.Core.Tests.Config;

/// <summary>The settings of the hub replies (T-101, R-034).</summary>
public sealed class HubConfigTests
{
    [Fact]
    public void Left_out_the_table_has_160_numbers_all_zero_but_number_144() =>
        AssertShipped(Parse("{}"));

    [Fact]
    public void An_empty_hub_section_keeps_the_defaults() =>
        AssertShipped(Parse(Hub("")));

    [Fact]
    public void The_hub_settings_are_read()
    {
        var table = string.Join(", ", Enumerable.Range(0, 145));
        var hub = Parse(Hub($$"""
            "config_numbers": [{{table}}], "daily_reward_seconds_left": 5, "daily_reward_days": [1, 65535],
            "favorite_team": 1, "hut_rush_season": 2, "rivals_season": 3, "squad_battles_season": 65535
            """));

        Assert.Equal(Enumerable.Range(0, 145).Select(i => (long)i), hub.ConfigNumbers);
        Assert.Equal(5, hub.DailyRewardSecondsLeft);
        Assert.Equal([1, 65535], hub.DailyRewardDays);
        Assert.Equal((1, 2, 3, 65535), (hub.FavoriteTeam, hub.HutRushSeason, hub.RivalsSeason, hub.SquadBattlesSeason));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(144)]
    public void A_table_too_short_to_hold_number_144_is_refused(int count)
    {
        var table = string.Join(", ", Enumerable.Repeat(0, count));

        var error = Assert.Throws<ConfigException>(() => Parse(Hub($"\"config_numbers\": [{table}]")));

        Assert.Contains("145", error.Message);
    }

    [Theory]
    [InlineData("\"config_numbers\": 5")]
    [InlineData("\"daily_reward_seconds_left\": 0")]
    [InlineData("\"daily_reward_seconds_left\": -1")]
    [InlineData("\"daily_reward_days\": []")]
    [InlineData("\"daily_reward_days\": [65536]")]
    [InlineData("\"daily_reward_days\": [-1]")]
    [InlineData("\"daily_reward_days\": [\"1\"]")]
    [InlineData("\"favorite_team\": -1")]
    [InlineData("\"rivals_season\": 65536")]
    public void A_value_that_does_not_fit_its_field_is_refused(string setting) =>
        Assert.Throws<ConfigException>(() => Parse(Hub(setting)));

    [Fact]
    public void The_project_file_holds_the_shipped_table_with_a_comment_citing_R034()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");
        var lines = File.ReadAllLines(path).Select(l => l.Trim()).ToList();
        foreach (var key in new[] { "config_numbers", "daily_reward_seconds_left", "daily_reward_days", "favorite_team" })
        {
            var at = lines.FindIndex(l => l.StartsWith($"\"{key}\"", StringComparison.Ordinal));
            Assert.True(at > 0, $"{key} is not in the file.");
            var comment = lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal)).ToList();
            Assert.Contains(comment, l => l.Contains("R-034", StringComparison.Ordinal));
            Assert.Contains(comment, l => l.Contains("laceholder", StringComparison.Ordinal));
        }

        AssertShipped(HutConfig.Load(path).Blaze.Hub);
    }

    [Fact]
    public void The_hub_loading_settings_default_to_a_disabled_auction_house_and_error_1()
    {
        var hub = Parse("{}");

        Assert.True(hub.AuctionHouseDisabled);
        Assert.Equal(1, hub.SeasonConfigErrorCode);
    }

    [Fact]
    public void The_hub_loading_settings_are_read()
    {
        var hub = Parse(Hub("\"auction_house_disabled\": false, \"season_config_error_code\": 25"));

        Assert.False(hub.AuctionHouseDisabled);
        Assert.Equal(25, hub.SeasonConfigErrorCode);
    }

    [Theory]
    [InlineData("\"auction_house_disabled\": 1")]
    [InlineData("\"season_config_error_code\": 0")]
    [InlineData("\"season_config_error_code\": \"1\"")]
    public void A_hub_loading_value_that_does_not_fit_is_refused(string setting) =>
        Assert.Throws<ConfigException>(() => Parse(Hub(setting)));

    [Fact]
    public void The_project_file_holds_the_hub_loading_placeholders_with_a_comment_citing_R035()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");
        var lines = File.ReadAllLines(path).Select(l => l.Trim()).ToList();
        foreach (var key in new[] { "auction_house_disabled", "season_config_error_code" })
        {
            var at = lines.FindIndex(l => l.StartsWith($"\"{key}\"", StringComparison.Ordinal));
            Assert.True(at > 0, $"{key} is not in the file.");
            var comment = lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal)).ToList();
            Assert.Contains(comment, l => l.Contains("R-035", StringComparison.Ordinal));
            Assert.Contains(comment, l => l.Contains("laceholder", StringComparison.Ordinal));
        }

        var hub = HutConfig.Load(path).Blaze.Hub;
        Assert.True(hub.AuctionHouseDisabled);
        Assert.Equal(1, hub.SeasonConfigErrorCode);
    }

    [Fact]
    public void The_entry_settings_default_to_opening_the_saved_club_on_day_1()
    {
        var entry = HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Entry;

        Assert.True(entry.OpenSavedClub);
        Assert.Equal(1, entry.ConsecutiveDays);
    }

    [Fact]
    public void The_entry_settings_are_read()
    {
        var entry = HutConfig.Parse(
            """{ "blaze": { "card_house": { "open_saved_club": false, "entry_consecutive_days": 65535 } } }""",
            Path.GetTempPath()).Blaze.Entry;

        Assert.False(entry.OpenSavedClub);
        Assert.Equal(65535, entry.ConsecutiveDays);
    }

    [Theory]
    [InlineData("\"open_saved_club\": 1")]
    [InlineData("\"open_saved_club\": \"false\"")]
    [InlineData("\"entry_consecutive_days\": -1")]
    [InlineData("\"entry_consecutive_days\": 65536")]
    public void An_entry_value_that_does_not_fit_is_refused(string setting) =>
        Assert.Throws<ConfigException>(() => HutConfig.Parse(
            $$"""{ "blaze": { "card_house": { {{setting}} } } }""", Path.GetTempPath()));

    [Fact]
    public void The_project_file_holds_the_entry_placeholders_with_a_comment_citing_R034()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");
        var lines = File.ReadAllLines(path).Select(l => l.Trim()).ToList();
        foreach (var key in new[] { "open_saved_club", "entry_consecutive_days" })
        {
            var at = lines.FindIndex(l => l.StartsWith($"\"{key}\"", StringComparison.Ordinal));
            Assert.True(at > 0, $"{key} is not in the file.");
            var comment = lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal)).ToList();
            Assert.Contains(comment, l => l.Contains("R-034", StringComparison.Ordinal));
            Assert.Contains(comment, l => l.Contains("laceholder", StringComparison.Ordinal));
        }

        var entry = HutConfig.Load(path).Blaze.Entry;
        Assert.True(entry.OpenSavedClub);
        Assert.Equal(1, entry.ConsecutiveDays);
    }

    private static void AssertShipped(HubConfig hub)
    {
        Assert.Equal(160, hub.ConfigNumbers.Count);
        Assert.Equal(86400, hub.ConfigNumbers[144]);
        Assert.Equal(86400, hub.ConfigNumbers.Sum());
        Assert.Equal(86400, hub.DailyRewardSecondsLeft);
        Assert.Equal([0, 0, 0, 0, 0, 0, 0], hub.DailyRewardDays);
        Assert.Equal((0, 0, 0, 0), (hub.FavoriteTeam, hub.HutRushSeason, hub.RivalsSeason, hub.SquadBattlesSeason));
    }

    private static HubConfig Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Blaze.Hub;

    private static string Hub(string settings) =>
        $$"""{ "blaze": { "card_house": { "hub": { {{settings}} } } } }""";
}
