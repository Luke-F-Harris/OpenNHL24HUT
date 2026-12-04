using Hut.Blaze;

namespace Hut.Server.Tests;

/// <summary>
/// From the setup screen to the start of an offline CPU match (T-131, R-042 section 3), against the
/// group of GameGroupTests: ready, the settings preview and step, the kind of game, the game states,
/// the lookup of the one user without the console account while the match is prepared, and the
/// rivals info. The requests are made up, with the fields of logged ones.
/// </summary>
public sealed partial class GameGroupTests
{
    private const ushort Ready = 230;
    private const ushort Preview = 40;
    private const ushort GameSettings = 120;
    private const ushort GameType = 350;
    private const ushort MatchType = 50;
    private const ushort SoloSettings = 240;
    private const ushort GameStateSet = 440;
    private const ushort Presence = 150;
    private const ushort CardHouse = 2148;
    private const ushort RivalsInfo = 4114;

    private const long ListedOpponent = 2000000101;

    [Fact]
    public void Every_step_from_ready_to_in_game_is_answered_in_the_order_of_the_runs()
    {
        var server = Joined(out var group);
        server.Send(GameSetup, AddController, Controller(group, User, 0));
        var last = 0L;

        foreach (var (command, body) in new (ushort, byte[])[]
        {
            (Ready, ReadyFlag(group, 0, 1)),
            (Ready, ReadyFlag(group, 1, 1)),
            (GameSettings, Settings(group, "1", 0)),
            (GameType, Encode(Field("GRUP", group))),
            (SoloSettings, Solo(group)),
            (GameStateSet, SetState(group, 8)),
            (Presence, SetPresence(group, User, 4)),
        })
        {
            var result = server.Send(GameSetup, command, body);

            var entry = Assert.IsType<TdfStruct>(Assert.Single(Assert.IsType<TdfList>(Value(result.Body(), "GIVL")).Items));
            var version = Number(Message(entry, "VINF"), "VNUM");
            Assert.True(version > last);
            Assert.Equal(group, Number(entry, "GRUP"));
            Assert.Equal($"{version}", Map(Published(result, GameAttributes))["version"]);
            last = version;
        }
    }

    [Theory]
    // TeamSide home 0 is HRFL, the 7th value of GameStateInfo; away 1 is ARFL, the 1st.
    [InlineData(0, "0,0,0,2,1,2,1,0,1,0")]
    [InlineData(1, "1,0,0,2,1,2,0,0,1,0")]
    public void Readying_a_side_sets_its_flag_in_the_game_state_and_unreadying_clears_it(long side, string ready)
    {
        var server = Joined(out var group);

        var set = Map(Published(server.Send(GameSetup, Ready, ReadyFlag(group, side, 1)), GameAttributes));
        var cleared = Map(Published(server.Send(GameSetup, Ready, ReadyFlag(group, side, 0)), GameAttributes));

        Assert.Equal($"{ready},{User},64,0,0,0,0,0", set["gamestateinfo"]);
        Assert.Equal($"0,0,0,2,1,2,0,0,1,0,{User},64,0,0,0,0,0", cleared["gamestateinfo"]);
    }

    [Fact]
    public void The_settings_preview_offers_no_matchmaking_settings()
    {
        var reply = Server().Send(GameSetup, Preview, PreviewRequest(1)).Body();

        AssertTags(reply, "MMJS", "MMPC", "MMSI", "MMSL");
        Assert.Equal((0L, 0L, 1L), (Number(reply, "MMJS"), Number(reply, "MMPC"), Number(reply, "MMSI")));
        var settings = Assert.IsType<TdfList>(Value(reply, "MMSL"));
        Assert.Equal(TdfType.Message, settings.ElementType);
        Assert.Empty(settings.Items);
    }

    [Fact]
    public void The_chosen_values_of_the_preview_come_from_the_settings()
    {
        var server = Server(Setup("\"preview_mmjs\": 3, \"preview_mmpc\": 4, \"preview_mmsi\": 5"));

        var reply = server.Send(GameSetup, Preview, PreviewRequest(1)).Body();

        Assert.Equal((3L, 4L, 5L), (Number(reply, "MMJS"), Number(reply, "MMPC"), Number(reply, "MMSI")));
    }

    [Theory]
    [InlineData("1", 0, "\"1\",[],0")]
    [InlineData("made-up key", 3, "\"made-up key\",[],3")]
    public void The_settings_step_writes_the_requests_key_and_flag(string key, long flag, string written)
    {
        var server = Joined(out var group);

        var result = server.Send(GameSetup, GameSettings, Settings(group, key, flag));

        Assert.Equal(written, Map(Published(result, GameAttributes))["gamesettingsinfo"]);
    }

    [Fact]
    public void The_kind_of_game_is_a_local_one_and_leaves_difficulty_and_period_to_the_player()
    {
        var server = Joined(out var group);

        var result = server.Send(GameSetup, MatchType, WhatKind(group, User, "cpu"));

        var reply = result.Body();
        AssertTags(reply, "ATRL", "MMRL", "MPGT", "MPTH", "MPTL", "SCNR", "TEAM", "XPLY");
        Assert.Empty(Assert.IsType<TdfList>(Value(reply, "ATRL")).Items);
        // PLAY_LOCAL_GAME, and nothing else.
        Assert.Equal([17L], Numbers(reply, "MMRL"));
        Assert.Equal(1, Number(reply, "MPGT"));
        Assert.Equal((0L, 0L, 0L, 0L), (Number(reply, "MPTH"), Number(reply, "MPTL"), Number(reply, "TEAM"), Number(reply, "XPLY")));
        Assert.Equal("", Text(reply, "SCNR"));
        Assert.Empty(result.Notifications ?? []);
    }

    // REQ-054: matchmaking.
    [Theory]
    [InlineData("online")]
    [InlineData("")]
    [InlineData(null)]
    public void Anything_but_play_against_the_cpu_gets_a_defined_failure(string? playType)
    {
        var server = Joined(out var group);

        AssertRefused(server.Send(GameSetup, MatchType, WhatKind(group, User, playType)));
    }

    // REQ-054.
    [Fact]
    public void A_preview_of_another_kind_of_game_gets_a_defined_failure() =>
        AssertRefused(Server().Send(GameSetup, Preview, PreviewRequest(0)));

    [Fact]
    public void Configuring_the_game_and_then_being_in_it_move_the_game_state()
    {
        var server = Joined(out var group);

        var configure = server.Send(GameSetup, GameStateSet, SetState(group, 8));
        var inGame = server.Send(GameSetup, Presence, SetPresence(group, User, 4));

        // GMST is the 4th value of GameStateInfo, PVGS the 13th.
        Assert.Equal($"0,0,0,8,1,2,0,0,1,0,{User},64,2,0,0,0,0", Map(Published(configure, GameAttributes))["gamestateinfo"]);
        Assert.Equal($"0,0,0,9,1,2,0,0,1,0,{User},64,8,0,0,0,0", Map(Published(inGame, GameAttributes))["gamestateinfo"]);
        Assert.Equal("4", Map(Published(inGame, PlayerAttributes))["presencestate"]);
    }

    [Theory]
    // In game before the game is configured, and another presence while it is.
    [InlineData(false, 4L, 2)]
    [InlineData(true, 0L, 8)]
    public void Only_the_presence_in_game_while_configuring_starts_the_match(bool configured, long presence, int state)
    {
        var server = Joined(out var group);
        if (configured)
        {
            server.Send(GameSetup, GameStateSet, SetState(group, 8));
        }

        var result = server.Send(GameSetup, Presence, SetPresence(group, User, presence));

        Assert.Equal($"{presence}", Map(Published(result, PlayerAttributes))["presencestate"]);
        Assert.Equal($"{state}", Map(Published(result, GameAttributes))["gamestateinfo"].Split(',')[3]);
    }

    [Theory]
    [InlineData(Ready)]
    [InlineData(GameSettings)]
    [InlineData(GameType)]
    [InlineData(MatchType)]
    [InlineData(SoloSettings)]
    [InlineData(GameStateSet)]
    [InlineData(Presence)]
    public void A_start_request_without_the_open_group_is_refused(ushort command)
    {
        var server = Joined(out var group);

        AssertRefused(server.Send(GameSetup, command, StartRequest(command, group + 1)));
        server.Send(GameManager, Leave, LeaveRequest(group, User, 8, 0));
        AssertRefused(server.Send(GameSetup, command, StartRequest(command, group)));
    }

    // REQ-054.
    [Theory]
    [InlineData(MatchType)]
    [InlineData(Presence)]
    public void A_start_request_for_another_user_is_refused(ushort command)
    {
        var server = Joined(out var group);

        AssertRefused(server.Send(GameSetup, command, StartRequest(command, group, Other)));
    }

    [Theory]
    [InlineData("a side of neither team")]
    [InlineData("a ready flag of neither value")]
    [InlineData("settings without a key")]
    [InlineData("a state without a number")]
    [InlineData("a presence without a number")]
    public void A_start_request_that_does_not_fit_is_refused(string what)
    {
        var server = Joined(out var group);

        var result = what switch
        {
            "a side of neither team" => server.Send(GameSetup, Ready, ReadyFlag(group, 3, 1)),
            "a ready flag of neither value" => server.Send(GameSetup, Ready, ReadyFlag(group, 0, 2)),
            "settings without a key" => server.Send(
                GameSetup, GameSettings, Encode(new TdfField("GMSI", new TdfStruct([Field("STAF", 0)])), Field("GRUP", group))),
            "a state without a number" => server.Send(GameSetup, GameStateSet, Encode(Field("GRUP", group))),
            _ => server.Send(GameSetup, Presence, Encode(Field("GRUP", group), Field("USRI", User))),
        };

        AssertRefused(result);
    }

    // R-042 section 4: with the console (PSN) account in this reply the game asks PSN for the
    // profile, and gives up.
    [Theory]
    [InlineData("home ready")]
    [InlineData("away ready")]
    [InlineData("configuring")]
    [InlineData("in game")]
    public void While_the_match_is_prepared_the_lookup_carries_no_console_account(string when)
    {
        var server = LoggedIn(Setup("\"user_flags\": 5"), out var group);
        if (when is "home ready" or "away ready")
        {
            server.Send(GameSetup, Ready, ReadyFlag(group, when == "home ready" ? 0 : 1, 1));
        }
        else
        {
            server.Send(GameSetup, GameStateSet, SetState(group, 8));
            if (when == "in game")
            {
                server.Send(GameSetup, Presence, SetPresence(group, User, 4));
            }
        }

        var entry = LookedUp(server);

        AssertTags(entry, "EDAT", "FLGS", "USER");
        Assert.Equal(5, Number(entry, "FLGS"));
        Assert.Empty(Message(entry, "EDAT").Fields);
        var user = Message(entry, "USER");
        AssertTags(user, "ID", "ISPP", "NAME");
        Assert.Equal((User, 1L, "HUTPlayer"), (Number(user, "ID"), Number(user, "ISPP"), Text(user, "NAME")));
        // REQ-054: still nobody else.
        AssertRefused(server.Send(LoginHandlers.UserSessions, LoginHandlers.LookupUsers, Lookup(Other)));
    }

    [Theory]
    [InlineData("setup only")]
    [InlineData("unready again")]
    [InlineData("group left")]
    [InlineData("a new group")]
    public void Otherwise_the_lookup_carries_the_logins_console_account(string when)
    {
        var server = LoggedIn(Setup(""), out var group);
        if (when != "setup only")
        {
            server.Send(GameSetup, Ready, ReadyFlag(group, 0, 1));
        }

        switch (when)
        {
            case "unready again":
                server.Send(GameSetup, Ready, ReadyFlag(group, 0, 0));
                break;
            case "group left":
                server.Send(GameManager, Leave, LeaveRequest(group, User, 8, 0));
                break;
            case "a new group":
                server.CreateGroup();
                break;
        }

        var user = Message(LookedUp(server), "USER");

        AssertTags(user, "AID", "AIDS", "EXID", "ID", "ISPP", "NAME");
        Assert.Equal(ConsoleUser, Number(user, "EXID"));
        Assert.Equal(Printed(PlatformInfo()), Printed(Message(user, "AIDS")));
    }

    [Theory]
    [InlineData(User)]
    [InlineData(ListedOpponent)]
    [InlineData(ListedOpponent + 3)]
    public void The_rivals_info_of_the_one_user_and_of_listed_opponents_is_a_placeholder(long user)
    {
        var reply = Server().Send(CardHouse, RivalsInfo, Encode(Field("USER", user))).Body();

        AssertTags(reply, "DVID", "LOSS", "OTLS", "USER", "WINS");
        Assert.Equal((user, 10L), (Number(reply, "USER"), Number(reply, "DVID")));
        Assert.Equal((0L, 0L, 0L), (Number(reply, "WINS"), Number(reply, "LOSS"), Number(reply, "OTLS")));
    }

    [Fact]
    public void The_chosen_values_of_the_rivals_info_come_from_the_settings()
    {
        var server = Server(Setup(
            "\"rivals_info_division\": 4, \"rivals_info_wins\": 5, \"rivals_info_losses\": 6, \"rivals_info_overtime_losses\": 7"));

        var reply = server.Send(CardHouse, RivalsInfo, Encode(Field("USER", User))).Body();

        Assert.Equal((4L, 5L, 6L, 7L), (Number(reply, "DVID"), Number(reply, "WINS"), Number(reply, "LOSS"), Number(reply, "OTLS")));
    }

    // REQ-054.
    [Theory]
    [InlineData(Other)]
    [InlineData(0L)]
    [InlineData(ListedOpponent - 1)]
    [InlineData(ListedOpponent + 4)]
    public void The_rivals_info_of_anyone_else_gets_a_defined_failure(long user) =>
        AssertRefused(Server().Send(CardHouse, RivalsInfo, Encode(Field("USER", user))));

    private TestServer LoggedIn(Hut.Core.Config.BlazeConfig config, out long group)
    {
        var server = Server(config);
        server.Send(LoginHandlers.Authentication, LoginHandlers.Login, Encode(new TdfField("AIDS", PlatformInfo())));
        group = server.CreateGroup();
        server.Send(GameSetup, JoinGroup, Join(group));
        return server;
    }

    private static TdfStruct LookedUp(TestServer server) => Assert.IsType<TdfStruct>(Assert.Single(Assert.IsType<TdfList>(
        Value(server.Send(LoginHandlers.UserSessions, LoginHandlers.LookupUsers, Lookup(User)).Body(), "ULST")).Items));

    private static byte[] StartRequest(ushort command, long group, long user = User) => command switch
    {
        Ready => ReadyFlag(group, 0, 1),
        GameSettings => Settings(group, "1", 0),
        MatchType => WhatKind(group, user, "cpu"),
        SoloSettings => Solo(group),
        GameStateSet => SetState(group, 8),
        Presence => SetPresence(group, user, 4),
        _ => Encode(Field("GRUP", group)),
    };

    private static byte[] ReadyFlag(long group, long side, long ready) =>
        Encode(Field("GSTI", group), Field("IRDY", ready), Field("TMSD", side));

    private static byte[] PreviewRequest(long gameType) => Encode(
        Field("DBSG", 0), Field("IGWC", 0), Field("MPCT", 1), Field("MPGS", 64), Field("MPGT", gameType), Field("MPLP", 0));

    private static byte[] Settings(long group, string key, long flag) => Encode(
        new TdfField("GMSI", new TdfStruct([Words("GSTK", key), Field("STAF", flag)])),
        Field("GRUP", group));

    private static byte[] WhatKind(long group, long user, string? playType) => Encode(
        Field("GSTI", group),
        Field("MBLZ", user),
        Field("MGCT", 1),
        Field("MGGS", 64),
        new TdfField("MGSV", new TdfList(
            TdfType.Message,
            [
                new TdfStruct([Words("MVSN", "is_gwc"), Words("SVVL", "false")]),
                .. playType is null
                    ? Array.Empty<TdfValue>()
                    : [new TdfStruct([Words("MVSN", "play_type"), Words("SVVL", playType)])],
            ])));

    private static byte[] Solo(long group) => Encode(
        Field("GRUP", group),
        new TdfField("HSTM", new TdfMap(TdfType.Integer, TdfType.Integer, [(new TdfInteger(0), new TdfInteger(1))])));

    private static byte[] SetState(long group, long state) => Encode(Field("GRUP", group), Field("GSTA", state));

    private static byte[] SetPresence(long group, long user, long presence) =>
        Encode(Field("GRUP", group), Field("PRST", presence), Field("USRI", user));
}
