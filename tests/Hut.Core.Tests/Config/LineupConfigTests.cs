using Hut.Core.Config;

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

    private static int Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Blaze.LineupRefusalErrorCode;

    private static string CardHouse(string code) =>
        $$"""{ "blaze": { "card_house": { "lineup_refusal_error_code": {{code}} } } }""";
}
