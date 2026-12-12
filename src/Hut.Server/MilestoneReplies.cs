using Hut.Blaze;
using Hut.Core.Milestones;
using Hut.Core.Packs;

namespace Hut.Server;

/// <summary>
/// The 2168/4 reply with milestones (T-167, REQ-026, R-059 section 2). The fields and their tags
/// are those of the binary's reply description. Each milestone is one objective of a group of the
/// game's milestone category; the count is sent as the objective's own PROG, not in the separate
/// progress list (not needed for the lines; R-062). The game reads an objective without a parent
/// (PRNT 0) as the group's own objective, the header above the lines, and lists only objectives
/// with a parent; a group without a header shows no lines at all (R-062, T-169). So each group
/// gets one header of ours that pays nothing and every milestone names it as its parent.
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
            new TdfField("OBJ", new TdfList(TdfType.Message, shown.Count == 0 ? [] : [Header(group, shown), .. shown.Select(v => Objective(group, v, packs))])),
            Number("PRGS", 0),
            Number("STTE", left),
            Number("TYPE", group.Category),
        ]);
    }

    private static TdfStruct Objective(MilestoneGroup group, MilestoneView view, PackConfig packs) => Objective(
        group,
        view.Milestone.Id,
        parent: HeaderId(group),
        view.Milestone.Description,
        MilestoneView.RewardText(view.Milestone, packs),
        view.Milestone.Goal,
        view.Shown,
        view.State);

    /// <summary>
    /// The group's header: how many of its milestones are finished. Never "complete", so the game
    /// offers no Collect for it; "collected" once all are, which the game shows as nothing left.
    /// </summary>
    private static TdfStruct Header(MilestoneGroup group, List<MilestoneView> shown) => Objective(
        group,
        HeaderId(group),
        parent: 0,
        $"Finish every {group.Name} milestone",
        "",
        shown.Count,
        shown.Count(v => v.State != MilestoneState.InProgress),
        shown.All(v => v.State == MilestoneState.Collected) ? MilestoneState.Collected : MilestoneState.InProgress);

    private static int HeaderId(MilestoneGroup group) => MilestoneConfig.HeaderIdBase + group.Id;

    private static TdfStruct Objective(
        MilestoneGroup group, int id, int parent, string description, string reward, int goal, int progress, MilestoneState state) => new(
    [
        Number("ACTI", 1),
        Number("CATE", group.Category),
        Number("CMPL", (int)state),
        new TdfField("DESC", new TdfText(description)),
        Number("ENAB", 1),
        Number("ENTM", 0),
        Number("GOAL", goal),
        Number("GRID", group.Id),
        Number("ID", id),
        Number("ISPR", parent == 0 ? 1 : 0),
        Number("MODE", 0),
        Number("PRNT", parent),
        Number("PROG", progress),
        new TdfField("RWD", new TdfText(reward)),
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
