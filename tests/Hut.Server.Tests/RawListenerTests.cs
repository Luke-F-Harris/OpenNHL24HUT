using System.Net;
using System.Net.Sockets;
using System.Text;
using Hut.Core.Logging;

namespace Hut.Server.Tests;

public sealed class RawListenerTests : IAsyncLifetime
{
    private readonly string _root = Directory.CreateTempSubdirectory("hut-raw-").FullName;
    private ProtocolLog _log = null!;
    private RawListener _listener = null!;

    public Task InitializeAsync()
    {
        _log = ProtocolLog.Create(_root);
        // Port 0: Windows picks a free port.
        _listener = RawListener.Start(IPAddress.Loopback, 0, "test", _log);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _listener.DisposeAsync();
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Listening_socket_is_bound_to_loopback_only()
    {
        Assert.True(IPAddress.IsLoopback(_listener.LocalEndPoint.Address));
        Assert.NotEqual(0, _listener.LocalEndPoint.Port);
    }

    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("::")]
    [InlineData("192.168.1.20")]
    public void A_non_loopback_address_is_refused(string address)
    {
        var error = Assert.Throws<ArgumentException>(
            () => RawListener.Start(IPAddress.Parse(address), 0, "test", _log));

        Assert.Contains("REQ-110", error.Message);
    }

    [Fact]
    public void A_port_already_in_use_is_refused()
    {
        Assert.Throws<SocketException>(
            () => RawListener.Start(IPAddress.Loopback, _listener.LocalEndPoint.Port, "second", _log));
    }

    [Fact]
    public async Task Bytes_sent_by_a_client_appear_in_the_protocol_log()
    {
        var sent = Encoding.ASCII.GetBytes("hello server");

        await SendAsync(sent);

        var records = await WaitForClosedAsync(1);
        Assert.Equal("connection opened", records[0].Decoded);
        Assert.Equal("connection closed", records[^1].Decoded);
        Assert.All(records, r => Assert.Equal((records[0].Connection, "test"), (r.Connection, r.Transport)));
        Assert.All(records, r => Assert.Equal(MessageDirection.In, r.Direction));
        Assert.Equal(sent, Received(records));
        Assert.All(ProtocolLog.Unhandled(records), r => Assert.NotEmpty(r.Raw));
    }

    [Fact]
    public async Task Bytes_are_logged_while_the_connection_is_still_open()
    {
        using var client = await ConnectAsync();
        await client.GetStream().WriteAsync(new byte[] { 9, 8, 7 });

        var records = await WaitForAsync(all => Received(all).Length == 3);

        Assert.Equal([9, 8, 7], Received(records));
    }

    [Fact]
    public async Task Only_the_first_4_KB_of_a_connection_are_logged()
    {
        var sent = new byte[20_000];
        new Random(2).NextBytes(sent);

        await SendAsync(sent);

        Assert.Equal(sent[..4096], Received(await WaitForClosedAsync(1)));
    }

    [Fact]
    public async Task One_hundred_connections_with_random_bytes_leave_the_server_running()
    {
        await Task.WhenAll(Enumerable.Range(0, 100).Select(async i =>
        {
            var random = new Random(i);
            var bytes = new byte[random.Next(0, 8000)];
            random.NextBytes(bytes);
            using var client = await ConnectAsync();
            await client.GetStream().WriteAsync(bytes);
            if (i % 2 == 0)
            {
                // Closing with no linger drops the connection abruptly (TCP reset).
                client.LingerState = new LingerOption(true, 0);
            }
        }));
        await WaitForClosedAsync(100);

        await SendAsync([42]);

        var records = await WaitForClosedAsync(101);
        var last = records.Max(r => r.Connection);
        Assert.Equal([42], Received(records.Where(r => r.Connection == last)));
    }

    [Fact]
    public async Task Stopping_closes_open_connections_and_logs_it()
    {
        using var client = await ConnectAsync();
        await WaitForAsync(all => all.Count > 0);

        await _listener.DisposeAsync();

        var records = ProtocolLog.Read(_log.FilePath).ToList();
        Assert.StartsWith("connection closed", records[^1].Decoded);
        Assert.Equal(0, await client.GetStream().ReadAsync(new byte[1]));
    }

    private async Task<TcpClient> ConnectAsync()
    {
        var client = new TcpClient();
        await client.ConnectAsync(_listener.LocalEndPoint);
        return client;
    }

    private async Task SendAsync(byte[] bytes)
    {
        using var client = await ConnectAsync();
        await client.GetStream().WriteAsync(bytes);
    }

    private static byte[] Received(IEnumerable<ProtocolRecord> records) =>
        records.SelectMany(r => r.Raw).ToArray();

    private Task<List<ProtocolRecord>> WaitForClosedAsync(int connections) => WaitForAsync(all =>
        all.Count(r => r.Decoded?.StartsWith("connection closed", StringComparison.Ordinal) == true) >= connections);

    private async Task<List<ProtocolRecord>> WaitForAsync(Func<List<ProtocolRecord>, bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            var records = ProtocolLog.Read(_log.FilePath).ToList();
            if (done(records))
            {
                return records;
            }

            Assert.True(DateTime.UtcNow < deadline, $"Timed out with {records.Count} records in the log.");
            await Task.Delay(20);
        }
    }
}
