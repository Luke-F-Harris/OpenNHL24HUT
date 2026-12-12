using System.Text.Json;
using Hut.Core.Milestones;
using Hut.Core.Packs;

namespace Hut.Core.Config;

public sealed partial record HutConfig
{
    /// <summary>The milestones (T-163, REQ-026; config section milestones).</summary>
    public MilestoneConfig Milestones { get; init; } = MilestoneConfig.None;

    private static readonly string[] MilestoneEventNames =
        ["games_played", "wins", "overtime_wins", "goals", "assists", "shutouts"];

    private static readonly int[] MilestoneCategories = [1, 4, 5];

    private static MilestoneConfig ParseMilestones(JsonElement? section, PackConfig packs)
    {
        const string Label = "milestones";
        if (section is not { } s || !s.TryGetProperty("groups", out var groupList))
        {
            return MilestoneConfig.None;
        }

        var groupIds = new HashSet<int>();
        var ids = new HashSet<int>();
        var groups = new List<MilestoneGroup>();
        foreach (var item in Require(groupList, JsonValueKind.Array, $"{Label}.groups").EnumerateArray())
        {
            var group = Require(item, JsonValueKind.Object, $"each entry of {Label}.groups");
            var groupId = Bounded(group, "id", 0, $"{Label}: a group's id", 1, MilestoneConfig.HeaderIdBase - 1);
            var where = $"{Label} group {groupId}";
            if (!groupIds.Add(groupId))
            {
                throw new ConfigException($"{where}: the group id is used twice.");
            }

            var category = Bounded(group, "category", 1, $"{where}: category", 0, 255);
            if (!MilestoneCategories.Contains(category))
            {
                throw new ConfigException($"{where}: category must be 1, 4 or 5 (the game's milestone tabs).");
            }

            var milestones = new List<Milestone>();
            if (group.TryGetProperty("milestones", out var list))
            {
                foreach (var entry in Require(list, JsonValueKind.Array, $"{where}: milestones").EnumerateArray())
                {
                    milestones.Add(ParseMilestone(Require(entry, JsonValueKind.Object, $"each milestone of {where}"), where, ids, packs));
                }
            }

            groups.Add(new MilestoneGroup(groupId, Name(group, "name", "", $"{where}: name", 64), category, milestones));
        }

        return new MilestoneConfig(groups);
    }

    private static Milestone ParseMilestone(JsonElement item, string groupLabel, HashSet<int> ids, PackConfig packs)
    {
        var id = Bounded(item, "id", 0, $"{groupLabel}: a milestone's id", 1, MilestoneConfig.HeaderIdBase - 1);
        var where = $"{groupLabel}, milestone {id}";
        if (!ids.Add(id))
        {
            throw new ConfigException($"{where}: the id is used twice.");
        }

        var eventName = Text(item, "event", "", $"{where}: event");
        var at = Array.IndexOf(MilestoneEventNames, eventName);
        if (at < 0)
        {
            throw new ConfigException($"{where}: event must be one of {string.Join(", ", MilestoneEventNames)}.");
        }

        var named = List(item, "packs", [], $"{where}: packs", 1, int.MaxValue).Select(p => (int)p).ToList();
        foreach (var pack in named.Where(p => packs.Find(p) is null))
        {
            throw new ConfigException($"{where}: {pack} is no pack of packs.definitions.");
        }

        var coins = Bounded(item, "coins", 0, $"{where}: coins", 0, MatchConfig.LargestReward);
        if (coins == 0 && named.Count == 0)
        {
            throw new ConfigException($"{where}: a milestone must pay coins or a pack.");
        }

        return new Milestone(
            id,
            Name(item, "description", "", $"{where}: description", 80),
            (MilestoneEvent)at,
            Bounded(item, "mode", 0, $"{where}: mode", 0, 255),
            Bounded(item, "goal", 0, $"{where}: goal", 1, 1_000_000),
            coins,
            named,
            Text(item, "reward_text", "", $"{where}: reward_text"));
    }
}
