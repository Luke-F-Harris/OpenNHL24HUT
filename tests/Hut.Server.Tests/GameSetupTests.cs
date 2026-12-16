using System.Globalization;
using Hut.Blaze;

namespace Hut.Server.Tests;

/// <summary>
/// The requests of the game setup screen (T-129, R-039 sections 3 and 4) against the group of
/// GameGroupTests, and the user lookup beside them. The requests are made up, with the fields of
/// logged ones; the user numbers of opponents are invented.
/// </summary>
public sealed partial class GameGroupTests
{
    private const ushort GameSetup = 2072;
    private const ushort JoinGroup = 60;
    private const ushort AddController = 70;
    private const ushort ControllerSettings = 80;
    private const ushort JoinSide = 90;
    private const ushort SetTeam = 100;
    private const ushort Validity = 110;
    private const ushort StartingLines = 370;
    private const ushort Challenge = 380;
    private const ushort Strategies = 400;

    private const ushort GameAttributes = 80;
    private const ushort PlayerAttributes = 90;

    private const long Opponent = 2000000901;

    // No team: the values of an empty TeamInfo in a logged request.
    private const string NoTeamInfo = "-1,0,0,-1,0,-1,0,-1";

    [Fact]
    public void Every_setup_request_of_the_run_is_answered_with_a_version_the_attributes_then_publish()
    {
        var server = Server();
        var group = server.CreateGroup();
        var versions = new List<long>();

        // The order of R-039 section 4.
        foreach (var (command, body) in Walk(group))
        {
            var result = server.Send(GameSetup, command, body);

            var reply = result.Body();
            AssertTags(reply, "GIVL");
            var entry = Assert.IsType<TdfStruct>(Assert.Single(Assert.IsType<TdfList>(Value(reply, "GIVL")).Items));
            AssertTags(entry, "GRUP", "VINF");
            Assert.Equal(group, Number(entry, "GRUP"));
            var version = Number(Message(entry, "VINF"), "VNUM");
            var published = Published(result, GameAttributes);
            AssertTags(published, "ATTR", "GID");
            Assert.Equal(group, Number(published, "GID"));
            Assert.Equal(version.ToString(CultureInfo.InvariantCulture), Map(published)["version"]);
            // The group's own attributes stay with them.
            Assert.Equal("OnlineGameSetup_64", Map(published)["NHL_GAMETYPE"]);
            versions.Add(version);
        }

        Assert.Equal(versions.Order().Distinct(), versions);
        Assert.True(versions[0] > 0);
    }

    [Fact]
    public void Joining_publishes_the_game_state_the_empty_teams_and_the_user()
    {
        var server = Server();
        var group = server.CreateGroup();

        var result = server.Send(GameSetup, JoinGroup, Join(group));

        Assert.Equal([PlayerAttributes, GameAttributes], SetupNotifications(result).Select(n => n.Number));
        var game = Map(Published(result, GameAttributes));
        Assert.Equal($"0,0,0,2,1,2,0,0,1,0,{User},64,0,0,0,0,0", game["gamestateinfo"]);
        Assert.Equal((NoTeamInfo, NoTeamInfo), (game["teaminfo_0"], game["teaminfo_1"]));
        var player = Published(result, PlayerAttributes);
        AssertTags(player, "ATTR", "GID", "PID");
        Assert.Equal((group, User), (Number(player, "GID"), Number(player, "PID")));
        Assert.Equal($"\"HUTPlayer\",\"\",{{{NoTeamInfo}}},1,20,\"{ConsoleUser}\",1", Map(player)["userinfo"]);
        Assert.Equal("0", Map(player)["presencestate"]);
        Assert.False(Map(player).ContainsKey("controllersinfo"));
    }

    [Fact]
    public void Adding_the_controller_and_joining_a_side_publish_the_one_controller()
    {
        var server = Joined(out var group);

        var added = server.Send(GameSetup, AddController, Controller(group, User, 0));
        var joined = server.Send(GameSetup, JoinSide, Side(group, User, 1, Team(User, 0)));

        // The 23 values of ControllerInfo in tag order; side 3 is "no side yet".
        Assert.Equal(
            $"{{0,0,0,[],\"HUTPlayer\",\"\",0,1,0,1,1,0,0,20,\"{ConsoleUser}\",0,-1,0,0,3,{User},1,0}}",
            Map(Published(added, PlayerAttributes))["controllersinfo"]);
        var player = Map(Published(joined, PlayerAttributes));
        Assert.Equal(
            $"{{0,0,0,[],\"HUTPlayer\",\"\",0,1,0,1,1,0,0,20,\"{ConsoleUser}\",0,-1,0,0,1,{User},1,0}}",
            player["controllersinfo"]);
        Assert.Equal($"\"HUTPlayer\",\"\",{{-1,0,{User},-1,0,-1,0,-1}},1,20,\"{ConsoleUser}\",1", player["userinfo"]);
        var game = Map(Published(joined, GameAttributes));
        Assert.Equal(($"-1,0,{User},-1,0,-1,0,-1", NoTeamInfo), (game["teaminfo_1"], game["teaminfo_0"]));
    }

    [Fact]
    public void The_team_set_on_a_side_the_challenge_the_lines_and_the_validity_become_attributes()
    {
        var server = Joined(out var group);
        server.Send(GameSetup, AddController, Controller(group, User, 0));

        server.Send(GameSetup, SetTeam, Side(group, User, 0, Team(Opponent, 0)));
        server.Send(GameSetup, Challenge, ChallengeGame(group, 5));
        server.Send(GameSetup, StartingLines, StartLines(group, User, 1, 2, 3));
        var last = server.Send(GameSetup, Validity, Valid(group, 1));

        var game = Map(Published(last, GameAttributes));
        Assert.Equal($"-1,0,{Opponent},-1,0,-1,0,-1", game["teaminfo_0"]);
        Assert.Equal("5", game["challengeinfo"]);
        Assert.Equal("2,3", game["startinglinesinfo_1"]);
        Assert.Equal($"0,0,0,2,1,1,0,0,1,0,{User},64,0,0,0,0,0", game["gamestateinfo"]);
    }

    // T-138 (R-045): the game reads each side's strategies back from the group, as a list of
    // {strategy, value} in the form of its other list attributes.
    [Fact]
    public void The_strategies_set_for_a_side_become_that_sides_attribute()
    {
        var server = Joined(out var group);

        var result = server.Send(GameSetup, Strategies, StrategyList(group, 1, (96, 2), (127, 1)));

        Assert.Equal("{96,2},{127,1}", Map(Published(result, GameAttributes))["strategiesinfo_1"]);
    }

    [Fact]
    public void A_long_strategy_list_is_published_in_pieces()
    {
        var server = Joined(out var group);
        var list = Enumerable.Range(0, 60).Select(n => (100L + n, 1L)).ToArray();

        var game = Map(Published(server.Send(GameSetup, Strategies, StrategyList(group, 0, list)), GameAttributes));

        Assert.Equal(257, game["strategiesinfo_0"].Length);
        Assert.Equal(
            string.Join(',', list.Select(s => $"{{{s.Item1},{s.Item2}}}")),
            game["strategiesinfo_0"] + game["strategiesinfo_0_0"]);
    }

    [Fact]
    public void The_control_settings_are_kept_in_the_controller_and_in_the_next_controller()
    {
        var server = Joined(out var group);
        server.Send(GameSetup, AddController, Controller(group, User, 0));

        var set = server.Send(GameSetup, ControllerSettings, For(ControllerSettings, group, User));

        Assert.Contains("[{92,0}]", Map(Published(set, PlayerAttributes))["controllersinfo"]);

        var other = server.CreateGroup();
        server.Send(GameSetup, JoinGroup, Join(other));
        var added = server.Send(GameSetup, AddController, Controller(other, User, 0));
        Assert.Contains("[{92,0}]", Map(Published(added, PlayerAttributes))["controllersinfo"]);
    }

    [Theory]
    [InlineData(Strategies)]
    public void A_request_that_changes_only_the_version_publishes_only_the_game_attributes(ushort command)
    {
        var server = Joined(out var group);
        server.Send(GameSetup, AddController, Controller(group, User, 0));

        var result = server.Send(GameSetup, command, For(command, group, User));

        Assert.Equal([GameAttributes], SetupNotifications(result).Select(n => n.Number));
    }

    [Fact]
    public void A_value_over_257_characters_is_published_in_pieces_and_old_pieces_are_emptied()
    {
        var server = Server();
        var group = server.CreateGroup();
        var uri = new string('u', 600);

        var first = Map(Published(server.Send(GameSetup, JoinGroup, Join(group, uri)), PlayerAttributes));
        var second = Map(Published(server.Send(GameSetup, JoinGroup, Join(group)), PlayerAttributes));

        var whole = $"\"HUTPlayer\",\"{uri}\",{{{NoTeamInfo}}},1,20,\"{ConsoleUser}\",1";
        Assert.Equal((257, 257), (first["userinfo"].Length, first["userinfo_0"].Length));
        Assert.Equal(whole, first["userinfo"] + first["userinfo_0"] + first["userinfo_1"]);
        Assert.Equal(("", ""), (second["userinfo_0"], second["userinfo_1"]));
    }

    [Fact]
    public void The_chosen_values_of_the_setup_attributes_come_from_the_settings()
    {
        var server = Server(Setup(
            "\"setup_game_state\": 1, \"setup_validity\": 0, \"setup_joinable\": 0, \"presence_state\": 4, \"controller_colour\": 7"));
        var group = server.CreateGroup();

        var joined = server.Send(GameSetup, JoinGroup, Join(group));
        var added = server.Send(GameSetup, AddController, Controller(group, User, 0));

        Assert.Equal($"0,0,0,1,1,0,0,0,0,0,{User},64,0,0,0,0,0", Map(Published(joined, GameAttributes))["gamestateinfo"]);
        Assert.Equal("4", Map(Published(joined, PlayerAttributes))["presencestate"]);
        Assert.Equal(
            $"{{0,7,0,[],\"HUTPlayer\",\"\",0,1,0,1,1,0,0,20,\"{ConsoleUser}\",0,-1,4,0,3,{User},1,0}}",
            Map(Published(added, PlayerAttributes))["controllersinfo"]);
    }

    [Fact]
    public void A_new_group_starts_with_its_own_attributes()
    {
        var server = Joined(out var first);
        server.Send(GameSetup, SetTeam, Side(first, User, 0, Team(Opponent, 0)));
        var second = server.CreateGroup();

        var game = Map(Published(server.Send(GameSetup, Strategies, For(Strategies, second, User)), GameAttributes));

        Assert.False(game.ContainsKey("teaminfo_0"));
        Assert.Equal("1", game["version"]);
    }

    [Theory]
    [InlineData(JoinGroup)]
    [InlineData(AddController)]
    [InlineData(ControllerSettings)]
    [InlineData(JoinSide)]
    [InlineData(SetTeam)]
    [InlineData(Validity)]
    [InlineData(StartingLines)]
    [InlineData(Challenge)]
    [InlineData(Strategies)]
    public void A_setup_request_without_the_open_group_is_refused(ushort command)
    {
        var server = Joined(out var group);
        server.Send(GameSetup, AddController, Controller(group, User, 0));

        AssertRefused(server.Send(GameSetup, command, For(command, group + 1, User)));
        server.Send(GameManager, Leave, LeaveRequest(group, User, 8, 0));
        AssertRefused(server.Send(GameSetup, command, For(command, group, User)));
    }

    // REQ-054.
    [Theory]
    [InlineData(AddController)]
    [InlineData(ControllerSettings)]
    [InlineData(JoinSide)]
    [InlineData(SetTeam)]
    [InlineData(StartingLines)]
    [InlineData(Strategies)]
    public void A_setup_request_for_another_user_is_refused(ushort command)
    {
        var server = Joined(out var group);
        server.Send(GameSetup, AddController, Controller(group, User, 0));

        AssertRefused(server.Send(GameSetup, command, For(command, group, Other)));
    }

    [Theory]
    [InlineData("a second controller")]
    [InlineData("settings without a controller")]
    [InlineData("a side of neither team")]
    [InlineData("a team without its values")]
    [InlineData("a mode not set up")]
    [InlineData("validity before joining")]
    public void A_setup_request_that_does_not_fit_the_one_users_setup_is_refused(string what)
    {
        var server = Server();
        var group = server.CreateGroup();
        if (what is "a second controller" or "a side of neither team" or "a team without its values")
        {
            server.Send(GameSetup, JoinGroup, Join(group));
            server.Send(GameSetup, AddController, Controller(group, User, 0));
        }

        var result = what switch
        {
            "a second controller" => server.Send(GameSetup, AddController, Controller(group, User, 1)),
            "settings without a controller" => server.Send(GameSetup, ControllerSettings, For(ControllerSettings, group, User)),
            "a side of neither team" => server.Send(GameSetup, SetTeam, Side(group, User, 2, Team(Opponent, 0))),
            "a team without its values" => server.Send(GameSetup, SetTeam, Side(group, User, 0, new TdfStruct([Field("CTID", 1)]))),
            "a mode not set up" => server.Send(GameSetup, JoinGroup, Join(group, mode: 81)),
            _ => server.Send(GameSetup, Validity, Valid(group, 2)),
        };

        AssertRefused(result);
    }

    [Theory]
    [InlineData(61)] // onJoinLobbyGroup
    [InlineData(250)] // setHUTPlayAFriendRequirements
    [InlineData(460)] // bootUser
    [InlineData(470)] // kickUnreadyUsers
    [InlineData(640)] // openToSetupMatchmaking
    public void Setup_requests_about_other_players_get_a_defined_failure(ushort command)
    {
        var result = Server(Setup("", defaultError: 0)).Send(GameSetup, command, Encode());

        Assert.True(result.Handled);
        AssertRefused(result);
    }

    [Fact]
    public void Looking_up_the_one_user_answers_that_user_with_the_logins_platform()
    {
        var server = Server(Setup("\"user_flags\": 5"));
        server.Send(LoginHandlers.Authentication, LoginHandlers.Login, Encode(new TdfField("AIDS", PlatformInfo())));

        var reply = server.Send(LoginHandlers.UserSessions, LoginHandlers.LookupUsers, Lookup(User)).Body();

        AssertTags(reply, "ULST");
        var entry = Assert.IsType<TdfStruct>(Assert.Single(Assert.IsType<TdfList>(Value(reply, "ULST")).Items));
        AssertTags(entry, "EDAT", "FLGS", "USER");
        Assert.Equal(5, Number(entry, "FLGS"));
        Assert.Empty(Message(entry, "EDAT").Fields);
        var user = Message(entry, "USER");
        AssertTags(user, "AID", "AIDS", "EXID", "ID", "ISPP", "NAME");
        Assert.Equal(
            (User, Setup("").Login.AccountId, ConsoleUser, 1L),
            (Number(user, "ID"), Number(user, "AID"), Number(user, "EXID"), Number(user, "ISPP")));
        Assert.Equal("HUTPlayer", Text(user, "NAME"));
        Assert.Equal(Printed(PlatformInfo()), Printed(Message(user, "AIDS")));
    }

    [Theory]
    [InlineData(new long[] { Other })]
    [InlineData(new long[] { User, Other })]
    [InlineData(new long[] { 0 })]
    [InlineData(new long[0])]
    public void Looking_up_anyone_else_gets_a_defined_failure(long[] users) => AssertRefused(
        Server(Setup("", defaultError: 0)).Send(LoginHandlers.UserSessions, LoginHandlers.LookupUsers, Lookup(users)));

    private TestServer Joined(out long group)
    {
        var server = Server();
        group = server.CreateGroup();
        server.Send(GameSetup, JoinGroup, Join(group));
        return server;
    }

    private static List<(ushort Command, byte[] Body)> Walk(long group) =>
        new ushort[] { JoinGroup, AddController, ControllerSettings, JoinSide, SetTeam, Challenge, StartingLines, Strategies, Validity }
            .Select(command => (command, For(command, group, User)))
            .ToList();

    private static byte[] For(ushort command, long group, long user) => command switch
    {
        JoinGroup => Join(group),
        AddController => Controller(group, user, 0),
        ControllerSettings => Encode(
            new TdfField("CTST", new TdfList(TdfType.Message, [new TdfStruct([Field("SETI", 92), Field("SETV", 0)])])),
            Field("DVCI", 0),
            Field("GRUP", group),
            Field("USRI", user)),
        JoinSide => Side(group, user, 0, Team(user, 0)),
        SetTeam => Side(group, user, 1, Team(Opponent, 0)),
        Validity => Valid(group, 2),
        StartingLines => StartLines(group, user, 0, 4, 0),
        Challenge => ChallengeGame(group, 1),
        _ => Encode(Field("GRUP", group), Field("SIDE", 0), Field("USRI", user)),
    };

    private static byte[] Join(long group, string uri = "", int mode = 64) => Encode(
        new TdfField("CONT", new TdfStruct([Field("DVCI", -1), Field("SIDE", -1)])),
        Field("GRUP", group),
        new TdfField("INIT", new TdfStruct([new TdfField("ATI", Team(0, 0)), new TdfField("HTI", Team(0, 0))])),
        Field("NGMT", mode),
        new TdfField("USER", new TdfStruct(
        [
            Words("DSPN", ""),
            Words("DSPU", uri),
            new TdfField("FVTI", Team(0, 0)),
            Field("IRQU", 0),
            Field("PLAT", 0),
            Words("POID", ""),
            Field("XPLA", 1),
        ])));

    private static byte[] Controller(long group, long user, long device) => Encode(
        Words("DSPN", ""),
        Words("DSPU", ""),
        Field("DVCI", device),
        Field("GRUP", group),
        Field("IRQU", 0),
        Field("PLAT", 20),
        Words("POID", ConsoleUser.ToString(CultureInfo.InvariantCulture)),
        Field("USRI", user),
        Field("XPLA", 0));

    private static TdfStruct Team(long customTeam, long context) => new(
    [
        Field("AJID", -1), Field("CTCX", context), Field("CTID", customTeam), Field("HJID", -1),
        Field("ICSL", 0), Field("LGID", -1), Field("TGEN", 0), Field("TMID", -1),
    ]);

    private static byte[] Side(long group, long user, long side, TdfStruct team) => Encode(
        Field("DVCI", 0), new TdfField("FVTI", team), Field("GRUP", group), Field("SIDE", side), Field("USRI", user));

    private static byte[] Valid(long group, long state) =>
        Encode(Field("GRUP", group), Field("HOPV", 1), Field("VLDS", state));

    private static byte[] StrategyList(long group, long side, params (long Strategy, long Value)[] list) => Encode(
        Field("GRUP", group),
        Field("SIDE", side),
        new TdfField("STRA", new TdfList(
            TdfType.Message,
            list.Select(s => (TdfValue)new TdfStruct([Field("STRA", s.Strategy), Field("VALU", s.Value)])).ToList())),
        Field("USRI", User));

    private static byte[] StartLines(long group, long user, long side, long defence, long offence) => Encode(
        Field("GRUP", group),
        Field("SIDE", side),
        new TdfField("STRL", new TdfStruct([Field("DEFL", defence), Field("OFFL", offence)])),
        Field("USRI", user));

    private static byte[] ChallengeGame(long group, long challenge) =>
        Encode(new TdfField("CHAL", new TdfStruct([Field("CHAL", challenge)])), Field("GRUP", group));

    private static byte[] Lookup(params long[] users) => Encode(
        Field("LTYP", 0),
        new TdfField("ULST", new TdfList(
            TdfType.Message,
            [.. users.Select(id => (TdfValue)new TdfStruct([Field("ID", id), Words("NAME", "")]))])));

    private static byte[] Encode(params TdfField[] fields) => TdfEncoder.Encode(new TdfStruct(fields));

    private static List<(ushort Number, TdfStruct Body)> SetupNotifications(Dispatched result) =>
        (result.Notifications ?? []).Select(n =>
        {
            Assert.Equal((GameManager, FrameKind.Notification), (n.Frame.Component, n.Frame.Kind));
            return (n.Frame.Command, TdfDecoder.Decode(n.Frame.Body.Span));
        }).ToList();

    private static TdfStruct Published(Dispatched result, ushort number) =>
        Assert.Single(SetupNotifications(result), n => n.Number == number).Body;

    private static Dictionary<string, string> Map(TdfStruct notification) =>
        Assert.IsType<TdfMap>(Value(notification, "ATTR"))
            .Entries.ToDictionary(e => ((TdfText)e.Key).Value, e => ((TdfText)e.Value).Value);
}
