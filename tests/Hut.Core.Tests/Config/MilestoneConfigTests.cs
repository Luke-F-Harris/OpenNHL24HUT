using Hut.Core.Config;
using Hut.Core.Milestones;

namespace Hut.Core.Tests.Config;

/// <summary>Config section milestones (T-163, REQ-026): the list, its checks and the shipped values.</summary>
public class MilestoneConfigTests
{
    private static HutConfig Parse(string json) => HutConfig.Parse(json, Path.GetTempPath());

    private static string Shipped()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Hut.sln")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder!.FullName, "config", "hut.jsonc");
    }

    private static string Milestone(string fields) => $$"""
        { "milestones": { "groups": [ { "id": 1, "name": "G", "category": 1, "milestones": [ { {{fields}} } ] } ] } }
        """;

    [Fact]
    public void Without_the_section_there_are_no_milestones()
    {
        Assert.Empty(Parse("{}").Milestones.Groups);
    }

    [Fact]
    public void Every_value_comes_from_the_settings()
    {
        var config = Parse("""
            { "milestones": { "groups": [
                { "id": 7, "name": "First", "category": 4, "milestones": [
                    { "id": 70, "description": "Win", "event": "wins", "mode": 73, "goal": 3, "coins": 9, "packs": [11, 12], "reward_text": "Nine" },
                    { "id": 71, "description": "Goals", "event": "goals", "goal": 20, "packs": [11] } ] },
                { "id": 8, "name": "Second", "category": 5 } ] } }
            """).Milestones;

        Assert.Equal(2, config.Groups.Count);
        Assert.Equal((7, "First", 4), (config.Groups[0].Id, config.Groups[0].Name, config.Groups[0].Category));
        Assert.Empty(config.Groups[1].Milestones);
        var first = config.Find(70)!;
        Assert.Equal(("Win", MilestoneEvent.Wins, 73, 3, 9, "Nine"), (first.Description, first.Event, first.Mode, first.Goal, first.Coins, first.RewardText));
        Assert.Equal([11, 12], first.Packs);
        Assert.Equal((MilestoneEvent.Goals, 0, 0, ""), (config.Find(71)!.Event, config.Find(71)!.Mode, config.Find(71)!.Coins, config.Find(71)!.RewardText));
        Assert.Null(config.Find(72));
    }

    [Theory]
    [InlineData("\"id\": 0, \"description\": \"A\", \"event\": \"wins\", \"goal\": 1, \"coins\": 1")]
    [InlineData("\"id\": 1, \"description\": \"\", \"event\": \"wins\", \"goal\": 1, \"coins\": 1")]
    [InlineData("\"id\": 1, \"description\": \"A\", \"event\": \"hits\", \"goal\": 1, \"coins\": 1")]
    [InlineData("\"id\": 1, \"description\": \"A\", \"event\": \"wins\", \"goal\": 0, \"coins\": 1")]
    [InlineData("\"id\": 1, \"description\": \"A\", \"event\": \"wins\", \"goal\": 1, \"coins\": -1")]
    [InlineData("\"id\": 1, \"description\": \"A\", \"event\": \"wins\", \"goal\": 1")]
    [InlineData("\"id\": 1, \"description\": \"A\", \"event\": \"wins\", \"goal\": 1, \"packs\": [9999]")]
    [InlineData("\"id\": 1, \"description\": \"A\", \"event\": \"wins\", \"goal\": 1, \"coins\": 1, \"mode\": 256")]
    public void A_milestone_that_cannot_work_is_refused(string fields)
    {
        Assert.Throws<ConfigException>(() => Parse(Milestone(fields)));
    }

    [Fact]
    public void A_repeated_id_or_a_wrong_category_is_refused()
    {
        const string One = "{ \"id\": 5, \"description\": \"A\", \"event\": \"wins\", \"goal\": 1, \"coins\": 1 }";
        Assert.Throws<ConfigException>(() => Parse(
            $$"""{ "milestones": { "groups": [ { "id": 1, "name": "G", "category": 1, "milestones": [ {{One}}, {{One}} ] } ] } }"""));
        Assert.Throws<ConfigException>(() => Parse(
            $$"""{ "milestones": { "groups": [ { "id": 1, "name": "G", "category": 1, "milestones": [ {{One}} ] }, { "id": 2, "name": "H", "category": 1, "milestones": [ {{One}} ] } ] } }"""));
        Assert.Throws<ConfigException>(() => Parse(
            """{ "milestones": { "groups": [ { "id": 1, "name": "G", "category": 2 }, { "id": 1, "name": "H", "category": 1 } ] } }"""));
        Assert.Throws<ConfigException>(() => Parse(
            """{ "milestones": { "groups": [ { "id": 1, "name": "G", "category": 2 } ] } }"""));
    }

    [Fact]
    public void Numbers_of_the_group_headers_cannot_be_used()
    {
        Assert.Throws<ConfigException>(() => Parse(Milestone(
            "\"id\": 1000000000, \"description\": \"A\", \"event\": \"wins\", \"goal\": 1, \"coins\": 1")));
        Assert.Throws<ConfigException>(() => Parse(
            """{ "milestones": { "groups": [ { "id": 1000000000, "name": "G", "category": 1 } ] } }"""));
    }

    [Fact]
    public void The_shipped_list_is_about_eight_with_unique_ids_and_known_packs()
    {
        var shipped = HutConfig.Load(Shipped());
        var all = shipped.Milestones.All.ToList();

        Assert.InRange(all.Count, 8, 10);
        Assert.Equal(all.Count, all.Select(m => m.Id).Distinct().Count());
        Assert.All(all, m => Assert.All(m.Packs, id => Assert.NotNull(shipped.Packs.Find(id))));
        Assert.All(all, m => Assert.True(m.Coins > 0 || m.Packs.Count > 0));
    }

    [Fact]
    public void The_shipped_list_says_it_is_our_own()
    {
        var text = File.ReadAllText(Shipped());
        var at = text.IndexOf("\"milestones\": {", StringComparison.Ordinal);

        Assert.True(at > 0);
        Assert.Contains("REQ-026", text[Math.Max(0, at - 1500)..at], StringComparison.Ordinal);
        Assert.Contains("made up", text[Math.Max(0, at - 1500)..at], StringComparison.Ordinal);
    }
}
