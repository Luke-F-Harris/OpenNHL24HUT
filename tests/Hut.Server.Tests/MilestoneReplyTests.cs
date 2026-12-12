using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Milestones;
using Hut.Core.Packs;
using Hut.Data;

namespace Hut.Server.Tests;

/// <summary>The 2168/4 reply with milestones (T-167, REQ-026, R-059).</summary>
public sealed class MilestoneReplyTests : IDisposable
{
    private readonly CatalogWorld world = new();

    private const string Settings = """
        { "milestones": { "groups": [
            { "id": 1, "name": "Career", "category": 1, "milestones": [
                { "id": 11, "description": "Win 3", "event": "wins", "goal": 3, "coins": 500 },
                { "id": 12, "description": "Play 2", "event": "games_played", "goal": 2, "coins": 100, "packs": [11] } ] },
            { "id": 2, "name": "Extra", "category": 4, "milestones": [
                { "id": 21, "description": "Goals", "event": "goals", "goal": 10, "coins": 100 } ] } ] } }
        """;

    public void Dispose() => world.Dispose();

    private Dispatched Ask(string settings = Settings, ClubStore? store = null, bool club = true)
    {
        if (club)
        {
            world.Created();
        }

        var config = HutConfig.Parse(settings, Path.GetTempPath());
        var handlers = ObjectivesHandlers.Create(config.Milestones, config.Packs, store ?? world.Store);
        return new Dispatcher(config.Blaze, handlers).Dispatch(new Frame(2168, 4, 9, FrameKind.Request));
    }

    private static TdfValue Value(TdfStruct message, string tag) => message.Fields.Single(f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static List<TdfStruct> Items(TdfStruct message, string tag) =>
        Assert.IsType<TdfList>(Value(message, tag)).Items.Select(i => Assert.IsType<TdfStruct>(i)).ToList();

    [Fact]
    public void Without_milestones_or_a_club_the_reply_is_an_empty_success()
    {
        var noClub = Ask(club: false);
        Assert.Equal(0, Assert.IsType<Frame>(noClub.Reply).Body.Length);

        var none = Ask("{}");
        Assert.Equal(0, Assert.IsType<Frame>(none.Reply).Body.Length);
    }

    [Fact]
    public void The_groups_are_sent_by_category_with_their_milestones()
    {
        var body = Ask().Body();

        Assert.Equal(["ACHV", "MIL1", "MIL2", "MILE", "OBJ", "PGLV", "PROG", "TOBJ"], body.Fields.Select(f => f.Tag));
        Assert.All(["ACHV", "MIL2", "OBJ", "PROG", "TOBJ"], tag => Assert.Empty(Assert.IsType<TdfList>(Value(body, tag)).Items));
        var career = Assert.Single(Items(body, "MILE"));
        Assert.Equal((1L, "Career", 1L, 0L), (Number(career, "ID"), Text(career, "NAME"), Number(career, "TYPE"), Number(career, "STTE")));
        var extra = Assert.Single(Items(body, "MIL1"));
        Assert.Equal((2L, 4L), (Number(extra, "ID"), Number(extra, "TYPE")));
        var wins = Items(career, "OBJ")[0];
        Assert.Equal(
            (11L, 1L, "Win 3", 3L, 0L, 0L, "+500 COINS", 1L, 1L),
            (Number(wins, "ID"), Number(wins, "GRID"), Text(wins, "DESC"), Number(wins, "GOAL"), Number(wins, "PROG"),
                Number(wins, "CMPL"), Text(wins, "RWD"), Number(wins, "ACTI"), Number(wins, "ENAB")));
    }

    [Fact]
    public void Progress_state_and_a_collected_milestone_come_from_the_club()
    {
        world.Created();
        world.Store.CountMatchForMilestones(1, [new MilestoneIncrement(11, 1, 3), new MilestoneIncrement(12, 2, 2)]);

        var career = Items(Ask(club: false).Body(), "MILE").Single();

        var objectives = Items(career, "OBJ");
        Assert.Equal((1L, 0L), (Number(objectives[0], "PROG"), Number(objectives[0], "CMPL")));
        Assert.Equal((2L, 1L), (Number(objectives[1], "PROG"), Number(objectives[1], "CMPL")));
        Assert.StartsWith("+100 COINS, ", Text(objectives[1], "RWD"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_shown_progress_stops_at_the_goal()
    {
        world.Created();
        world.Store.CountMatchForMilestones(1, [new MilestoneIncrement(12, 7, 2)]);

        var objective = Items(Items(Ask(club: false).Body(), "MILE").Single(), "OBJ")[1];

        Assert.Equal((2L, 2L, 1L), (Number(objective, "PROG"), Number(objective, "GOAL"), Number(objective, "CMPL")));
    }
}
