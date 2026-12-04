using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// The GameSetup component. On entering the setup of a match the game asks that mode's
/// configuration; ours offers only play against the CPU (T-114, R-036, REQ-054). A mode the
/// settings do not name is left to the default reply. The component's other requests are not
/// answered yet.
/// </summary>
public static class GameSetupHandlers
{
    public const ushort Component = 2072;
    public const ushort GetOnlineGameSetupConfig = 10;

    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(BlazeConfig config) => new()
    {
        [(Component, GetOnlineGameSetupConfig)] = request =>
            request.Body.Fields.FirstOrDefault(f => f.Tag == "GSGT")?.Value is TdfInteger mode
            && config.MatchSetup.SetupModes.Any(m => m == mode.Value)
                ? new BlazeReply(
                    MatchSetupReplies.SetupConfiguration(config.MatchSetup),
                    Note: "the game setup configuration: only play against the CPU (R-036, T-114)")
                : new BlazeReply(Declined: true),
    };
}
