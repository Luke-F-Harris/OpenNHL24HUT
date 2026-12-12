using Hut.Blaze;
using Hut.Core.Milestones;
using Hut.Core.Packs;

namespace Hut.Server;

/// <summary>
/// The 2168/4 reply with milestones (T-167, REQ-026, R-059 section 2). The fields and their tags
/// are those of the binary's reply description. Each milestone is one objective of a group of the
/// game's milestone category; the count is sent as the objective's own PROG, not in the separate
/// progress list (that list's meaning for the end-of-match screen is the game check of T-169).
/// </summary>
public static class MilestoneReplies
{
    private const int GroupActive = 0;
    private const int GroupNoObjectivesLeft = 2;

    /// <summary>The reply: the groups of the three milestone tabs; every other list empty.</summary>
    public static TdfStruct Info(MilestoneConfig config, PackConfig packs, IReadOnlyList<SavedMilestone> saved)
    {
        var views = MilestoneView.All(config, saved).ToDictionary(v => v.Milestone.Id);
        TdfList Groups(int category) => new(
            TdfType.Message,
            [.. config.Groups.Where(g => g.Category == category).Select(g => Group(g, views, packs))]);

        return new(
        [
            new TdfField("ACHV", new TdfList(TdfType.Integer, [])),
            new TdfField("MIL1", Groups(4)),
            new TdfField("MIL2", Groups(5)),
            new TdfField("MILE", Groups(1)),
            new TdfField("OBJ", new TdfList(TdfType.Message, [])),
            Number("PGLV", 0),
            new TdfField("PROG", new TdfList(TdfType.Message, [])),
            new TdfField("TOBJ", new TdfList(TdfType.Message, [])),
        ]);
    }

    private static TdfStruct Group(MilestoneGroup group, Dictionary<int, MilestoneView> views, PackConfig packs)
    {
        var shown = group.Milestones.Select(m => views[m.Id]).ToList();
        var left = shown.Count > 0 && shown.All(v => v.State == MilestoneState.Collected) ? GroupNoObjectivesLeft : GroupActive;
        return new(
        [
            Number("ID", group.Id),
            new TdfField("NAME", new TdfText(group.Name)),
            Number("NEXT", 0),
            new TdfField("OBJ", new TdfList(TdfType.Message, [.. shown.Select(v => Objective(group, v, packs))])),
            Number("PRGS", 0),
            Number("STTE", left),
            Number("TYPE", group.Category),
        ]);
    }

    private static TdfStruct Objective(MilestoneGroup group, MilestoneView view, PackConfig packs) => new(
    [
        Number("ACTI", 1),
        Number("CATE", group.Category),
        Number("CMPL", (int)view.State),
        new TdfField("DESC", new TdfText(view.Milestone.Description)),
        Number("ENAB", 1),
        Number("ENTM", 0),
        Number("GOAL", view.Milestone.Goal),
        Number("GRID", group.Id),
        Number("ID", view.Milestone.Id),
        Number("ISPR", 0),
        Number("MODE", 0),
        Number("PRNT", 0),
        Number("PROG", view.Shown),
        new TdfField("RWD", new TdfText(MilestoneView.RewardText(view.Milestone, packs))),
        Number("STTM", 0),
    ]);

    private static TdfField Number(string tag, long value) => new(tag, new TdfInteger(value));

    /// <summary>
    /// The 2168/6 reply: the objectives collected now, by the number of their group, and whether it
    /// worked: SUCC is 1, and 0 (a failure the game reports) when <paramref name="config"/> is null.
    /// What the map's key is, is not known: the group is the likeliest; the screen asks the list
    /// again afterwards (R-059 section 2).
    /// </summary>
    public static TdfStruct Collected(MilestoneConfig? config, IReadOnlyList<Milestone> collected)
    {
        var entries = new List<(TdfValue Key, TdfValue Value)>();
        if (config is not null)
        {
            foreach (var group in config.Groups)
            {
                var own = collected.Where(c => group.Milestones.Any(m => m.Id == c.Id)).ToList();
                if (own.Count > 0)
                {
                    entries.Add((
                        new TdfInteger(group.Id),
                        new TdfList(
                            TdfType.Message,
                            [.. own.Select(c => new TdfStruct([Number("ID", c.Id), Number("PAR", 0)]))])));
                }
            }
        }

        return new(
        [
            new TdfField("COLL", new TdfMap(TdfType.Integer, TdfType.List, entries)),
            Number("SUCC", config is null ? 0 : 1),
        ]);
    }
}
