using System.Net;
using System.Net.Sockets;
using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Logging;

namespace Hut.Server.Tests;

public sealed class LoginTests
{
    // The platform data of the game's login request (docs\protocol.md).
    private static readonly TdfStruct Platform = new(
    [
        new TdfField("EXID", new TdfStruct([new TdfField("PSID", new TdfInteger(1_000_000_001))])),
        new TdfField("PLAT", new TdfInteger(20)),
    ]);

    [Fact]
    public void The_login_reply_is_a_success_with_the_four_values_the_game_copies()
    {
        var result = Dispatch(Defaults(), LoginHandlers.Authentication, LoginHandlers.Login);

        Assert.True(result.Handled);
        // R-022: ANON, SESS.PAAI, SPAM, UNDR.
        Assert.Equal(
            ["ANON=0", "SESS.PAAI=0", "SPAM=1", "UNDR=0"],
            Flat(Body(result.Reply!, FrameKind.Reply)));
    }

    [Fact]
    public void After_the_login_reply_come_UserAuthenticated_and_then_UserAdded()
    {
        var result = Dispatch(Defaults(), LoginHandlers.Authentication, LoginHandlers.Login);

        var sent = result.Notifications!;
        Assert.Equal(
            [((ushort)30722, (ushort)8), ((ushort)30722, (ushort)2)],
            sent.Select(n => (n.Frame.Component, n.Frame.Command)));
        Assert.All(sent, n => Assert.Equal(
            (FrameKind.Notification, 0, (byte)3),
            (n.Frame.Kind, n.Frame.MessageNumber, n.Frame.UserIndex)));
    }

    [Fact]
    public void UserAuthenticated_names_the_local_user_with_the_platform_data_of_the_request()
    {
        var result = Dispatch(Defaults(), LoginHandlers.Authentication, LoginHandlers.Login);

        Assert.Equal(
            [
                "AIDS.EXID.PSID=1000000001",
                "AIDS.PLAT=20",
                "BUID=2000000001",
                "DSNM=HUTPlayer",
                "KEY=HUTLOCAL-session-key",
                "PID=2000000002",
                "PLAT=20",
                "UID=2000000003",
                "XREF=1000000001",
            ],
            Flat(Body(result.Notifications![0].Frame, FrameKind.Notification)));
    }

    [Fact]
    public void UserAdded_names_the_same_user_and_holds_extended_data()
    {
        var result = Dispatch(Defaults(), LoginHandlers.Authentication, LoginHandlers.Login);

        var body = Body(result.Notifications![1].Frame, FrameKind.Notification);
        // R-022: the game stores DATA for the user in USER; without it the login does not finish.
        Assert.IsType<TdfStruct>(body.Fields.Single(f => f.Tag == "DATA").Value);
        Assert.Equal(
            [
                "USER.AID=2000000003",
                "USER.AIDS.EXID.PSID=1000000001",
                "USER.AIDS.PLAT=20",
                "USER.EXID=1000000001",
                "USER.ID=2000000001",
                "USER.ISPP=1",
                "USER.NAME=HUTPlayer",
            ],
            Flat(body));
    }

    [Fact]
    public void A_login_request_without_platform_data_is_answered_without_it()
    {
        var result = Dispatcher(Defaults()).Dispatch(new Frame(
            LoginHandlers.Authentication, LoginHandlers.Login, 8, FrameKind.Request));

        Assert.True(result.Handled);
        var body = Body(result.Notifications![0].Frame, FrameKind.Notification);
        Assert.DoesNotContain(body.Fields, f => f.Tag is "AIDS" or "PLAT" or "XREF");
    }

    [Fact]
    public void The_postAuth_reply_holds_the_user_options_with_telemetry_off()
    {
        var result = Dispatch(Defaults(), UtilHandlers.Component, LoginHandlers.PostAuth);

        Assert.True(result.Handled);
        Assert.Null(result.Notifications);
        // TELEMETRY_OPT_OUT is 0; no telemetry or ticker server is named.
        Assert.Equal(
            ["UROP.TMOP=0", "UROP.UID=2000000001"],
            Flat(Body(result.Reply!, FrameKind.Reply)));
    }

    [Fact]
    public void The_configured_user_is_sent()
    {
        var config = HutConfig.Parse(
            """
            { "blaze": { "login": { "blaze_id": 11, "persona_id": 12, "account_id": 13,
              "display_name": "me", "session_key": "key" } } }
            """,
            Path.GetTempPath()).Blaze;

        var result = Dispatch(config, LoginHandlers.Authentication, LoginHandlers.Login);

        var fields = Flat(Body(result.Notifications![0].Frame, FrameKind.Notification));
        Assert.All(["BUID=11", "PID=12", "UID=13", "DSNM=me", "KEY=key"], f => Assert.Contains(f, fields));
    }

    [Theory]
    [InlineData("""{ "blaze_id": 0 }""", "blaze.login.blaze_id")]
    [InlineData("""{ "persona_id": -1 }""", "blaze.login.persona_id")]
    [InlineData("""{ "account_id": "1" }""", "blaze.login.account_id")]
    [InlineData("""{ "display_name": "" }""", "blaze.login.display_name")]
    [InlineData("""{ "session_key": "" }""", "blaze.login.session_key")]
    [InlineData("""{ "session_key": "0123456789012345678901234567890123" }""", "blaze.login.session_key")]
    public void A_wrong_login_setting_is_refused_by_name(string login, string named)
    {
        var error = Assert.Throws<ConfigException>(
            () => HutConfig.Parse($$"""{ "blaze": { "login": {{login}} } }""", Path.GetTempPath()));

        Assert.Contains(named, error.Message);
    }

    [Fact]
    public void The_settings_file_of_the_project_holds_the_default_user()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var file = HutConfig.Load(Path.Combine(folder, "config", "hut.jsonc")).Blaze.Login;

        Assert.Equal(Defaults().Login, file);
    }

    [Fact]
    public async Task On_a_connection_the_reply_and_the_notifications_arrive_in_order_and_are_logged()
    {
        var root = Directory.CreateTempSubdirectory("hut-login-").FullName;
        try
        {
            var config = Defaults();
            using var log = ProtocolLog.Create(root);
            await using var listener = BlazeListener.Start(
                IPAddress.Loopback, 0, "blaze", log, Dispatcher(config), config.MaxPacketBytes);
            using var client = new TcpClient();
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await client.ConnectAsync(listener.LocalEndPoint, limit.Token);
            var stream = client.GetStream();

            await stream.WriteAsync(Request().ToBytes(), limit.Token);
            var reader = new FrameReader(config.MaxPacketBytes);
            var frames = new List<Frame>();
            var buffer = new byte[4096];
            while (frames.Count < 3)
            {
                var count = await stream.ReadAsync(buffer, limit.Token);
                Assert.NotEqual(0, count);
                reader.Append(buffer.AsSpan(0, count));
                while (reader.TryRead(out var frame) == FrameStatus.Ready)
                {
                    frames.Add(frame!);
                }
            }

            Assert.Equal(
                [FrameKind.Reply, FrameKind.Notification, FrameKind.Notification],
                frames.Select(f => f.Kind));
            // The last record may be written just after the client has its bytes.
            List<ProtocolRecord> sent;
            do
            {
                await Task.Delay(10, limit.Token);
                sent = [.. ProtocolLog.Read(log.FilePath)
                    .Where(r => r.Direction == MessageDirection.Out && r.Raw.Length > 0)];
            }
            while (sent.Count < 3);

            Assert.Equal(frames.Select(f => f.ToBytes()), sent.Select(r => r.Raw));
            Assert.StartsWith("notification UserAuthenticated", sent[1].Decoded);
            Assert.StartsWith("notification UserAdded", sent[2].Decoded);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static BlazeConfig Defaults() => HutConfig.Parse("{}", Path.GetTempPath()).Blaze;

    private static Dispatcher Dispatcher(BlazeConfig config) => new(config, LoginHandlers.Create(config));

    private static Frame Request() => new(
        LoginHandlers.Authentication, LoginHandlers.Login, 8, FrameKind.Request, 3)
    {
        Body = TdfEncoder.Encode(new TdfStruct([new TdfField("AIDS", Platform)])),
    };

    private static Dispatched Dispatch(BlazeConfig config, ushort component, ushort command) =>
        Dispatcher(config).Dispatch(
            component == LoginHandlers.Authentication
                ? Request()
                : new Frame(component, command, 9, FrameKind.Request));

    // Decoded from the packet's bytes, as the game would read them.
    private static TdfStruct Body(Frame frame, FrameKind kind)
    {
        Assert.Equal(kind, frame.Kind);
        return TdfDecoder.Decode(frame.Body.Span);
    }

    // Every number and text in a message as "TAG.TAG=value", in the order of the bytes.
    private static List<string> Flat(TdfStruct message, string prefix = "") =>
    [
        .. message.Fields.SelectMany(f => f.Value switch
        {
            TdfStruct inner => Flat(inner, $"{prefix}{f.Tag}."),
            TdfInteger number => [$"{prefix}{f.Tag}={number.Value}"],
            TdfText text => [$"{prefix}{f.Tag}={text.Value}"],
            _ => new List<string> { $"{prefix}{f.Tag}=?" },
        }),
    ];
}
