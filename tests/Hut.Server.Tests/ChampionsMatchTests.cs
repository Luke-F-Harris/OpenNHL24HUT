using System.Globalization;
using Hut.Blaze;
using Hut.Core.Champions;
using Hut.Core.Matches;
using Hut.Data;

namespace Hut.Server.Tests;

/// <summary>
/// A Champions match (T-178; R-065, ADR-0012): started the way of a Rivals match, with setup mode 37
/// and game mode 51, counted on the run of T-176 and not on the Rivals ladder. The requests are made
/// up, with the fields of logged ones.
/// </summary>
public sealed partial class GameGroupTests
{
    private const long ChampionsSetup = 37;
    private const long ChampionsMode = 51;

    [Fact]
    public void The_match_type_of_a_champions_setup_has_champions_difficulty_and_period_length()
    {
        using var world = new CatalogWorld();
        var rules = ChampionsConfig.Default with
        {
            Match = ChampionsConfig.Default.Match with { PeriodLength = 7 },
        };
        var server = RivalsServer(world, fromLadder: true, champions: rules);
        var group = CpuMatchGroup(server, ChampionsSetup);
        CpuSide(server, group);

        var reply = server.Send(GameSetup, MatchType, WhatKind(group, User, "cpu")).Body();

        var attributes = Assert.IsType<TdfList>(Value(reply, "ATRL")).Items.Cast<TdfStruct>()
            .ToDictionary(a => Text(a, "NAME"), a => Text(a, "VALU"));
        // Not the ladder's: a new club's division 6 plays at 2, the Rivals settings 5 minutes.
        Assert.Equal(("7", "3"), (attributes["NHL_PeriodLength"], attributes["NHL_SkillLevel"]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Each_mode_takes_its_own_opponent_strength_bonus(bool champions)
    {
        using var world = new CatalogWorld();
        world.Created();
        var whole = Hut.Core.Config.HutConfig.Parse("{}", Path.GetTempPath());
        var asked = new List<string>();
        var opponents = new RivalsOpponents(
            Setup(""), whole.StarterClub, whole.Strength, world.CatalogPath, world.Store, () => 1,
            () => { asked.Add("ladder"); return 0; },
            () => { asked.Add("champions"); return 0; });

        Assert.NotNull(opponents.Make(1, champions));

        Assert.Equal([champions ? "champions" : "ladder"], asked);
    }

    [Theory]
    [InlineData(2, 1, 3600, 1, 0)]
    [InlineData(0, 4, 3600, 0, 1)]
    [InlineData(0, 1, 3792, 0, 1)]
    [InlineData(1, 0, 64, 0, 1)] // quit: the cards show little play
    public void A_champions_result_is_counted_once_on_the_run_and_not_on_the_ladder(
        int goals, int against, int seconds, int wins, int losses)
    {
        using var world = new CatalogWorld();
        var server = ChampionsServer(world);
        PlayChampions(server);
        var id = world.Store.OpenMatch()!.Id;
        Assert.Equal(51, world.Store.OpenMatch()!.Started.Mode);
        Assert.True(world.Store.OpenMatch()!.Started.Ranked);
        var cards = After(goals, against, seconds, goals > against);

        server.Send(CardHouse, ChangePlayers, cards);
        server.Send(CardHouse, ChangePlayers, cards);
        MatchHandlers.SessionBegins(world.Store, server.Ladder, server.Champions);

        AssertRun(server, wins, losses);
        Assert.Empty(world.Store.Load()!.Rivals.Matches);
        Assert.Equal(id, world.Store.Load()!.Matches[^1].Id);
        Assert.Single(Notifications(server.Send(ContentReporter, AfterMatchScreens, Encode())));
        world.Store.Verify();
    }

    [Theory]
    [InlineData("sign-in")]
    [InlineData("next match")]
    [InlineData("quit report")]
    public void A_champions_match_without_cards_is_a_loss_on_the_run_once(string how)
    {
        using var world = new CatalogWorld();
        var server = ChampionsServer(world);
        var game = PlayChampions(server);
        var id = world.Store.OpenMatch()!.Id;

        switch (how)
        {
            case "sign-in":
                MatchHandlers.SessionBegins(world.Store, server.Ladder, server.Champions);
                MatchHandlers.SessionBegins(world.Store, server.Ladder, server.Champions);
                break;
            case "next match":
                // It ends the open one; the new one is still being played.
                server.Send(GameModes, RegisterStart, Registration(game, ChampionsMode));
                break;
            default:
                server.Send(GameModes, MatchRegisterFinish, Encode(Field("ID", id), Field("UID", User)));
                break;
        }

        AssertRun(server, 0, 1);
        Assert.Empty(world.Store.Load()!.Rivals.Matches);
    }

    [Fact]
    public void A_champions_match_without_an_open_run_is_on_no_run_and_not_on_the_ladder()
    {
        using var world = new CatalogWorld();
        var server = RivalsServer(world);
        PlayChampions(server);

        server.Send(CardHouse, ChangePlayers, After(2, 1, 3600, won: true));

        Assert.Null(server.Champions.Standing().Open);
        Assert.Equal(MatchState.Finished, Assert.Single(world.Store.Load()!.Matches).State);
        Assert.Empty(world.Store.Load()!.Rivals.Matches);
    }

    [Theory]
    [InlineData(ChampionsSetup, RivalsMode)]
    [InlineData(RivalsSetup, ChampionsMode)]
    public void A_match_of_the_other_modes_setup_is_refused(long setup, long mode)
    {
        using var world = new CatalogWorld();
        var server = ChampionsServer(world);
        var group = CpuMatchGroup(server, setup);
        CpuSide(server, group);
        var game = Number(server.Send(GameManager, CreateGame, OwnGame(User)).Body(), "GID");
        server.Send(GameSetup, Migrate, MigrateRequest(game, group, User));
        var before = world.Store.Load()!.Matches.Count;

        AssertRefused(server.Send(GameModes, RegisterStart, Registration(game, mode)));

        Assert.Equal(before, world.Store.Load()!.Matches.Count);
        AssertRun(server, 0, 0);
    }

    [Theory]
    [InlineData("another user's game")]
    [InlineData("no CPU side")]
    public void A_champions_game_is_only_made_for_the_one_user_against_the_cpu(string what)
    {
        using var world = new CatalogWorld();
        var server = ChampionsServer(world);
        var group = CpuMatchGroup(server, ChampionsSetup);
        if (what == "another user's game")
        {
            CpuSide(server, group);
        }

        AssertRefused(server.Send(GameManager, CreateGame, what == "no CPU side" ? OwnGame(User) : OwnGame(User, Other)));
    }

    private static void AssertRun(TestServer server, int wins, int losses)
    {
        var run = server.Champions.Standing().Open!;
        Assert.Equal((wins, losses), (run.Wins, run.Losses));
    }

    // A server with a club that has won the Squad Battles matches that open a run.
    private TestServer ChampionsServer(CatalogWorld world)
    {
        var server = RivalsServer(world);
        for (var i = 0; i < ChampionsConfig.Default.QualifyWins; i++)
        {
            world.Store.StartMatch(new NewMatch(
                72, false, new MatchOpponent(1, 9, "Made up", "MU", 80, []), 1, 2, 5, true));
            world.Store.RecordResult(
                new MatchResult($"made up {i}", 1, new MatchScore(2, 1, false, false)), new MatchRewards(1, 1, 1));
        }

        Assert.NotNull(server.Champions.Standing().Open);
        return server;
    }

    // A Champions match from the setup to the registration; the number of the game's own game.
    private static long PlayChampions(TestServer server)
    {
        var group = CpuMatchGroup(server, ChampionsSetup);
        CpuSide(server, group);
        var game = Number(server.Send(GameManager, CreateGame, OwnGame(User)).Body(), "GID");
        server.Send(GameSetup, Migrate, MigrateRequest(game, group, User));
        server.Send(GameModes, RegisterStart, Registration(game, ChampionsMode));
        return game;
    }
}
