using System.Text.Json;

namespace Hut.Core.Config;

/// <summary>
/// What the replies before match setup hold (T-114, R-036 sections 2 and 3): the ability
/// calculation (CardHouse 1022), the eligibility check (908) and the game setup configuration
/// (GameSetup 2072/10); and what the game group holds (T-128, R-039 section 1). That only play
/// against the CPU for one user is offered is not a setting (REQ-054).
/// </summary>
/// <param name="GameModes">The game modes whose eligibility check (908) is answered. At least one.</param>
/// <param name="SetupModes">The setup modes whose configuration (2072/10) is answered. At least one.</param>
/// <param name="AbilityPointLimit">The ability point limit of the 1022 reply.</param>
/// <param name="GroupName">The game group name prefix of the setup configuration.</param>
/// <param name="TemplateName">The name of the template the game asks the group to be made from.</param>
/// <param name="OperationTimeout">The setup configuration's operation timeout in milliseconds (R-039 section 3).</param>
/// <param name="FirstGroupNumber">The number of the first game group; each further group gets a higher one.</param>
/// <param name="GroupSeed">The shared random seed of the group setup.</param>
/// <param name="GroupProtocolVersionHash">The game protocol version hash of the group setup.</param>
/// <param name="RefusalErrorCode">
/// The error a refused request of the group or its setup, or a lookup of another user, is answered
/// with; never 0.
/// </param>
/// <param name="SetupGameState">The game state in the group's state attribute (T-129, R-039 section 3).</param>
/// <param name="SetupValidity">The group's validity until the game sets it.</param>
/// <param name="SetupJoinable">The joinable flag of the group's state, 0 or 1; nobody can join (REQ-054).</param>
/// <param name="PresenceState">The presence state of the player and the controller.</param>
/// <param name="ControllerColour">The colour of the controller; -1 for none.</param>
/// <param name="UserFlags">The user flags in the lookup of the one user.</param>
/// <param name="PreviewMmjs">MMJS of the settings preview, 2072/40 (T-131, R-042); meaning unknown.</param>
/// <param name="PreviewMmpc">MMPC of the settings preview; meaning unknown.</param>
/// <param name="PreviewMmsi">MMSI of the settings preview; meaning unknown.</param>
/// <param name="RivalsInfoDivision">The division in the rivals info of a user, 2148/4114: a placeholder.</param>
/// <param name="RivalsInfoWins">The wins in it.</param>
/// <param name="RivalsInfoLosses">The losses in it.</param>
/// <param name="RivalsInfoOvertimeLosses">The overtime losses in it.</param>
public sealed record MatchSetupConfig(
    IReadOnlyList<int> GameModes,
    IReadOnlyList<int> SetupModes,
    int AbilityPointLimit,
    string GroupName,
    string TemplateName,
    int OperationTimeout,
    int FirstGroupNumber,
    int GroupSeed,
    int GroupProtocolVersionHash,
    int RefusalErrorCode,
    int SetupGameState,
    int SetupValidity,
    int SetupJoinable,
    int PresenceState,
    int ControllerColour,
    int UserFlags,
    int PreviewMmjs,
    int PreviewMmpc,
    int PreviewMmsi,
    int RivalsInfoDivision,
    int RivalsInfoWins,
    int RivalsInfoLosses,
    int RivalsInfoOvertimeLosses)
{
    public static MatchSetupConfig Default { get; } =
        new([72, 73, 51], [64, 67, 37], 0, "HUTLOCAL", "HUTLOCAL", 30000, 7101, 12345, 1, 1, 2, 2, 1, 0, 0, 1, 0, 0, 1, 10, 0, 0, 0);
}

public sealed partial record HutConfig
{
    private static MatchSetupConfig ParseMatchSetup(JsonElement? blaze)
    {
        const string Label = "blaze.match_setup";
        var section = blaze is { } b ? Section(b, "match_setup", Label) : null;
        var fallback = MatchSetupConfig.Default;

        IReadOnlyList<int> Modes(string key, IReadOnlyList<int> value)
        {
            var modes = List(section, key, value.Select(m => (long)m).ToList(), $"{Label}.{key}", 0, byte.MaxValue);
            return modes.Count > 0
                ? modes.Select(m => (int)m).ToList()
                : throw new ConfigException($"{Label}.{key} must hold at least one mode number.");
        }

        var refusal = Number(section, "refusal_error_code", fallback.RefusalErrorCode, $"{Label}.refusal_error_code");
        if (refusal == 0)
        {
            throw new ConfigException($"{Label}.refusal_error_code must not be 0, which means success.");
        }

        int Count(string key, int value) => Bounded(section, key, value, $"{Label}.{key}", 0, int.MaxValue);

        return new MatchSetupConfig(
            Modes("game_modes", fallback.GameModes),
            Modes("setup_modes", fallback.SetupModes),
            Bounded(section, "ability_point_limit", fallback.AbilityPointLimit, $"{Label}.ability_point_limit", 0, int.MaxValue),
            Name(section, "group_name", fallback.GroupName, $"{Label}.group_name", 64),
            Name(section, "template_name", fallback.TemplateName, $"{Label}.template_name", 64),
            Bounded(section, "operation_timeout", fallback.OperationTimeout, $"{Label}.operation_timeout", 1, int.MaxValue),
            Bounded(section, "first_group_number", fallback.FirstGroupNumber, $"{Label}.first_group_number", 1, int.MaxValue),
            Bounded(section, "group_seed", fallback.GroupSeed, $"{Label}.group_seed", 0, int.MaxValue),
            Bounded(section, "group_protocol_version_hash", fallback.GroupProtocolVersionHash, $"{Label}.group_protocol_version_hash", 0, int.MaxValue),
            refusal,
            Bounded(section, "setup_game_state", fallback.SetupGameState, $"{Label}.setup_game_state", 0, 11),
            Bounded(section, "setup_validity", fallback.SetupValidity, $"{Label}.setup_validity", 0, 2),
            Bounded(section, "setup_joinable", fallback.SetupJoinable, $"{Label}.setup_joinable", 0, 1),
            Bounded(section, "presence_state", fallback.PresenceState, $"{Label}.presence_state", 0, 19),
            Bounded(section, "controller_colour", fallback.ControllerColour, $"{Label}.controller_colour", -1, 11),
            Bounded(section, "user_flags", fallback.UserFlags, $"{Label}.user_flags", 0, int.MaxValue),
            Count("preview_mmjs", fallback.PreviewMmjs),
            Count("preview_mmpc", fallback.PreviewMmpc),
            Count("preview_mmsi", fallback.PreviewMmsi),
            Count("rivals_info_division", fallback.RivalsInfoDivision),
            Count("rivals_info_wins", fallback.RivalsInfoWins),
            Count("rivals_info_losses", fallback.RivalsInfoLosses),
            Count("rivals_info_overtime_losses", fallback.RivalsInfoOvertimeLosses));
    }
}
