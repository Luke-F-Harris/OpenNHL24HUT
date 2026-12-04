using Hut.Core.Config;

namespace Hut.Core.Tests.Config;

/// <summary>The settings of the replies before match setup (T-114, R-036).</summary>
public sealed class MatchSetupConfigTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "blaze": { "match_setup": {} } }""")]
    public void Left_out_the_shipped_values_are_used(string json) => AssertShipped(Parse(json));

    [Theory]
    [InlineData("\"game_modes\": []")]
    [InlineData("\"game_modes\": 72")]
    [InlineData("\"game_modes\": [ 256 ]")]
    [InlineData("\"setup_modes\": []")]
    [InlineData("\"setup_modes\": [ -1 ]")]
    [InlineData("\"ability_point_limit\": -1")]
    [InlineData("\"group_name\": \"\"")]
    [InlineData("\"template_name\": \"\"")]
    // The game's text fields hold 64 characters (the binary's description: 65 with the end byte).
    [InlineData("\"group_name\": \"12345678901234567890123456789012345678901234567890123456789012345\"")]
    [InlineData("\"operation_timeout\": 0")]
    [InlineData("\"first_group_number\": 0")]
    [InlineData("\"group_seed\": -1")]
    [InlineData("\"group_protocol_version_hash\": -1")]
    [InlineData("\"refusal_error_code\": 0")]
    public void A_value_that_does_not_fit_is_refused(string setting) =>
        Assert.Throws<ConfigException>(() => Parse($$"""{ "blaze": { "match_setup": { {{setting}} } } }"""));

    [Fact]
    public void The_project_file_holds_the_shipped_values_with_a_comment_citing_R036()
    {
        var path = ProjectFile();
        var lines = File.ReadAllLines(path).Select(l => l.Trim()).ToList();
        var at = lines.FindIndex(l => l.StartsWith("\"match_setup\":", StringComparison.Ordinal));
        Assert.True(at > 0, "match_setup is not in the file.");
        var comment = lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal)).ToList();
        Assert.Contains(comment, l => l.Contains("R-036", StringComparison.Ordinal));
        Assert.Contains(comment, l => l.Contains("REQ-054", StringComparison.Ordinal));

        AssertShipped(HutConfig.Load(path).Blaze);
    }

    // T-128: the game reads the timeout in milliseconds (R-039 section 3).
    [Fact]
    public void The_comment_on_the_operation_timeout_says_milliseconds_and_cites_R039()
    {
        var lines = File.ReadAllLines(ProjectFile()).Select(l => l.Trim()).ToList();
        var at = lines.FindIndex(l => l.StartsWith("\"operation_timeout\":", StringComparison.Ordinal));
        Assert.True(at > 0, "operation_timeout is not in the file.");
        var comment = string.Join(
            ' ', lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal)).Reverse());

        Assert.Contains("milliseconds", comment, StringComparison.Ordinal);
        Assert.Contains("R-039", comment, StringComparison.Ordinal);
    }

    [Fact]
    public void The_group_values_can_be_changed()
    {
        var setup = Parse(
            """{ "blaze": { "match_setup": { "first_group_number": 5, "group_seed": 6, "group_protocol_version_hash": 7, "refusal_error_code": 8 } } }""")
            .MatchSetup;

        Assert.Equal((5, 6), (setup.FirstGroupNumber, setup.GroupSeed));
        Assert.Equal((7, 8), (setup.GroupProtocolVersionHash, setup.RefusalErrorCode));
    }

    private static string ProjectFile()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        return Path.Combine(folder, "config", "hut.jsonc");
    }

    private static void AssertShipped(BlazeConfig blaze)
    {
        var setup = blaze.MatchSetup;
        Assert.Equal([72, 73], setup.GameModes);
        Assert.Equal([64, 67], setup.SetupModes);
        Assert.Equal((0, "HUTLOCAL", "HUTLOCAL", 30000), (setup.AbilityPointLimit, setup.GroupName, setup.TemplateName, setup.OperationTimeout));
        Assert.Equal((7101, 12345), (setup.FirstGroupNumber, setup.GroupSeed));
        Assert.Equal((1, 1), (setup.GroupProtocolVersionHash, setup.RefusalErrorCode));
        // R-039 section 2: without this pair the game leaves the group.
        Assert.Equal("NHL_GAMETYPE", blaze.PreAuth.Config["GAMESETUP_MODE_KEY"]);
    }

    private static BlazeConfig Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Blaze;
}
