using Hut.Core.Config;
using Hut.Core.Rivals;

namespace Hut.Core.Tests.Rivals;

/// <summary>What the Rivals screens say about the ladder (T-153, REQ-050, REQ-043).</summary>
public class RivalsBoardTests
{
    private static readonly LadderConfig Rules = LadderConfig.Default;

    [Fact]
    public void A_division_has_the_four_reward_tiers_of_the_period_one_after_the_other()
    {
        var tiers = RivalsBoard.Tiers(Rules, 4);

        Assert.Equal([1, 2, 3, 4], tiers.Select(t => t.Number));
        // ADR-0006 at 10 matches: 0-8, 9-14, 15-19, 20 or more. A tier ends where the next begins.
        Assert.Equal([0, 9, 15, 20], tiers.Select(t => t.MinPoints));
        Assert.Equal([9, 15, 20, 30], tiers.Select(t => t.MaxPoints));
        Assert.Equal(["Relegation", "Holding", "Strong", "Promotion"], tiers.Select(t => t.Name));
        Assert.Equal(Rules.Rewards[3], tiers.Select(t => t.Reward));
    }

    [Theory]
    [InlineData(4, 0, "Down to Division 5. 1000 coins + 1 pack")]
    [InlineData(4, 1, "Stay in Division 4. 2000 coins + 1 pack")]
    [InlineData(4, 2, "Stay in Division 4. 3000 coins + 1 pack")]
    [InlineData(4, 3, "Up to Division 3. 4000 coins + 2 packs")]
    [InlineData(6, 0, "Stay in Division 6. 500 coins + 1 pack")]
    [InlineData(1, 3, "Stay in Division 1. 8000 coins + 2 packs")]
    public void A_tier_says_what_it_does_to_the_division_and_what_it_pays(int division, int tier, string text) =>
        Assert.Equal(text, RivalsBoard.Tiers(Rules, division)[tier].Description);

    // The screen takes two tiers of the same name for the top one, so no two may share it.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(6)]
    public void The_tier_names_of_a_division_differ(int division) =>
        Assert.Equal(4, RivalsBoard.Tiers(Rules, division).Select(t => t.Name).Distinct().Count());

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(10)]
    [InlineData(1000)]
    public void The_tiers_never_run_backwards_whatever_the_period_length(int matches)
    {
        var tiers = RivalsBoard.Tiers(Rules with { PeriodMatches = matches }, 3);

        Assert.All(tiers, tier => Assert.True(tier.MaxPoints >= tier.MinPoints));
        Assert.Equal(tiers.Select(t => t.MinPoints).Order(), tiers.Select(t => t.MinPoints));
        Assert.True(tiers[3].MaxPoints > tiers[3].MinPoints);
    }

    // The game draws the divisions on one scale of "skill rating": a hundred for each, the lowest
    // first, and within a division the way to promotion.
    [Theory]
    [InlineData(6, 0, 1)]
    [InlineData(6, 10, 50)]
    [InlineData(6, 20, 99)]
    [InlineData(6, 30, 99)]
    [InlineData(5, 0, 101)]
    [InlineData(1, 0, 501)]
    public void The_skill_rating_stands_for_the_division_and_the_way_to_promotion(int division, int points, int rating)
    {
        Assert.Equal(rating, RivalsBoard.Rating(Rules, division, points));
        Assert.True(rating > RivalsBoard.RatingNeeded(division));
        Assert.True(rating < RivalsBoard.RatingNeeded(division) + 100);
    }

    // REQ-043, ADR-0006: Pro (2) in divisions 6 and 5, All-Star (3) in 4 and 3, Superstar (4) above.
    [Theory]
    [InlineData(6, 2, "Pro")]
    [InlineData(5, 2, "Pro")]
    [InlineData(4, 3, "All-Star")]
    [InlineData(3, 3, "All-Star")]
    [InlineData(2, 4, "Superstar")]
    [InlineData(1, 4, "Superstar")]
    public void The_cpu_difficulty_rises_with_the_division(int division, int level, string name)
    {
        Assert.Equal(level, Rules.Difficulty(division));
        Assert.Equal(name, RivalsBoard.DifficultyName(level));
    }

    [Fact]
    public void The_cpu_difficulty_of_each_division_is_a_setting()
    {
        var rules = HutConfig.Parse(
            """{ "rivals": { "cpu_difficulty": { "6": 0, "5": 1, "4": 2, "3": 3, "2": 4, "1": 4 } } }""",
            Path.GetTempPath()).Ladder;

        Assert.Equal([0, 1, 2, 3, 4, 4], new[] { 6, 5, 4, 3, 2, 1 }.Select(rules.Difficulty));
    }

    [Theory]
    [InlineData("""{ "6": 5, "5": 1, "4": 2, "3": 3, "2": 4, "1": 4 }""")]
    [InlineData("""{ "6": 1 }""")]
    public void A_difficulty_the_game_does_not_have_or_a_missing_division_is_refused(string table) =>
        Assert.Throws<ConfigException>(() => HutConfig.Parse(
            $$"""{ "rivals": { "cpu_difficulty": {{table}} } }""", Path.GetTempPath()));
}
