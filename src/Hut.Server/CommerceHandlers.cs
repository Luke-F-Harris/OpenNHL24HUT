using Hut.Blaze;

namespace Hut.Server;

/// <summary>
/// Answers the one request of the console-store component (FirstPartyCommerce) that opening the
/// store needs: GetConsumables, asked at every opening (R-038). The list is empty and the store is
/// not gated, so there is nothing of a console store to use (REQ-114). The component's other
/// requests were not asked and stay unanswered.
/// </summary>
public static class CommerceHandlers
{
    public const ushort Component = 2067;
    public const ushort GetConsumables = 17;

    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create() => new()
    {
        [(Component, GetConsumables)] = _ => new BlazeReply(
            new TdfStruct(
            [
                new TdfField("CONS", new TdfList(TdfType.Message, [])),
                new TdfField("GATE", new TdfInteger(0)),
            ]),
            Note: "no consumables, the store not gated (R-038)"),
    };
}
