using Hut.Blaze;

namespace Hut.Server;

/// <summary>
/// Answers the game's question after the sign-in: has the player agreed to third-party
/// contact (the screen "Connect with the NHL")? Refused, the game shows "Failed to
/// retrieve data" (R-025).
/// </summary>
public static class OptInHandlers
{
    public const ushort Component = 2156;
    public const ushort GetStatus = 1;

    // ThirdPartyOptInStatus (R-025). Fixed, not a setting: nothing is agreed to on the
    // player's behalf (owner approved, T-075), and any status but 0, "not specified",
    // makes the game skip the screen.
    private const int OptedOut = 2;

    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create() => new()
    {
        [(Component, GetStatus)] = _ => new BlazeReply(
            new TdfStruct([new TdfField("STTS", new TdfInteger(OptedOut))])),
    };
}
