using System.Net;
using System.Net.Sockets;
using System.Text;
using Hut.Core.Config;
using Hut.Core.Logging;

namespace Hut.Server.Tests;

public sealed class RedirectorTests : IAsyncLifetime
{
    private const int BlazePort = 42555;

    // The reply of R-011, "Recommended reply", with the test's port.
    private const string ExpectedBody =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"
        + "<serverinstanceinfo>\n"
        + "  <address member=\"0\">\n"
        + "    <valu>\n"
        + "      <ip>2130706433</ip>\n"
        + "      <port>42555</port>\n"
        + "    </valu>\n"
        + "  </address>\n"
        + "  <secure>0</secure>\n"
        + "</serverinstanceinfo>\n";

    private const string Body =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<serverinstancerequest>\n  <name>test</name>\n</serverinstancerequest>\n";

    private static readonly string Expected =
        "HTTP/1.1 200 OK\r\nContent-Type: application/xml\r\n"
        + $"Content-Length: {ExpectedBody.Length}\r\nConnection: close\r\n\r\n{ExpectedBody}";

    private readonly string _root = Directory.CreateTempSubdirectory("hut-redirector-").FullName;
    private ProtocolLog _log = null!;
    private RawListener _listener = null!;

    public Task InitializeAsync()
    {
        _log = ProtocolLog.Create(_root);
        var redirector = Redirector.FromConfig(Config(Listeners()))!;
        _listener = RawListener.Start(IPAddress.Loopback, 0, "redirector", _log, respond: redirector.Respond);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _listener.DisposeAsync();
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task The_request_is_answered_with_the_Blaze_address_and_port()
    {
        // The client does not hang up first: the server ends the connection after the reply.
        var reply = await ExchangeAsync([Request()], hangUp: false);

        Assert.Equal(Expected, reply);
    }

    [Fact]
    public async Task A_request_arriving_in_pieces_is_answered_once()
    {
        var request = Request();

        var reply = await ExchangeAsync([request[..3], request[3..60], request[60..^5], request[^5..]]);

        Assert.Equal(Expected, reply);
    }

    [Fact]
    public async Task The_request_and_the_reply_are_in_the_protocol_log()
    {
        var request = Request();

        var reply = await ExchangeAsync([request]);

        var records = await WaitForClosedAsync(1);
        Assert.Equal(
            ["connection opened", "getServerInstance request",
                $"getServerInstance reply: Blaze at 127.0.0.1:{BlazePort}, secure off", "connection closed"],
            records.Select(r => r.Decoded));
        Assert.Equal(
            [MessageDirection.In, MessageDirection.In, MessageDirection.Out, MessageDirection.In],
            records.Select(r => r.Direction));
        Assert.Equal(request, records[1].Raw);
        Assert.Equal(reply, Encoding.ASCII.GetString(records[2].Raw));
        Assert.All(records, r => Assert.True(r.Handled));
    }

    [Theory]
    [InlineData("POST /redirector/other HTTP/1.1\r\nContent-Length: 24\r\n\r\n<serverinstancerequest/>")]
    [InlineData("GET /redirector/getServerInstance HTTP/1.1\r\nContent-Length: 24\r\n\r\n<serverinstancerequest/>")]
    [InlineData("POST /redirector/getServerInstance HTTP/1.1\r\n\r\n<serverinstancerequest/>")]
    [InlineData("POST /redirector/getServerInstance HTTP/1.1\r\nContent-Length: -1\r\n\r\nx")]
    [InlineData("POST /redirector/getServerInstance HTTP/1.1\r\nContent-Length: 99999999999\r\n\r\nx")]
    [InlineData("POST /redirector/getServerInstance HTTP/1.1\r\nContent-Length: 1000000\r\n\r\nx")]
    [InlineData("POST /redirector/getServerInstance HTTP/1.1\r\nContent-Length: 1\r\nContent-Length: 2\r\n\r\nxx")]
    [InlineData("POST /redirector/getServerInstance HTTP/1.1\r\nContent-Length: 500\r\n\r\n<serverinstancerequest/>")]
    [InlineData("POST /redirector/getServerInstance HTTP/1.1\r\nContent-Length: 8\r\n\r\nnot xml!")]
    [InlineData("POST /redirector/getServerInstance HTTP/1.1\r\nContent-Length: 8\r\n\r\n<other/>")]
    [InlineData("POST /redirector/getServerInstance HTTP/1.1\r\nContent-Length: 60\r\n\r\n<!DOCTYPE serverinstancerequest []><serverinstancerequest />")]
    [InlineData("hello\r\n\r\n")]
    public async Task A_wrong_or_malformed_request_gets_no_reply_and_the_server_carries_on(string text)
    {
        var sent = Encoding.ASCII.GetBytes(text);

        Assert.Empty(await ExchangeAsync([sent]));

        var records = await WaitForClosedAsync(1);
        Assert.DoesNotContain(records, r => r.Direction == MessageDirection.Out);
        Assert.Equal(sent, records.SelectMany(r => r.Raw));
        Assert.All(records.Where(r => r.Raw.Length > 0), r => Assert.False(r.Handled));
        Assert.Equal(Expected, await ExchangeAsync([Request()]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("POST ")]
    [InlineData("POST /redirector/getServerInstance HTTP/1.1\r\nX: ")]
    public async Task Random_bytes_get_no_reply_and_the_server_carries_on(string start)
    {
        var random = new byte[40_000];
        new Random(44).NextBytes(random);

        Assert.Empty(await ExchangeAsync([Encoding.ASCII.GetBytes(start), random]));

        Assert.DoesNotContain(await WaitForClosedAsync(1), r => r.Direction == MessageDirection.Out);
        Assert.Equal(Expected, await ExchangeAsync([Request()]));
    }

    [Fact]
    public async Task The_listener_speaking_TLS_answers_too()
    {
        // The game's redirector connection is TLS (R-005).
        var path = Path.Combine(_root, "server.pfx");
        using var authority = TlsListenerTests.WriteCertificate(path);
        using var certificate = TlsCertificate.Load(path);
        var redirector = Redirector.FromConfig(Config(Listeners()))!;
        await using var listener = TlsListener.Start(
            IPAddress.Loopback, 0, "redirector", _log, certificate, redirector.Respond);
        using var client = new TcpClient();
        await client.ConnectAsync(listener.LocalEndPoint);
        await using var tls = await TlsListenerTests.AuthenticateAsync(client, authority);

        await tls.WriteAsync(Request());
        using var reply = new MemoryStream();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await tls.CopyToAsync(reply, timeout.Token);

        Assert.Equal(Expected, Encoding.ASCII.GetString(reply.ToArray()));
    }

    [Fact]
    public void The_reply_names_the_configured_address_port_and_secure_setting()
    {
        var config = HutConfig.Parse(
            """
            { "server": { "bind_address": "127.0.0.2", "redirector": { "secure": true }, "listeners": [
              { "name": "redirector", "port": 1 }, { "name": "blaze", "port": 1234, "tls": true } ] } }
            """,
            _root);

        var reply = Encoding.ASCII.GetString(Redirector.FromConfig(config)!.Respond(Request())!.Reply!);

        Assert.Contains("<ip>2130706434</ip>", reply);
        Assert.Contains("<port>1234</port>", reply);
        Assert.Contains("<secure>1</secure>", reply);
    }

    [Fact]
    public void With_send_authority_on_the_reply_holds_our_authority()
    {
        // Longer than one Base64 line, so that a wrapped encoding would show.
        var authority = Enumerable.Range(0, 800).Select(i => (byte)i).ToArray();
        WriteAuthority(authority);

        var reply = Reply(Config(Listeners(), redirector: """{ "send_authority": true }"""));

        // R-019: one child per authority, its text the certificate in Base64 on one line.
        // The certificate is in its text (PEM) form: the running game refused the binary one.
        var pem = "-----BEGIN CERTIFICATE-----\n"
            + string.Concat(Convert.ToBase64String(authority).Chunk(64).Select(line => new string(line) + "\n"))
            + "-----END CERTIFICATE-----\n";
        var body = ExpectedBody.Replace(
            "  <secure>0</secure>\n",
            "  <secure>0</secure>\n  <certificatelist>\n    <entry>"
                + Convert.ToBase64String(Encoding.ASCII.GetBytes(pem)) + "</entry>\n  </certificatelist>\n",
            StringComparison.Ordinal);
        Assert.Equal(
            "HTTP/1.1 200 OK\r\nContent-Type: application/xml\r\n"
                + $"Content-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}",
            reply);
    }

    [Fact]
    public void With_send_authority_off_the_reply_is_as_before()
    {
        WriteAuthority([1, 2, 3]);

        Assert.Equal(Expected, Reply(Config(Listeners(), redirector: """{ "send_authority": false }""")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(4097)]
    public void An_authority_the_game_could_not_take_is_refused(int? length)
    {
        // R-011: the game takes at most 4,096 bytes.
        if (length is { } bytes)
        {
            WriteAuthority(new byte[bytes]);
        }

        var config = Config(Listeners(), redirector: """{ "send_authority": true }""");

        var error = Assert.Throws<ConfigException>(() => Redirector.FromConfig(config));

        Assert.Contains("make-certs.ps1", error.Message);
    }

    [Fact]
    public void Without_a_redirector_listener_there_is_nothing_to_answer() =>
        Assert.Null(Redirector.FromConfig(Config("""{ "name": "test", "port": 1 }""")));

    [Theory]
    [InlineData("127.0.0.1", """{ "name": "redirector", "port": 1 }""", "blaze")]
    [InlineData("::1", """{ "name": "redirector", "port": 1 }, { "name": "blaze", "port": 2 }""", "IPv4")]
    [InlineData("127.0.0.1", """{ "name": "redirector", "port": 1 }, { "name": "blaze", "port": 2, "tls": true }""", "secure")]
    public void A_setup_the_game_could_not_follow_is_refused(string address, string listeners, string named)
    {
        var error = Assert.Throws<ConfigException>(() => Redirector.FromConfig(Config(listeners, address)));

        Assert.Contains(named, error.Message);
    }

    [Fact]
    public void A_Blaze_listener_on_a_non_loopback_address_is_refused() =>
        Assert.Throws<ConfigException>(() => Config(Listeners(), "192.168.1.10"));

    private static string Listeners() =>
        $$"""{ "name": "redirector", "port": 1 }, { "name": "blaze", "port": {{BlazePort}} }""";

    private HutConfig Config(string listeners, string address = "127.0.0.1", string redirector = "{}") =>
        HutConfig.Parse(
            $$"""
            { "server": { "bind_address": "{{address}}", "redirector": {{redirector}},
              "listeners": [ {{listeners}} ] } }
            """,
            _root);

    private static string Reply(HutConfig config) =>
        Encoding.ASCII.GetString(Redirector.FromConfig(config)!.Respond(Request())!.Reply!);

    // Where scripts\make-certs.ps1 puts it, in the test's local data folder.
    private void WriteAuthority(byte[] bytes)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, ".local", "certs")).FullName;
        File.WriteAllBytes(Path.Combine(folder, "ca.cer"), bytes);
    }

    // Headers as the game sends them (protocol.md section 3), with a made-up body.
    private static byte[] Request() => Encoding.ASCII.GetBytes(
        "POST /redirector/getServerInstance HTTP/1.1\r\nHost: redirector.invalid:42230\r\n"
        + "Content-Type: application/xml\r\nContent-Type: application/xml\r\n"
        + $"Content-Length: {Body.Length}\r\nConnection: close\r\n\r\n{Body}");

    // Sends the pieces and returns everything the server sends back.
    private async Task<string> ExchangeAsync(byte[][] pieces, bool hangUp = true)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var client = new TcpClient();
        await client.ConnectAsync(_listener.LocalEndPoint, timeout.Token);
        var stream = client.GetStream();
        foreach (var piece in pieces)
        {
            await stream.WriteAsync(piece, timeout.Token);
            await Task.Delay(10, timeout.Token);
        }

        if (hangUp)
        {
            client.Client.Shutdown(SocketShutdown.Send);
        }

        using var reply = new MemoryStream();
        await stream.CopyToAsync(reply, timeout.Token);
        return Encoding.ASCII.GetString(reply.ToArray());
    }

    private async Task<List<ProtocolRecord>> WaitForClosedAsync(int connections)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            var records = ProtocolLog.Read(_log.FilePath).ToList();
            if (records.Count(r => r.Decoded?.StartsWith("connection closed", StringComparison.Ordinal) == true)
                >= connections)
            {
                return records;
            }

            Assert.True(DateTime.UtcNow < deadline, $"Timed out with {records.Count} records in the log.");
            await Task.Delay(20);
        }
    }
}
