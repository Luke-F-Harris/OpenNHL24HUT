using System.Net;
using System.Net.Sockets;
using System.Text;
using Hut.Core.Config;
using Hut.Core.Logging;

namespace Hut.Server.Tests;

public sealed class SportsSignInTests : IDisposable
{
    private const string Address = "https://127.0.0.1:42230";

    // R-024 section 4: the eight headers the game needs. The body is not read.
    private const string Expected =
        "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n"
        + "EASW-Token: HUTLOCAL-sports-token\r\n"
        + "EASW-Token-Version: HUTLOCAL-token-version\r\n"
        + "EASW-Token-Expiry-Time: 2592000000000\r\n"
        + "EASW-Nucleus-Persona: 2000000002\r\n"
        + "EASW-Nucleus-Display-Name: HUTPlayer\r\n"
        + "EASW-Nucleus-User: 2000000003\r\n"
        + "EASW-Userid: 2000000001\r\n"
        + "EASW-Session: HUTLOCAL-sports-session\r\n\r\n";

    private readonly string _root = Directory.CreateTempSubdirectory("hut-sports-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void The_request_is_answered_with_the_eight_headers_of_R024()
    {
        var verdict = SignIn().Respond(Request())!;

        Assert.Equal(Expected, Encoding.ASCII.GetString(verdict.Reply!));
    }

    [Fact]
    public void The_reply_holds_the_configured_values()
    {
        var config = Config(
            """
            "blaze": { "login": { "blaze_id": 11, "persona_id": 12, "account_id": 13, "display_name": "Other One" } },
            "sports_sign_in": { "token": "t", "token_version": "v", "session": "s", "token_lifetime_seconds": 600 }
            """);

        var reply = Encoding.ASCII.GetString(
            SportsSignIn.FromConfig(config, Client(Address))!.Respond(Request())!.Reply!);

        foreach (var header in new[]
        {
            "EASW-Token: t", "EASW-Token-Version: v", "EASW-Session: s", "EASW-Token-Expiry-Time: 600000000",
            "EASW-Userid: 11", "EASW-Nucleus-Persona: 12", "EASW-Nucleus-User: 13",
            "EASW-Nucleus-Display-Name: Other One",
        })
        {
            Assert.Contains($"\r\n{header}\r\n", reply);
        }
    }

    [Fact]
    public void The_notes_do_not_repeat_the_access_token()
    {
        var verdict = SignIn().Respond(Request())!;

        Assert.Equal("EA Sports sign-in request", verdict.RequestNote);
        Assert.Equal("EA Sports sign-in reply: local placeholder values", verdict.ReplyNote);
    }

    [Fact]
    public void A_request_not_yet_whole_is_waited_for()
    {
        var signIn = SignIn();
        var request = Request();

        // Through the listener's responder: the start is that of the redirector request too.
        var respond = signIn.Before(_ => throw new InvalidOperationException("not for the sign-in"));
        foreach (var length in new[] { 1, 5, 10, 30, request.Length - 1 })
        {
            Assert.Null(respond(request.AsSpan(0, length)));
        }
    }

    [Theory]
    [InlineData("POST /nv2/other HTTP/1.1\r\n\r\n")]
    [InlineData("POST /nv2/authx?accesstoken=a HTTP/1.1\r\n\r\n")]
    [InlineData("POST /nv2/auth\r\n\r\n")]
    [InlineData("POST  /nv2/auth HTTP/1.1\r\n\r\n")]
    [InlineData("POST /nv2/auth HTTP/1.1 extra\r\n\r\n")]
    [InlineData("GET /nv2/auth HTTP/1.1\r\n\r\n")]
    public void Any_other_request_gets_no_reply(string text)
    {
        var verdict = SignIn().Respond(Encoding.ASCII.GetBytes(text))!;

        Assert.Null(verdict.Reply);
        Assert.StartsWith("no reply: ", verdict.RequestNote);
    }

    [Fact]
    public void Headers_without_an_end_are_given_up()
    {
        var endless = Encoding.ASCII.GetBytes("POST /nv2/auth HTTP/1.1\r\nX: " + new string('a', 20_000));

        Assert.Null(SignIn().Respond(endless)!.Reply);
    }

    [Fact]
    public async Task The_redirector_listener_answers_both_requests_over_TLS()
    {
        // R-024 "Consequences": one listener for the redirector and the sign-in.
        var path = Path.Combine(_root, "server.pfx");
        using var authority = TlsListenerTests.WriteCertificate(path);
        using var certificate = TlsCertificate.Load(path);
        using var log = ProtocolLog.Create(_root);
        var config = Config();
        var respond = SportsSignIn.FromConfig(config, Client(Address))!
            .Before(Redirector.FromConfig(config)!.Respond);
        await using var listener = TlsListener.Start(
            IPAddress.Loopback, 0, "redirector", log, certificate, respond);

        Assert.Equal(Expected, await Exchange(Request()));
        const string Body = "<serverinstancerequest/>";
        Assert.Contains("<serverinstanceinfo>", await Exchange(Encoding.ASCII.GetBytes(
            $"POST /redirector/getServerInstance HTTP/1.1\r\nContent-Length: {Body.Length}\r\n\r\n{Body}")));

        async Task<string> Exchange(byte[] request)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            using var client = new TcpClient();
            await client.ConnectAsync(listener.LocalEndPoint, timeout.Token);
            await using var tls = await TlsListenerTests.AuthenticateAsync(client, authority);
            await tls.WriteAsync(request, timeout.Token);
            using var reply = new MemoryStream();
            await tls.CopyToAsync(reply, timeout.Token);
            return Encoding.ASCII.GetString(reply.ToArray());
        }
    }

    [Theory]
    [InlineData(Address)]
    [InlineData(Address + "/")]
    [InlineData("HTTPS://127.0.0.1:42230")]
    public void The_address_of_the_redirector_listener_is_taken(string address) =>
        Assert.NotNull(SportsSignIn.FromConfig(Config(), Client(address)));

    [Theory]
    [InlineData("https://example.invalid:42230")]
    [InlineData("https://192.168.1.10:42230")]
    [InlineData("https://localhost:42230")]
    [InlineData("https://127.0.0.1:42231")]
    [InlineData("https://127.0.0.1")]
    [InlineData("http://127.0.0.1:42230")]
    [InlineData("127.0.0.1:42230")]
    [InlineData("https://127.0.0.1:42230@example.invalid")]
    [InlineData("https://127.0.0.1:42230.example.invalid")]
    [InlineData("https://127.0.0.1:42230/other")]
    [InlineData("https://127.0.0.1:42230//")]
    [InlineData("https://127.0.0.1:42230\\")]
    [InlineData(" ")]
    public void An_address_that_is_not_the_listener_on_this_PC_is_refused(string address)
    {
        var error = Assert.Throws<ConfigException>(() => SportsSignIn.FromConfig(Config(), Client(address)));

        Assert.Contains("CTS_AUTH_SERVER", error.Message);
        Assert.Contains(Address, error.Message);
    }

    [Fact]
    public void An_address_without_a_product_code_is_refused()
    {
        // R-024 section 1: the game does not ask without one.
        var error = Assert.Throws<ConfigException>(() => SportsSignIn.FromConfig(Config(), Client(Address, sku: "")));

        Assert.Contains("CTS_SKU", error.Message);
    }

    [Fact]
    public void An_address_without_a_redirector_listener_is_refused()
    {
        var config = HutConfig.Parse("""{ "server": { "listeners": [ { "name": "test", "port": 1 } ] } }""", _root);

        Assert.Throws<ConfigException>(() => SportsSignIn.FromConfig(config, Client(Address)));
    }

    [Fact]
    public void Without_an_address_there_is_nothing_to_answer()
    {
        Assert.Null(SportsSignIn.FromConfig(Config(), ClientConfig.Empty));
        Assert.Null(SportsSignIn.FromConfig(Config(), Client("")));
    }

    [Theory]
    [InlineData("""{ "token": "" }""", "token")]
    [InlineData("""{ "token": "a%41" }""", "token")]
    [InlineData("""{ "token_version": "a\r\nX: 1" }""", "token_version")]
    [InlineData("""{ "session": " " }""", "session")]
    [InlineData("""{ "session": "é" }""", "session")]
    [InlineData("""{ "token_lifetime_seconds": 599 }""", "token_lifetime_seconds")]
    public void A_value_that_cannot_go_in_a_header_is_refused(string section, string named)
    {
        var error = Assert.Throws<ConfigException>(() => Config($"\"sports_sign_in\": {section}"));

        Assert.Contains(named, error.Message);
    }

    [Fact]
    public void A_display_name_that_cannot_go_in_a_header_is_refused()
    {
        var config = Config("""
            "blaze": { "login": { "display_name": "a\r\nb" } }
            """);

        var error = Assert.Throws<ConfigException>(() => SportsSignIn.FromConfig(config, Client(Address)));

        Assert.Contains("display_name", error.Message);
    }

    [Fact]
    public void The_project_settings_point_the_game_at_a_loopback_address_that_is_answered()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var config = HutConfig.Load(Path.Combine(folder, "config", "hut.jsonc"));
        var client = ClientConfig.Load(Path.Combine(folder, "config", ClientConfig.FileName));

        var address = new Uri(client.Sections["NHL_CTS_CONNECTION"]["CTS_AUTH_SERVER"]);
        Assert.True(IPAddress.IsLoopback(IPAddress.Parse(address.Host)));
        var verdict = SportsSignIn.FromConfig(config, client)!.Respond(Request())!;
        Assert.Equal(Expected, Encoding.ASCII.GetString(verdict.Reply!));
    }

    private SportsSignIn SignIn() => SportsSignIn.FromConfig(Config(), Client(Address))!;

    private HutConfig Config(string? more = null) => HutConfig.Parse(
        $$"""
        { "server": { "listeners": [
            { "name": "redirector", "port": 42230, "tls": true }, { "name": "blaze", "port": 42127 } ] }
          {{(more is null ? "" : ", " + more)}} }
        """,
        _root);

    private static ClientConfig Client(string address, string sku = "HUTLOCAL-sku") => new(
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["NHL_CTS_CONNECTION"] = new Dictionary<string, string>
            {
                ["CTS_AUTH_SERVER"] = address,
                ["CTS_SKU"] = sku,
            },
        });

    // The shape the running game sent (R-024 "Follow-up"), with a made-up access token.
    private static byte[] Request() => Encoding.ASCII.GetBytes(
        "POST /nv2/auth?accesstoken=made-up&locale=en_US&skuid=HUTLOCAL-sku HTTP/1.1\r\n"
        + "Content-Type: text/html;charset=UTF-8\r\nConnection: close\r\nContent-Length: 0\r\n"
        + "Host: 127.0.0.1:42230\r\n\r\n");
}
