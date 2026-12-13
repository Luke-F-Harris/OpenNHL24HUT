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
    [InlineData("\"setup_game_state\": 12")]
    [InlineData("\"setup_validity\": 3")]
    [InlineData("\"setup_joinable\": 2")]
    [InlineData("\"presence_state\": 20")]
    [InlineData("\"controller_colour\": 12")]
    [InlineData("\"user_flags\": -1")]
    [InlineData("\"preview_mmjs\": -1")]
    [InlineData("\"preview_mmpc\": -1")]
    [InlineData("\"preview_mmsi\": -1")]
    [InlineData("\"rivals_info_division\": -1")]
    [InlineData("\"rivals_info_wins\": -1")]
    [InlineData("\"rivals_info_losses\": -1")]
    [InlineData("\"rivals_info_overtime_losses\": -1")]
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

    [Fact]
    public void The_setup_attribute_values_can_be_changed()
    {
        var setup = Parse(
            """{ "blaze": { "match_setup": { "setup_game_state": 1, "setup_validity": 0, "setup_joinable": 0, "presence_state": 3, "controller_colour": -1, "user_flags": 9 } } }""")
            .MatchSetup;

        Assert.Equal((1, 0, 0), (setup.SetupGameState, setup.SetupValidity, setup.SetupJoinable));
        Assert.Equal((3, -1, 9), (setup.PresenceState, setup.ControllerColour, setup.UserFlags));
    }

    [Fact]
    public void The_values_of_the_match_start_can_be_changed()
    {
        var setup = Parse(
            """{ "blaze": { "match_setup": { "preview_mmjs": 1, "preview_mmpc": 2, "preview_mmsi": 3, "rivals_info_division": 4, "rivals_info_wins": 5, "rivals_info_losses": 6, "rivals_info_overtime_losses": 7 } } }""")
            .MatchSetup;

        Assert.Equal((1, 2, 3), (setup.PreviewMmjs, setup.PreviewMmpc, setup.PreviewMmsi));
        Assert.Equal((4, 5, 6, 7), (setup.RivalsInfoDivision, setup.RivalsInfoWins, setup.RivalsInfoLosses, setup.RivalsInfoOvertimeLosses));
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
        Assert.Equal([72, 73, 51], setup.GameModes);
        Assert.Equal([64, 67, 37], setup.SetupModes);
        Assert.Equal((0, "HUTLOCAL", "HUTLOCAL", 30000), (setup.AbilityPointLimit, setup.GroupName, setup.TemplateName, setup.OperationTimeout));
        Assert.Equal((7101, 12345), (setup.FirstGroupNumber, setup.GroupSeed));
        Assert.Equal((1, 1), (setup.GroupProtocolVersionHash, setup.RefusalErrorCode));
        // The values the runs of R-039 sent.
        Assert.Equal((2, 2, 1), (setup.SetupGameState, setup.SetupValidity, setup.SetupJoinable));
        Assert.Equal((0, 0, 1), (setup.PresenceState, setup.ControllerColour, setup.UserFlags));
        // The values the runs of R-042 sent.
        Assert.Equal((0, 0, 1), (setup.PreviewMmjs, setup.PreviewMmpc, setup.PreviewMmsi));
        Assert.Equal((10, 0, 0, 0), (setup.RivalsInfoDivision, setup.RivalsInfoWins, setup.RivalsInfoLosses, setup.RivalsInfoOvertimeLosses));
        // R-039 section 2: without this pair the game leaves the group.
        Assert.Equal("NHL_GAMETYPE", blaze.PreAuth.Config["GAMESETUP_MODE_KEY"]);
    }

    private static BlazeConfig Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Blaze;
}
