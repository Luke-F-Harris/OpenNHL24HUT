using Hut.Core.Config;

namespace Hut.Core.Tests.Config;

/// <summary>The settings of the two mode screens (T-112, R-036).</summary>
public sealed class ModeScreenConfigTests
{
    [Fact]
    public void Left_out_the_shipped_placeholders_are_used() => AssertShipped(Parse("{}"));

    [Fact]
    public void Empty_sections_keep_the_defaults() =>
        AssertShipped(Parse("""{ "blaze": { "card_house": { "squad_battles": {}, "rivals": { "match": {}, "current_tier": {} } } } }"""));

    [Theory]
    // R-036 section 8: without a rank the game crashes.
    [InlineData("\"tiers\": []")]
    [InlineData("\"tiers\": 5")]
    [InlineData("\"tiers\": [ {} ]")]
    [InlineData("\"tiers\": [ { \"name\": \"\" } ]")]
    [InlineData("\"tiers\": [ { \"name\": \"A\", \"battle_points\": -1 } ]")]
    [InlineData("\"tier\": 0")]
    [InlineData("\"tier\": 6")]
    [InlineData("\"season_id\": 0")]
    [InlineData("\"season_id\": 65536")]
    // The dates must lie ahead.
    [InlineData("\"season_ends_in_seconds\": 0")]
    [InlineData("\"season_ends_in_seconds\": -5")]
    [InlineData("\"season_ends_in_seconds\": 315360001")]
    [InlineData("\"season_ends_in_seconds\": 100, \"next_season_starts_in_seconds\": 99")]
    [InlineData("\"next_season_starts_in_seconds\": 315360001")]
    [InlineData("\"replay_cost\": -1")]
    [InlineData("\"rank\": -1")]
    [InlineData("\"rank_type\": 3")]
    [InlineData("\"refreshes_left\": 256")]
    [InlineData("\"difficulty\": -1")]
    [InlineData("\"period_length\": 256")]
    // 25 numbers is the length that was run; a shorter list is unknown ground.
    [InlineData("\"max_points\": [1, 2, 3]")]
    [InlineData("\"max_points\": 4")]
    [InlineData("\"opponents\": []")]
    [InlineData("\"opponents\": [ { \"abbreviation\": \"A\" } ]")]
    [InlineData("\"opponents\": [ { \"name\": \"A\" } ]")]
    [InlineData("\"opponents\": [ { \"name\": \"A\", \"abbreviation\": \"ABCDE\" } ]")]
    [InlineData("\"opponent_count\": 0")]
    // There are not that many clubs to draw from.
    [InlineData("\"opponent_count\": 9")]
    [InlineData("\"opponent_count\": 2, \"opponents\": [ { \"name\": \"A\", \"abbreviation\": \"A\" } ]")]
    [InlineData("\"opponent_overall_min\": -1")]
    [InlineData("\"opponent_overall_max\": 100")]
    [InlineData("\"opponent_overall_min\": 80, \"opponent_overall_max\": 79")]
    [InlineData("\"opponent_seed\": \"one\"")]
    // 0 would be a success without a squad.
    [InlineData("\"unknown_opponent_error_code\": 0")]
    [InlineData("\"opponents\": [ { \"name\": \"A\", \"abbreviation\": \"A\", \"logo\": -1 } ]")]
    [InlineData("\"first_opponent_user_id\": 0")]
    [InlineData("\"first_pool_id\": 0")]
    // An opponent must not carry the signed-in user's number.
    [InlineData("\"first_opponent_user_id\": 1999999999")]
    public void A_squad_battles_value_that_does_not_fit_is_refused(string setting) =>
        Assert.Throws<ConfigException>(() => Parse(
            $$"""{ "blaze": { "card_house": { "squad_battles": { {{setting}} } } } }"""));

    [Theory]
    // R-036 section 1: the Rivals tile is inactive unless the schedule number is above 0.
    [InlineData("\"schedule_id\": 0")]
    [InlineData("\"schedule_id\": 256")]
    [InlineData("\"season_ends_in_seconds\": 0")]
    [InlineData("\"season_ends_in_seconds\": 315360001")]
    [InlineData("\"division\": 256")]
    [InlineData("\"division_asset\": -1")]
    [InlineData("\"skill_rating\": 65536")]
    [InlineData("\"games_remaining\": 256")]
    [InlineData("\"current_tier\": 1")]
    [InlineData("\"current_tier\": { \"tier\": 256 }")]
    [InlineData("\"next_tier\": { \"max_points\": 65536 }")]
    [InlineData("\"next_tier\": { \"name\": \"\" }")]
    [InlineData("\"match\": { \"period_length\": 256 }")]
    [InlineData("\"match\": { \"period_count\": -1 }")]
    [InlineData("\"theme\": 256")]
    [InlineData("\"rules_text\": 4")]
    // 0 would be a success, and these requests are refused.
    [InlineData("\"rewards_error_code\": 0")]
    public void A_rivals_value_that_does_not_fit_is_refused(string setting) =>
        Assert.Throws<ConfigException>(() => Parse(
            $$"""{ "blaze": { "card_house": { "rivals": { {{setting}} } } } }"""));

    [Fact]
    public void The_project_file_holds_the_shipped_placeholders_with_comments_citing_R036()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");
        var lines = File.ReadAllLines(path).Select(l => l.Trim()).ToList();
        foreach (var key in new[] { "squad_battles", "rivals" })
        {
            var at = lines.FindIndex(l => l.StartsWith($"\"{key}\":", StringComparison.Ordinal));
            Assert.True(at > 0, $"{key} is not in the file.");
            var comment = lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal)).ToList();
            Assert.Contains(comment, l => l.Contains("R-036", StringComparison.Ordinal));
            Assert.Contains(comment, l => l.Contains("laceholder", StringComparison.Ordinal));
        }

        AssertShipped(HutConfig.Load(path).Blaze);
    }

    private static void AssertShipped(BlazeConfig blaze)
    {
        var battles = blaze.SquadBattles;
        Assert.Equal((1, "Local season"), (battles.SeasonId, battles.SeasonName));
        Assert.Equal((604800, 691200, 0), (battles.SeasonEndsInSeconds, battles.NextSeasonStartsInSeconds, battles.ReplayCost));
        Assert.Equal(["Tier 1", "Tier 2", "Tier 3", "Tier 4", "Tier 5"], battles.Tiers.Select(t => t.Name));
        Assert.Equal(["Tier 1", "Tier 2", "Tier 3", "Tier 4", "Tier 5"], battles.Tiers.Select(t => t.Description));
        Assert.Equal([0, 1000, 2000, 3000, 4000], battles.Tiers.Select(t => t.BattlePoints));
        Assert.Equal((1, 1, 0, 1, 2, 5), (battles.Tier, battles.Rank, battles.RankType, battles.RefreshesLeft, battles.Difficulty, battles.PeriodLength));
        Assert.Equal(Enumerable.Range(0, 25).Select(i => 1000 + (10 * i)), battles.MaxPoints);
        Assert.Equal((2000000101, 11), (battles.FirstOpponentUserId, battles.FirstPoolId));
        Assert.Equal(
            ["Local Owls", "Local Bears", "Local Foxes", "Local Rams", "Local Wolves", "Local Hawks", "Local Otters", "Local Lynx"],
            battles.Opponents.Select(o => o.Name));
        Assert.Equal(["LOW", "LBR", "LFX", "LRM", "LWV", "LHK", "LOT", "LLX"], battles.Opponents.Select(o => o.Abbreviation));
        Assert.Equal([5, 8, 12, 20, 2, 15, 24, 27], battles.Opponents.Select(o => o.Logo));
        Assert.All(battles.Opponents, o => Assert.Equal(2, o.Difficulty));
        Assert.Equal((4, 2024, 74, 86), (battles.OpponentCount, battles.OpponentSeed, battles.OpponentOverallMin, battles.OpponentOverallMax));
        Assert.Equal(1, battles.UnknownOpponentErrorCode);

        var rivals = blaze.Rivals;
        Assert.Equal((1, 604800, 1, 1), (rivals.ScheduleId, rivals.SeasonEndsInSeconds, rivals.Division, rivals.DivisionAsset));
        Assert.Equal((500, 10, 0, 0, 1), (rivals.SkillRating, rivals.GamesRemaining, rivals.Theme, rivals.ThemeAsset, rivals.RewardsErrorCode));
        Assert.Equal(new RivalsTierConfig(1, 1, "Local tier", 0, 100), rivals.CurrentTier);
        Assert.Equal(new RivalsTierConfig(2, 2, "Next tier", 100, 200), rivals.NextTier);
        Assert.Equal(new RivalsMatchConfig(2, 5, 3, 5, 0, 2, 3, 1, 2), rivals.Match);
        Assert.Equal(("Local rules", "Rules"), (rivals.RulesText, rivals.RulesButtonText));
    }

    private static BlazeConfig Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Blaze;
}
