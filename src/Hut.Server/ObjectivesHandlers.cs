using Hut.Core.Milestones;
using Hut.Core.Packs;
using Hut.Data;

namespace Hut.Server;

/// <summary>
/// The Objectives component. The objectives screen asks one request; an empty success shows
/// its tabs with empty lists, an error leaves Hockey Ultimate Team (R-034 section 1). Without a
/// saved club or a milestone list the reply stays an empty success; with them it holds the
/// milestones and their counts (T-167, REQ-026). Nothing else is made up.
/// </summary>
public static class ObjectivesHandlers
{
    public const ushort Component = 2168;
    public const ushort GetObjectivesInfo = 4;

    /// <param name="milestones">The milestone list; none if null or empty.</param>
    /// <param name="packs">The packs, for the reward text.</param>
    /// <param name="store">The saved club, which holds the counts; without it the reply is empty.</param>
    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(
        MilestoneConfig? milestones = null, PackConfig? packs = null, ClubStore? store = null) => new()
        {
            [(Component, GetObjectivesInfo)] = _ =>
            {
                if (milestones is null || !milestones.All.Any() || store is null)
                {
                    return new BlazeReply(Note: "no objective: an empty success (R-034)");
                }

                try
                {
                    if (store.Load() is null)
                    {
                        return new BlazeReply(Note: "no club: an empty success (R-034)");
                    }

                    var reply = MilestoneReplies.Info(milestones, packs ?? PackConfig.Default, store.MilestoneProgress());
                    return new BlazeReply(reply, Note: $"{milestones.All.Count()} milestones with their counts (T-167, R-059)");
                }
                catch (ClubStoreException e)
                {
                    // Still a success: an error leaves Hockey Ultimate Team.
                    return new BlazeReply(Note: $"the club could not be read, an empty success: {e.Message} (T-167)");
                }
            },
        };
}
