namespace Hut.Server;

/// <summary>
/// The Objectives component. The objectives screen asks one request; an empty success shows
/// its tabs with empty lists, an error leaves Hockey Ultimate Team (R-034 section 1). What
/// the reply's lists hold is not known, so nothing is made up.
/// </summary>
public static class ObjectivesHandlers
{
    public const ushort Component = 2168;
    public const ushort GetObjectivesInfo = 4;

    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create() => new()
    {
        [(Component, GetObjectivesInfo)] = _ => new BlazeReply(Note: "no objective: an empty success (R-034)"),
    };
}
