using Hut.Blaze;

namespace Hut.Server;

/// <summary>
/// The ContentReporter component, one request: getUGCRestrictions (2089/2), asked by the My Team tile
/// (R-041 section 5). A success without a first entry in the list crashes the game, so the reply
/// holds one entry with nothing locked and nothing reset. What a locked or reset team name does in
/// the game was not tried.
/// </summary>
public static class ContentReporterHandlers
{
    public const ushort Component = 2089;
    public const ushort GetUgcRestrictions = 2;

    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create() => new()
    {
        [(Component, GetUgcRestrictions)] = _ => new BlazeReply(
            new TdfStruct(
            [
                new TdfField("RSTR", new TdfList(
                    TdfType.Message,
                    [new TdfStruct(
                    [
                        new TdfField("LOCK", new TdfInteger(0)),
                        new TdfField("RCNT", new TdfInteger(0)),
                        new TdfField("REST", new TdfInteger(0)),
                        new TdfField("TYPE", new TdfInteger(0)),
                    ])])),
            ]),
            Note: "one all-zero restriction entry: the My Team tile reads entry 0 (R-041 section 5, T-133)"),
    };
}
