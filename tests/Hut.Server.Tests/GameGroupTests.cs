using System.Text;
using Hut.Blaze;
using Hut.Core.Config;
using Hut.Data;

namespace Hut.Server.Tests;

/// <summary>
/// The game group of a match's setup (T-128, R-039 sections 1 and 2): the GameManager requests of
/// a group of one user and the notifications after them. The requests are made up, with fields
/// that logged ones have; no game, club or catalog is needed.
/// </summary>
public sealed partial class GameGroupTests : IDisposable
{
    private const ushort GameManager = 4;
    private const ushort Destroy = 2;
    private const ushort CreateFromTemplate = 10;
    private const ushort Finalize = 15;
    private const ushort Leave = 22;
    private const ushort MeshConnected = 65;
    private const ushort MeshDisconnected = 66;
    private const ushort ExternalSession = 177;

    private const long User = 2000000001;
    private const long Other = 2000000077;
    private const long ConsoleUser = 4444;
    private const long FirstNumber = 8100;

    // The test clock: 2030-01-02 00:00:00 UTC in microseconds since 1970.
    private const long Now = 1893542400000000;

    private readonly string root = Directory.CreateTempSubdirectory("hut-group-").FullName;

    public void Dispose() => Directory.Delete(root, recursive: true);

    [Theory]
    [InlineData(64)]
    [InlineData(67)]
    public void Creating_a_group_answers_its_number_and_sends_the_group_setup(int mode)
    {
        var server = Server();

        var result = server.Create(new Template { Mode = mode });

        var reply = result.Body();
        AssertTags(reply, "GID", "JGS");
        Assert.Equal((FirstNumber, 0L), (Number(reply, "GID"), Number(reply, "JGS")));
        var (number, setup) = Assert.Single(Notifications(result));
        Assert.Equal(20, number);
        AssertTags(setup, "GAME", "PROS", "REAS");
        var game = Message(setup, "GAME");
        AssertTags(
            game, "ADMN", "ATTR", "BCPL", "CAP", "CPLY", "CPOV", "CTIM", "GGTY", "GID", "GNAM", "GPVH", "GSET",
            "GSID", "GSTA", "MCAP", "MNCP", "NTOP", "PGID", "PHST", "PRES", "QCAP", "RNFO", "SEED", "TAME",
            "TCAP", "THST", "TIDS", "UUID", "VOIP", "VSTR");
        Assert.Equal((FirstNumber, FirstNumber), (Number(game, "GID"), Number(game, "GSID")));
        // A group (1), still initializing (1), without a network (255) or voice.
        Assert.Equal((1L, 1L, 255L, 0L), (Number(game, "GGTY"), Number(game, "GSTA"), Number(game, "NTOP"), Number(game, "VOIP")));
        Assert.Equal((1L, 1L, 0L), (Number(game, "MCAP"), Number(game, "MNCP"), Number(game, "QCAP")));
        Assert.Equal((0L, 0L, 0L, Now), (Number(game, "PRES"), Number(game, "CPLY"), Number(game, "GSET"), Number(game, "CTIM")));
        Assert.Equal([User], Numbers(game, "ADMN"));
        Assert.Equal([1L, 0, 0, 0], Numbers(game, "CAP"));
        Assert.Equal([1L], Numbers(game, "TCAP"));
        Assert.Equal([65534L], Numbers(game, "TIDS"));
        Assert.Equal([20L], Numbers(game, "BCPL"));
        Assert.Equal([20L], Numbers(game, "CPOV"));
        // The request's own texts.
        Assert.Equal(("Made-up group id", "Made-up group id"), (Text(game, "GNAM"), Text(game, "PGID")));
        Assert.Equal(("Made-up version", "HUTLOCAL"), (Text(game, "VSTR"), Text(game, "TAME")));
        Assert.Equal("00000000-0000-4000-8000-000000008100", Text(game, "UUID"));
        foreach (var tag in new[] { "PHST", "THST" })
        {
            var host = Message(game, tag);
            AssertTags(host, "CONG", "CSID", "HPID", "HSES", "HSLT");
            Assert.Equal((User, User, User), (Number(host, "CONG"), Number(host, "HPID"), Number(host, "HSES")));
            Assert.Equal((0L, 0L), (Number(host, "CSID"), Number(host, "HSLT")));
        }

        var roles = Assert.IsType<TdfMap>(Value(Message(game, "RNFO"), "CRIT"));
        var (role, criteria) = Assert.Single(roles.Entries);
        Assert.Equal("", Assert.IsType<TdfText>(role).Value);
        Assert.Equal(1, Number(Assert.IsType<TdfStruct>(criteria), "RCAP"));
        var reason = Assert.IsType<TdfChoice>(Value(setup, "REAS"));
        Assert.Equal((byte)0, reason.Index);
        Assert.Equal("DLSC", reason.Field!.Tag);
        Assert.Equal(0, Number(Assert.IsType<TdfStruct>(reason.Field.Value), "DCTX"));
    }

    [Fact]
    public void The_group_setup_holds_the_one_player_with_the_requests_address_and_platform()
    {
        var setup = Notifications(Server().Create(new Template()))[0].Body;

        var players = Assert.IsType<TdfList>(Value(setup, "PROS"));
        var player = Assert.IsType<TdfStruct>(Assert.Single(players.Items));
        AssertTags(player, "AIDS", "CONG", "CSID", "EXID", "GID", "NAME", "PID", "PNET", "SID", "SLOT", "STAT", "TIDX", "TIME", "UID");
        Assert.Equal((User, User, User), (Number(player, "PID"), Number(player, "UID"), Number(player, "CONG")));
        Assert.Equal((FirstNumber, ConsoleUser, Now), (Number(player, "GID"), Number(player, "EXID"), Number(player, "TIME")));
        Assert.Equal("MadeUpPlayer", Text(player, "NAME"));
        // Connecting (2), the first slot of the first team.
        Assert.Equal((2L, 0L, 0L), (Number(player, "STAT"), Number(player, "SID"), Number(player, "SLOT")));
        Assert.Equal((0L, 0L), (Number(player, "TIDX"), Number(player, "CSID")));
        Assert.Equal(Printed(PlatformInfo()), Printed(Message(player, "AIDS")));
        Assert.Equal(Printed(Wrap(NetworkAddress())), Printed(Wrap(Value(player, "PNET"))));
    }

    // R-039 section 2: the game leaves a group without the attribute the preAuth setting names.
    [Theory]
    [InlineData(64)]
    [InlineData(67)]
    public void The_group_carries_the_attribute_the_preauth_setting_names(int mode)
    {
        var server = Server(HutConfig.Load(ProjectConfig()).Blaze);

        var preAuth = server.Send(UtilHandlers.Component, UtilHandlers.PreAuth, TdfEncoder.Encode(new TdfStruct([]))).Body();
        var pairs = Assert.IsType<TdfMap>(Value(Message(preAuth, "CONF"), "CONF"));
        var pair = Assert.Single(pairs.Entries, p => ((TdfText)p.Key).Value == "GAMESETUP_MODE_KEY");
        var attributes = Attributes(server.Create(new Template { Mode = mode }));

        Assert.Equal($"OnlineGameSetup_{mode}", attributes[((TdfText)pair.Value).Value]);
    }

    [Fact]
    public void The_groups_attributes_are_the_requests_texts_and_numbers_in_name_order()
    {
        var result = Server().Create(new Template());

        var map = Assert.IsType<TdfMap>(Value(Message(Notifications(result)[0].Body, "GAME"), "ATTR"));
        Assert.Equal((TdfType.Text, TdfType.Text), (map.KeyType, map.ValueType));
        Assert.Equal(
            [
                ("GAMEGROUP_DESCRIPTION", ""), ("mode_type", ""), ("NHL_GAMETYPE", "OnlineGameSetup_64"),
                ("PERSISTED_GAME_ID", "Made-up group id"), ("PLAYER_CAPACITY", "1"), ("PRESENCE_MODE", "0"),
            ],
            map.Entries.Select(e => (((TdfText)e.Key).Value, ((TdfText)e.Value).Value)));
    }

    [Fact]
    public void The_chosen_values_of_the_group_come_from_the_settings()
    {
        var server = Server(Setup(
            "\"template_name\": \"Made-up template\", \"setup_modes\": [81], \"group_seed\": 77, \"group_protocol_version_hash\": 9",
            "\"GAMESETUP_MODE_KEY\": \"MADE_UP_MODE\""));

        var result = server.Create(new Template { Mode = 81, TemplateName = "Made-up template", ModeAttribute = "MADE_UP_MODE" });

        var game = Message(Notifications(result)[0].Body, "GAME");
        Assert.Equal((77L, 9L), (Number(game, "SEED"), Number(game, "GPVH")));
        Assert.Equal("Made-up template", Text(game, "TAME"));
        Assert.Equal("OnlineGameSetup_81", Attributes(result)["MADE_UP_MODE"]);
    }

    [Fact]
    public void The_mesh_report_completes_the_join()
    {
        var server = Server();
        var group = server.CreateGroup();

        var result = server.Send(GameManager, MeshConnected, Mesh(group, User));

        AssertEmptySuccess(result);
        var (number, body) = Assert.Single(Notifications(result));
        AssertJoinCompleted(number, body, group);
    }

    [Fact]
    public void Finalizing_makes_this_pc_the_host_and_the_group_ready()
    {
        var server = Server();
        var group = server.CreateGroup();

        var result = server.Send(GameManager, Finalize, FinalizeRequest(group));

        AssertEmptySuccess(result);
        var sent = Notifications(result);
        Assert.Equal([(ushort)71, (ushort)100, (ushort)30], sent.Select(n => n.Number));
        AssertTags(sent[0].Body, "GID", "PHID", "PHST");
        Assert.Equal((group, User, 0L), (Number(sent[0].Body, "GID"), Number(sent[0].Body, "PHID"), Number(sent[0].Body, "PHST")));
        AssertTags(sent[1].Body, "GID", "GSTA");
        // PRE_GAME.
        Assert.Equal((group, 130L), (Number(sent[1].Body, "GID"), Number(sent[1].Body, "GSTA")));
        AssertJoinCompleted(sent[2].Number, sent[2].Body, group);
    }

    [Fact]
    public void The_external_session_update_is_an_empty_success_each_time()
    {
        var server = Server();
        var group = server.CreateGroup();

        for (var i = 0; i < 3; i++)
        {
            var result = server.Send(GameManager, ExternalSession, SessionUpdate(group, User));

            AssertEmptySuccess(result);
            Assert.Empty(Notifications(result));
        }
    }

    [Theory]
    [InlineData(8L, 0L)]
    [InlineData(6L, 3L)]
    public void Leaving_removes_the_player_and_the_requests_after_it_still_succeed(long reason, long context)
    {
        var server = Server();
        var group = server.CreateGroup();

        var result = server.Send(GameManager, Leave, LeaveRequest(group, User, reason, context));

        AssertEmptySuccess(result);
        var (number, body) = Assert.Single(Notifications(result));
        Assert.Equal(40, number);
        AssertTags(body, "CNTX", "GID", "PID", "REAS");
        Assert.Equal((group, User), (Number(body, "GID"), Number(body, "PID")));
        Assert.Equal((reason, context), (Number(body, "REAS"), Number(body, "CNTX")));
        // R-039 section 1 row 5: the session update and the mesh report follow the leaving.
        AssertEmptySuccess(server.Send(GameManager, ExternalSession, SessionUpdate(group, User)));
        var disconnected = server.Send(GameManager, MeshDisconnected, Mesh(group, 0));
        AssertEmptySuccess(disconnected);
        Assert.Empty(Notifications(disconnected));
        // The group is over: it cannot be set up again.
        AssertRefused(server.Send(GameManager, Finalize, FinalizeRequest(group)));
        AssertRefused(server.Send(GameManager, MeshConnected, Mesh(group, User)));
    }

    [Fact]
    public void Destroying_answers_the_number_and_a_leaving_after_it_still_succeeds()
    {
        var server = Server();
        var group = server.CreateGroup();

        var result = server.Send(GameManager, Destroy, DestroyRequest(group));

        var reply = result.Body();
        AssertTags(reply, "GID");
        Assert.Equal(group, Number(reply, "GID"));
        Assert.Empty(Notifications(result));
        AssertRefused(server.Send(GameManager, Finalize, FinalizeRequest(group)));
        // Seen in the first run of R-039: destroyGame, then leaveGameByGroup.
        AssertEmptySuccess(server.Send(GameManager, Leave, LeaveRequest(group, User, 8, 0)));
    }

    [Fact]
    public void Every_group_gets_a_new_number_also_after_a_server_restart()
    {
        var server = Server();
        var first = server.CreateGroup();
        server.Send(GameManager, Leave, LeaveRequest(first, User, 8, 0));
        var second = server.CreateGroup();
        // Without leaving the second: it is replaced.
        var third = server.CreateGroup();

        var fourth = Server().CreateGroup();

        Assert.Equal([FirstNumber, FirstNumber + 1, FirstNumber + 2, FirstNumber + 3], new[] { first, second, third, fourth });
    }

    [Fact]
    public void A_replaced_group_can_only_be_ended()
    {
        var server = Server();
        var old = server.CreateGroup();
        server.CreateGroup();

        AssertRefused(server.Send(GameManager, MeshConnected, Mesh(old, User)));
        AssertEmptySuccess(server.Send(GameManager, MeshDisconnected, Mesh(old, 0)));
    }

    [Theory]
    [InlineData(Destroy)]
    [InlineData(Finalize)]
    [InlineData(Leave)]
    [InlineData(MeshConnected)]
    [InlineData(MeshDisconnected)]
    [InlineData(ExternalSession)]
    public void A_group_this_server_never_made_is_refused(ushort command)
    {
        var server = Server();
        var group = server.CreateGroup();

        AssertRefused(server.Send(GameManager, command, About(command, group + 1, User)));
    }

    // REQ-054: the group is the one user's own.
    [Theory]
    [InlineData(Leave)]
    [InlineData(MeshConnected)]
    [InlineData(MeshDisconnected)]
    [InlineData(ExternalSession)]
    public void A_request_for_another_player_is_refused(ushort command)
    {
        var server = Server();
        var group = server.CreateGroup();

        AssertRefused(server.Send(GameManager, command, About(command, group, Other)));
    }

    [Theory]
    [InlineData("two players")]
    [InlineData("another user")]
    [InlineData("no player")]
    [InlineData("capacity 2")]
    [InlineData("another template")]
    [InlineData("no mode attribute")]
    [InlineData("a mode not set up")]
    [InlineData("not a game setup")]
    [InlineData("no network address")]
    [InlineData("no platform")]
    [InlineData("no group id")]
    [InlineData("no version")]
    public void A_group_that_is_not_the_one_users_game_setup_is_refused(string what)
    {
        var template = what switch
        {
            "two players" => new Template { Players = [User, Other] },
            "another user" => new Template { Players = [Other] },
            "no player" => new Template { Players = [] },
            "capacity 2" => new Template { Capacity = 2 },
            "another template" => new Template { TemplateName = "Made-up match" },
            "no mode attribute" => new Template { ModeAttribute = "SOMETHING_ELSE" },
            "a mode not set up" => new Template { Mode = 81 },
            "not a game setup" => new Template { ModeValue = "Versus" },
            "no network address" => new Template { Without = "PNET" },
            "no platform" => new Template { Without = "AIDS" },
            "no group id" => new Template { Without = "PERSISTED_GAME_ID" },
            _ => new Template { Without = "GVER" },
        };
        var server = Server();

        AssertRefused(server.Create(template));

        // Nothing was made, and no number was used.
        Assert.Equal(FirstNumber, server.CreateGroup());
    }

    [Fact]
    public void Without_the_preauth_setting_no_group_is_made() =>
        AssertRefused(Server(Setup("", "\"consoleClientId\": \"x\"")).Create(new Template()));

    [Theory]
    [InlineData(1)] // createGame
    [InlineData(9)] // joinGame
    [InlineData(16)] // startMatchmakingScenario
    [InlineData(30)] // joinGameByUserList
    [InlineData(45)] // createOrJoinGame
    [InlineData(50)] // createPseudoGame
    [InlineData(90)] // createTournamentGame
    [InlineData(99)] // getGameListByScenario
    [InlineData(100)] // getGameListSnapshot
    [InlineData(101)] // getGameListSubscription
    [InlineData(112)] // swapPlayers
    public void Matchmaking_and_other_players_games_get_a_defined_failure(ushort command)
    {
        // Also when everything else unknown would be answered with success.
        var settings = Setup("\"refusal_error_code\": 321", defaultError: 0);

        var result = Server(settings).Send(GameManager, command, TdfEncoder.Encode(new TdfStruct([])));

        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
        Assert.Equal(321, Number(TdfDecoder.Decode(reply.Metadata.Span), "ERRC"));
        Assert.Empty(result.Notifications ?? []);
    }

    [Fact]
    public void Nothing_sent_names_a_second_user()
    {
        var server = Server();
        var results = new List<Dispatched> { server.Create(new Template()) };
        var group = Number(results[0].Body(), "GID");
        results.Add(server.Send(GameManager, MeshConnected, Mesh(group, User)));
        results.Add(server.Send(GameManager, Finalize, FinalizeRequest(group)));
        results.Add(server.Send(GameManager, ExternalSession, SessionUpdate(group, User)));
        results.Add(server.Send(GameManager, Leave, LeaveRequest(group, User, 8, 0)));

        var bodies = results.SelectMany(r => Notifications(r).Select(n => n.Body)).ToList();

        var named = bodies.SelectMany(b => Under(b, "ADMN", "CONG", "HPID", "HSES", "PHID", "PID", "UID")).ToList();
        Assert.True(named.Count > 8);
        Assert.All(named, n => Assert.Equal(User, n));
        Assert.Single(Assert.IsType<TdfList>(Value(bodies[0], "PROS")).Items);
        Assert.Single(Numbers(Message(bodies[0], "GAME"), "ADMN"));
    }

    private static void AssertJoinCompleted(ushort number, TdfStruct body, long group)
    {
        Assert.Equal(30, number);
        AssertTags(body, "GID", "PID", "TIME");
        Assert.Equal((group, User, Now), (Number(body, "GID"), Number(body, "PID"), Number(body, "TIME")));
    }

    private TestServer Server(BlazeConfig? config = null)
    {
        config ??= Setup("");
        var numbers = new GroupNumbers(GroupNumbers.PathIn(root), config.MatchSetup.FirstGroupNumber);
        var groups = new GameManagerHandlers.Groups(config, numbers.Next, new Clock());
        return new TestServer(new Dispatcher(
            config,
            UtilHandlers.Create(config, new Clock())
                .Concat(LoginHandlers.Create(config, groups))
                .Concat(CardHouseHandlers.Create(config))
                .Concat(GameSetupHandlers.Create(config, groups))
                .Concat(GameManagerHandlers.Create(groups))
                .ToDictionary()));
    }

    private static BlazeConfig Setup(string matchSetup, string? preAuth = null, int defaultError = 1)
    {
        var first = $"\"first_group_number\": {FirstNumber}";
        var setup = matchSetup.Length == 0 ? first : $"{first}, {matchSetup}";
        var pairs = preAuth is null ? "" : $$""", "pre_auth": { "config": { {{preAuth}} } }""";
        return HutConfig.Parse(
            $$"""{ "blaze": { "default_reply_error_code": {{defaultError}}, "match_setup": { {{setup}} }{{pairs}} } }""",
            Path.GetTempPath()).Blaze;
    }

    private static string ProjectConfig()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        return Path.Combine(folder, "config", "hut.jsonc");
    }

    private sealed class TestServer(
        Dispatcher dispatcher, Clock? clock = null, RivalsLadder? ladder = null, ChampionsRuns? champions = null)
    {
        /// <summary>The Champions runs of such a server.</summary>
        public ChampionsRuns Champions => champions!;

        /// <summary>The ladder of a server with a club (<c>RivalsServer</c>).</summary>
        public RivalsLadder Ladder => ladder!;

        public Dispatched Send(ushort component, ushort command, byte[] body) =>
            dispatcher.Dispatch(new Frame(component, command, 9, FrameKind.Request) { Body = body });

        /// <summary>The game's keep-alive.</summary>
        public Dispatched Ping() => dispatcher.Dispatch(new Frame(0, 0, 0, FrameKind.Ping));

        public void Wait(TimeSpan time) => clock!.Later += time;

        public Dispatched Create(Template template) => Send(GameManager, CreateFromTemplate, template.Bytes());

        public long CreateGroup() => Number(Create(new Template()).Body(), "GID");
    }

    private sealed class Clock : TimeProvider
    {
        public TimeSpan Later { get; set; }

        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(Now * 10) + Later;
    }

    // A made-up createGameTemplate request. Its attributes are generic values (T-111), which our
    // encoder does not write, so that map is put together here.
    private sealed record Template
    {
        public int Mode { get; init; } = 64;

        public string ModeAttribute { get; init; } = "NHL_GAMETYPE";

        public string? ModeValue { get; init; }

        public string TemplateName { get; init; } = "HUTLOCAL";

        public long Capacity { get; init; } = 1;

        public long[] Players { get; init; } = [User];

        /// <summary>The name of one part to leave out.</summary>
        public string Without { get; init; } = "";

        public byte[] Bytes()
        {
            List<TdfField> common = [Field("GGTY", 0)];
            if (Without != "GVER")
            {
                common.Add(Words("GVER", "Made-up version"));
            }

            if (Without != "PNET")
            {
                common.Add(new TdfField("PNET", NetworkAddress()));
            }

            var players = Players.Select(id =>
            {
                List<TdfField> user = [Field("ID", id), Words("NAME", "MadeUpPlayer")];
                if (Without != "AIDS")
                {
                    user.Add(new TdfField("AIDS", PlatformInfo()));
                }

                return (TdfValue)new TdfStruct([new TdfField("USID", new TdfStruct(user))]);
            }).ToList();

            var head = TdfEncoder.Encode(new TdfStruct(
            [
                new TdfField("CGD", new TdfStruct(common)),
                new TdfField("PJD", new TdfStruct([new TdfField("PLDL", new TdfList(TdfType.Message, players))])),
            ]));
            var tail = TdfEncoder.Encode(new TdfStruct([Words("TMPN", TemplateName)]));
            return [.. head, .. Attributes(), .. tail];
        }

        private byte[] Attributes()
        {
            var entries = new List<(string Name, long Type, byte[] Value)>
            {
                ("EXTERNAL_SESSION_CUSTOM_DATA", 9, [2, 0xAB, 0xCD]),
                ("GAMEGROUP_DESCRIPTION", 6, Characters("")),
                (ModeAttribute, 6, Characters(ModeValue ?? $"OnlineGameSetup_{Mode}")),
                ("PERSISTED_GAME_ID", 6, Characters("Made-up group id")),
                ("PLAYER_CAPACITY", 0x15, Encoded(Capacity)),
                ("PRESENCE_MODE", 0xB219C5C1, Encoded(0)),
                // A list of one number.
                ("SA_OVERRIDE_CROSSPLAY_PLATFORMS", 0x51FDDF0D, [0, 1, .. Encoded(20)]),
                ("mode_type", 6, Characters("")),
            };
            entries.RemoveAll(e => e.Name == Without);

            // The field TMPA (its tag packed as four characters of six bits), a map of text to
            // generic values.
            var tag = "TMPA".Aggregate(0, (sum, c) => (sum << 6) | (c - 32));
            List<byte> bytes = [(byte)(tag >> 16), (byte)(tag >> 8), (byte)tag, 5, 1, 12, .. Encoded(entries.Count)];
            foreach (var (name, type, value) in entries)
            {
                bytes.AddRange([.. Characters(name), 1, .. Encoded(type), .. value, 0]);
            }

            return [.. bytes];
        }

        // A number as a message body holds it: that of a field "A", without the four bytes before it.
        private static byte[] Encoded(long value) => TdfEncoder.Encode(new TdfStruct([Field("A", value)]))[4..];

        private static byte[] Characters(string text) =>
            [.. Encoded(Encoding.UTF8.GetByteCount(text) + 1), .. Encoding.UTF8.GetBytes(text), 0];
    }

    private static TdfStruct PlatformInfo() => new(
    [
        new TdfField("EXID", new TdfStruct([Field("PSID", ConsoleUser)])),
        Field("PLAT", 20),
    ]);

    private static TdfChoice NetworkAddress() => new(2, new TdfField("VALU", new TdfStruct(
    [
        new TdfField("INIP", new TdfStruct([Field("IP", 2130706433), Field("PORT", 3000)])),
    ])));

    private static byte[] About(ushort command, long group, long user) => command switch
    {
        Destroy => DestroyRequest(group),
        Finalize => FinalizeRequest(group),
        Leave => LeaveRequest(group, user, 8, 0),
        ExternalSession => SessionUpdate(group, user),
        _ => Mesh(group, user),
    };

    private static byte[] Mesh(long group, long user) => TdfEncoder.Encode(new TdfStruct(
        [Field("FLGS", 0), Field("GID", group), new TdfField("TCG", new TdfObjectId(30722, 2, user))]));

    private static byte[] FinalizeRequest(long group) =>
        TdfEncoder.Encode(new TdfStruct([Field("GID", group), Words("NPSI", "")]));

    private static byte[] SessionUpdate(long group, long user) => TdfEncoder.Encode(new TdfStruct(
    [
        new TdfField("CGAM", new TdfStruct([Field("GGTY", 1), Field("GID", group)])),
        Field("CHNG", 1),
        new TdfField("USER", new TdfStruct([Field("ID", user)])),
    ]));

    private static byte[] LeaveRequest(long group, long user, long reason, long context) => TdfEncoder.Encode(new TdfStruct(
        [Field("CNTX", context), Field("GID", group), Field("PID", user), Field("REAS", reason), Words("SCTX", "")]));

    private static byte[] DestroyRequest(long group) =>
        TdfEncoder.Encode(new TdfStruct([Field("GID", group), Field("REAS", 1)]));

    private static void AssertEmptySuccess(Dispatched result)
    {
        Assert.True(result.Handled, result.Note);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.Reply, reply.Kind);
        Assert.Equal(0, reply.Body.Length);
    }

    private static void AssertRefused(Dispatched result)
    {
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
        Assert.Equal(1, Number(TdfDecoder.Decode(reply.Metadata.Span), "ERRC"));
        Assert.Empty(result.Notifications ?? []);
    }

    private static List<(ushort Number, TdfStruct Body)> Notifications(Dispatched result) =>
        (result.Notifications ?? []).Select(n =>
        {
            Assert.Equal((GameManager, FrameKind.Notification), (n.Frame.Component, n.Frame.Kind));
            return (n.Frame.Command, TdfDecoder.Decode(n.Frame.Body.Span));
        }).ToList();

    private static Dictionary<string, string> Attributes(Dispatched created) =>
        Assert.IsType<TdfMap>(Value(Message(Notifications(created)[0].Body, "GAME"), "ATTR"))
            .Entries.ToDictionary(e => ((TdfText)e.Key).Value, e => ((TdfText)e.Value).Value);

    // Every number found at or inside a field of one of these tags.
    private static IEnumerable<long> Under(TdfValue value, params string[] tags) => value switch
    {
        TdfStruct s => s.Fields.SelectMany(f => tags.Contains(f.Tag) ? AllNumbers(f.Value) : Under(f.Value, tags)),
        TdfList l => l.Items.SelectMany(i => Under(i, tags)),
        TdfMap m => m.Entries.SelectMany(e => Under(e.Value, tags)),
        TdfChoice { Field: { } field } => Under(field.Value, tags),
        _ => [],
    };

    private static IEnumerable<long> AllNumbers(TdfValue value) => value switch
    {
        TdfInteger i => [i.Value],
        TdfList l => l.Items.SelectMany(AllNumbers),
        _ => [],
    };

    private static TdfStruct Wrap(TdfValue value) => new([new TdfField("A", value)]);

    private static string Printed(TdfStruct value) => TdfPrinter.Print(value);

    private static TdfField Field(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfField Words(string tag, string value) => new(tag, new TdfText(value));

    private static void AssertTags(TdfStruct message, params string[] tags) =>
        Assert.Equal(tags.Order(StringComparer.Ordinal), message.Fields.Select(f => f.Tag).Order(StringComparer.Ordinal));

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static IEnumerable<long> Numbers(TdfStruct message, string tag) =>
        Assert.IsType<TdfList>(Value(message, tag)).Items.Select(i => Assert.IsType<TdfInteger>(i).Value).ToList();

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static TdfStruct Message(TdfStruct message, string tag) => Assert.IsType<TdfStruct>(Value(message, tag));
}
