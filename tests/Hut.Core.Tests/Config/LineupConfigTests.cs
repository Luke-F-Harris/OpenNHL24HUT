using Hut.Core.Config;
using Hut.Core.Lineups;

namespace Hut.Core.Tests.Config;

/// <summary>The error a refused lineup request is answered with (T-121).</summary>
public sealed class LineupConfigTests
{
    [Fact]
    public void Left_out_the_refusal_is_error_1() => Assert.Equal(1, Parse("{}"));

    [Fact]
    public void The_refusal_error_is_read() => Assert.Equal(9, Parse(CardHouse("9")));

    [Fact]
    public void A_refusal_of_0_which_means_success_is_refused() =>
        Assert.Throws<ConfigException>(() => Parse(CardHouse("0")));

    [Fact]
    public void The_project_file_holds_the_setting()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");

        Assert.Contains("\"lineup_refusal_error_code\"", File.ReadAllText(path));
        Assert.Equal(1, HutConfig.Load(path).Blaze.LineupRefusalErrorCode);
    }

    [Fact]
    public void Left_out_the_strategies_are_the_placeholder_set_of_182_values()
    {
        var values = HutConfig.Parse("{}", Path.GetTempPath()).Blaze.DefaultStrategies;

        Assert.Equal(LineupShape.PlaceholderStrategies, values);
        Assert.Equal(182, values.Count);
    }

    [Theory]
    [InlineData(181)]
    [InlineData(183)]
    [InlineData(0)]
    public void A_strategy_list_of_another_length_is_refused(int length) =>
        Assert.Throws<ConfigException>(() => HutConfig.Parse(Strategies(length, "1"), Path.GetTempPath()));

    [Fact]
    public void A_strategy_that_is_no_whole_number_or_is_negative_is_refused()
    {
        Assert.Throws<ConfigException>(() => HutConfig.Parse(Strategies(182, "-1"), Path.GetTempPath()));
        Assert.Throws<ConfigException>(() => HutConfig.Parse(Strategies(182, "\"a\""), Path.GetTempPath()));
    }

    [Fact]
    public void The_project_file_holds_182_strategies_and_says_they_are_a_placeholder()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");

        var text = File.ReadAllText(path);
        var comment = text[..text.IndexOf("\"default_strategies\"", StringComparison.Ordinal)];
        Assert.Contains("2026-12-05", comment[^900..]);
        Assert.Contains("placeholder", comment[^900..]);
        Assert.Equal(LineupShape.PlaceholderStrategies, HutConfig.Load(path).Blaze.DefaultStrategies);
    }

    private static string Strategies(int count, string value) =>
        $$"""{ "blaze": { "card_house": { "default_strategies": [{{string.Join(",", Enumerable.Repeat(value, count))}}] } } }""";

    private static int Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Blaze.LineupRefusalErrorCode;

    private static string CardHouse(string code) =>
        $$"""{ "blaze": { "card_house": { "lineup_refusal_error_code": {{code}} } } }""";
}
