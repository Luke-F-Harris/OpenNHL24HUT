using Hut.Core.Config;
using Hut.Core.Strength;

namespace Hut.Core.Tests.Strength;

/// <summary>T-106: the settings section strength.weights (design 3.7).</summary>
public sealed class StrengthConfigTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "strength": {} }""")]
    [InlineData("""{ "strength": { "weights": {} } }""")]
    public void Left_out_the_weights_are_those_of_the_design(string json) => AssertDefault(Parse(json));

    [Fact]
    public void The_weights_are_read()
    {
        var weights = Parse(Weights("""
            "forward_lines": [4, 3, 2, 1], "defense_pairs": [0.5, 0.25, 0], "goalies": [9, 0.1]
            """));

        Assert.Equal([4, 3, 2, 1], weights.ForwardLines);
        Assert.Equal([0.5, 0.25, 0], weights.DefensePairs);
        Assert.Equal([9, 0.1], weights.Goalies);
    }

    [Theory]
    [InlineData("""  "forward_lines": [1, 1, 1]  """)]
    [InlineData("""  "defense_pairs": [1, 1, 1, 1]  """)]
    [InlineData("""  "goalies": [1]  """)]
    [InlineData("""  "goalies": [1, -1]  """)]
    [InlineData("""  "goalies": [1, 1000]  """)]
    [InlineData("""  "goalies": [1, "2"]  """)]
    [InlineData("""  "goalies": 1  """)]
    [InlineData("""  "forward_lines": [0, 0, 0, 0], "defense_pairs": [0, 0, 0], "goalies": [0, 0]  """)]
    public void A_wrong_list_of_weights_is_refused(string setting) =>
        Assert.Throws<ConfigException>(() => Parse(Weights(setting)));

    [Fact]
    public void The_project_file_holds_the_weights_of_the_design_with_a_comment()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");
        var lines = File.ReadAllLines(path).Select(l => l.Trim()).ToList();
        var at = lines.FindIndex(l => l.StartsWith("\"strength\"", StringComparison.Ordinal));
        Assert.True(at > 0, "strength is not in the file.");
        var comment = lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal)).ToList();
        Assert.Contains(comment, l => l.Contains("REQ-040", StringComparison.Ordinal));
        Assert.Contains(comment, l => l.Contains("3.7", StringComparison.Ordinal));

        AssertDefault(HutConfig.Load(path).Strength);
    }

    private static void AssertDefault(StrengthWeights weights)
    {
        Assert.Equal(StrengthWeights.Default.ForwardLines, weights.ForwardLines);
        Assert.Equal(StrengthWeights.Default.DefensePairs, weights.DefensePairs);
        Assert.Equal(StrengthWeights.Default.Goalies, weights.Goalies);
    }

    private static StrengthWeights Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Strength;

    private static string Weights(string setting) => $$"""{ "strength": { "weights": { {{setting}} } } }""";
}
