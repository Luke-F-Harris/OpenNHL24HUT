using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Matches;
using Hut.Core.Milestones;
using Hut.Core.Rivals;
using Hut.Data;

namespace Hut.Server.Tests;

/// <summary>
/// The end of a Rivals match (T-151; R-055, ADR-0009 amendment of 2026-12-11): the result from the
/// cards the game sends (CardHouse 406), stored and counted on the ladder once, and then the one
/// message that lets the game leave the match: the local user is removed from the game it made. The
/// requests are made up, with the fields of logged ones.
/// </summary>
public sealed partial class GameGroupTests
{
    private const ushort ChangePlayers = 406;
    private const ushort ContentReporter = 2089;
    private const ushort AfterMatchScreens = 4;
    private const ushort PlayerRemovedNumber = 40;
    private const ushort MatchRegisterFinish = 9;
    private const int Skater = 1;
    private const int Goalie = 5;

    [Theory]
    [InlineData(2, 1, 3600, MatchOutcome.Win, false, 600, LadderResult.Win, 3)]
    [InlineData(0, 4, 3600, MatchOutcome.Loss, false, 300, LadderResult.RegulationLoss, 0)]
    [InlineData(0, 1, 3792, MatchOutcome.OvertimeLoss, true, 400, LadderResult.OvertimeLoss, 1)]
    [InlineData(1, 0, 3850, MatchOutcome.Win, true, 600, LadderResult.Win, 3)]
    public void The_cards_after_a_rivals_match_store_its_result_and_count_it_on_the_ladder(
        int goals, int against, int seconds, MatchOutcome outcome, bool overtime, int reward, LadderResult counted, int points)
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        PlayRivals(server);
        var coins = world.Store.Load()!.Coins;

        var result = server.Send(CardHouse, ChangePlayers, After(goals, against, seconds, outcome == MatchOutcome.Win));

        AssertEmptySuccess(result);
        var club = world.Store.Load()!;
        var match = Assert.Single(club.Matches);
        Assert.Equal((MatchState.Finished, outcome), (match.State, match.Outcome));
        Assert.Equal(new MatchScore(goals, against, overtime, false), match.Score);
        Assert.Equal((long)reward, match.Reward);
        Assert.Equal(coins + reward, club.Coins);
        var standing = world.Store.LadderStanding();
        Assert.Equal(points, standing.Points);
        Assert.Equal(
            counted switch { LadderResult.Win => (1, 0, 0), LadderResult.OvertimeLoss => (0, 0, 1), _ => (0, 1, 0) },
            (standing.Wins, standing.Losses, standing.OvertimeLosses));
        world.Store.Verify();
    }

    [Fact]
    public void A_rivals_match_from_the_cards_adds_to_the_milestones_once()
    {
        using var world = new CatalogWorld();
        var milestones = HutConfig.Parse(
            """
            { "milestones": { "groups": [ { "id": 1, "name": "G", "category": 1, "milestones": [
                { "id": 1, "description": "Win", "event": "wins", "goal": 1, "coins": 100 },
                { "id": 2, "description": "Goals", "event": "goals", "goal": 9, "coins": 100 },
                { "id": 3, "description": "Assists", "event": "assists", "goal": 9, "coins": 100 } ] } ] } }
            """,
            Path.GetTempPath()).Milestones;
        var server = RivalsServer(world, milestones: milestones);
        PlayRivals(server);
        var cards = After(3, 1, 3600, won: true, assists: 4);

        server.Send(CardHouse, ChangePlayers, cards);
        server.Send(CardHouse, ChangePlayers, cards);

        Assert.Equal(
            [(1, 1L, MilestoneState.Complete), (2, 3L, MilestoneState.InProgress), (3, 4L, MilestoneState.InProgress)],
            world.Store.MilestoneProgress().Select(m => (m.MilestoneId, m.Progress, m.State)));
    }

    [Fact]
    public void The_cards_sent_twice_store_and_count_the_result_once()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        PlayRivals(server);
        var cards = After(2, 1, 3600, won: true);
        server.Send(CardHouse, ChangePlayers, cards);
        var first = (world.Store.Load()!.Coins, world.Store.LadderStanding());

        AssertEmptySuccess(server.Send(CardHouse, ChangePlayers, cards));

        Assert.Equal(first, (world.Store.Load()!.Coins, world.Store.LadderStanding()));
        Assert.Single(world.Store.Load()!.Matches);
    }

    [Fact]
    public void The_game_is_told_it_was_removed_only_after_the_match_is_over()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        var game = PlayRivals(server);

        // A pause during the match: the same request, but the match is not over.
        Assert.Empty(Notifications(server.Send(ContentReporter, AfterMatchScreens, Encode())));
        Assert.Empty(Notifications(server.Ping()));
        server.Wait(TimeSpan.FromHours(1));
        Assert.Empty(Notifications(server.Ping()));

        Assert.Empty(Notifications(server.Send(CardHouse, ChangePlayers, After(0, 1, 3600, won: false))));
        // At once is too early: the game then shows "Lost connection" (R-055).
        Assert.Empty(Notifications(server.Ping()));

        var screens = server.Send(ContentReporter, AfterMatchScreens, Encode());

        // The request itself is refused as before; the message follows.
        Assert.Equal(FrameKind.ErrorReply, screens.Reply!.Kind);
        var (number, removed) = Assert.Single(Notifications(screens));
        Assert.Equal(PlayerRemovedNumber, number);
        AssertTags(removed, "CNTX", "GID", "PID", "REAS");
        Assert.Equal(
            (0L, game, User, 0L),
            (Number(removed, "CNTX"), Number(removed, "GID"), Number(removed, "PID"), Number(removed, "REAS")));

        // Once.
        Assert.Empty(Notifications(server.Send(ContentReporter, AfterMatchScreens, Encode())));
        server.Wait(TimeSpan.FromHours(1));
        Assert.Empty(Notifications(server.Ping()));
        // The game then reports its link to that game as gone.
        AssertEmptySuccess(server.Send(GameManager, MeshDisconnected, Mesh(game, 0)));
    }

    [Fact]
    public void Without_the_request_of_the_end_screens_a_later_keep_alive_carries_the_removal()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        var game = PlayRivals(server);
        server.Send(CardHouse, ChangePlayers, After(0, 1, 3600, won: false));

        server.Wait(TimeSpan.FromSeconds(119));
        Assert.Empty(Notifications(server.Ping()));
        server.Wait(TimeSpan.FromSeconds(2));
        var ping = server.Ping();

        Assert.Equal(FrameKind.PingReply, ping.Reply!.Kind);
        var (number, removed) = Assert.Single(Notifications(ping));
        Assert.Equal((PlayerRemovedNumber, game), (number, Number(removed, "GID")));
        Assert.Empty(Notifications(server.Ping()));
    }

    // A quit match sends the same request, with the little that was played (R-054's log).
    [Fact]
    public void Cards_of_a_match_left_early_record_it_as_abandoned_and_count_a_loss()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        PlayRivals(server);
        var coins = world.Store.Load()!.Coins;

        AssertEmptySuccess(server.Send(CardHouse, ChangePlayers, After(1, 0, 64, won: false)));

        var match = Assert.Single(world.Store.Load()!.Matches);
        Assert.Equal((MatchState.Abandoned, MatchOutcome.Loss), (match.State, match.Outcome));
        Assert.Equal(coins, world.Store.Load()!.Coins);
        Assert.Equal((0, 1), (world.Store.LadderStanding().Points, world.Store.LadderStanding().Losses));
        Assert.Single(Notifications(server.Send(ContentReporter, AfterMatchScreens, Encode())));
    }

    [Theory]
    [InlineData("sign-in")]
    [InlineData("next match")]
    [InlineData("quit report")]
    public void A_rivals_match_without_cards_is_counted_as_abandoned_once(string how)
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        var game = PlayRivals(server);
        var id = world.Store.OpenMatch()!.Id;

        switch (how)
        {
            case "sign-in":
                MatchHandlers.SessionBegins(world.Store, server.Ladder);
                MatchHandlers.SessionBegins(world.Store, server.Ladder);
                break;
            case "next match":
                server.Send(GameModes, RegisterStart, Registration(game));
                break;
            default:
                server.Send(GameModes, MatchRegisterFinish, Encode(Field("ID", id), Field("UID", User)));
                break;
        }

        Assert.Equal(MatchState.Abandoned, world.Store.Load()!.Matches[0].State);
        var standing = world.Store.LadderStanding();
        Assert.Equal((0, 1, 0), (standing.Points, standing.Losses, standing.Streak));
    }

    // The server stopped between storing a result and counting it: the next sign-in counts it.
    [Fact]
    public void A_stored_result_that_was_never_counted_is_counted_at_the_next_sign_in()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        PlayRivals(server);
        world.Store.RecordResult(new MatchResult("made up", 0, new MatchScore(3, 1, false, false)), new MatchRewards(1, 1, 1));

        MatchHandlers.SessionBegins(world.Store, server.Ladder);

        Assert.Equal((3, 1), (world.Store.LadderStanding().Points, world.Store.LadderStanding().Wins));
    }

    [Theory]
    [InlineData("another user")]
    [InlineData("no cards")]
    public void Cards_that_cannot_be_read_record_nothing_but_still_end_the_wait(string what)
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        PlayRivals(server);

        var result = server.Send(CardHouse, ChangePlayers, what == "another user"
            ? After(2, 1, 3600, won: true, user: Other)
            : Encode(Field("UID", User)));

        AssertEmptySuccess(result);
        Assert.Equal(MatchState.Started, Assert.Single(world.Store.Load()!.Matches).State);
        Assert.Single(Notifications(server.Send(ContentReporter, AfterMatchScreens, Encode())));
    }

    [Fact]
    public void A_new_setup_drops_a_removal_that_was_not_sent()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        PlayRivals(server);
        server.Send(CardHouse, ChangePlayers, After(0, 1, 3600, won: false));

        RivalsGroup(server);
        server.Wait(TimeSpan.FromHours(1));

        Assert.Empty(Notifications(server.Ping()));
        Assert.Empty(Notifications(server.Send(ContentReporter, AfterMatchScreens, Encode())));
    }

    // A Rivals match from the setup to the registration; the number of the game's own game.
    private static long PlayRivals(TestServer server)
    {
        var group = RivalsGroup(server);
        CpuSide(server, group);
        var game = Number(server.Send(GameManager, CreateGame, OwnGame(User)).Body(), "GID");
        server.Send(GameSetup, Migrate, MigrateRequest(game, group, User));
        server.Send(GameModes, RegisterStart, Registration(game));
        return game;
    }

    // CardHouse 406: the club's cards with their numbers of the match. Two skaters share the goals;
    // the goalie played, the backup did not.
    private static byte[] After(int goals, int against, int seconds, bool won, long user = User, int assists = 0)
    {
        static TdfValue Card(int position, params long[] numbers) => new TdfStruct(
        [
            new TdfField("POSI", new TdfInteger(position)),
            new TdfField("STAT", new TdfList(TdfType.Integer, [.. numbers.Select(n => (TdfValue)new TdfInteger(n))])),
        ]);

        return Encode(
            new TdfField("CARD", new TdfList(
                TdfType.Message,
                [
                    Card(Skater, 1, goals / 2, assists, 0, 0),
                    Card(Skater, 1, goals - (goals / 2), 0, 0, 2),
                    Card(Goalie, 1, won ? 1 : 0, seconds, against, 20),
                    Card(Goalie, 0, 0, 0, 0, 0),
                ])),
            Field("UID", user));
    }
}
