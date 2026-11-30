using System.Net;
using System.Net.Sockets;
using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Logging;

namespace Hut.Server.Tests;

public sealed class DispatcherTests : IAsyncLifetime
{
    private const int Limit = 4096;
    private const ushort Known = 9;

    private static readonly TdfStruct Sample = new(
    [
        new TdfField("NAME", new TdfText("abc")),
        new TdfField("NUM", new TdfInteger(300)),
    ]);

    private readonly string _root = Directory.CreateTempSubdirectory("hut-dispatcher-").FullName;
    private readonly List<BlazeRequest> _handled = [];
    private ProtocolLog _log = null!;
    private RawListener _listener = null!;

    public Task InitializeAsync()
    {
        _log = ProtocolLog.Create(_root);
        var config = HutConfig.Parse(
            """
            { "blaze": { "max_packet_bytes": 4096, "handler_error_code": 77,
              "default_reply_error_code": 0, "component_reply_error_codes": { "30": 5 } } }
            """,
            _root).Blaze;
        var handlers = new Dictionary<(ushort Component, ushort Command), BlazeHandler>
        {
            [(Known, 1)] = request =>
            {
                _handled.Add(request);
                return new BlazeReply(Sample);
            },
            [(Known, 2)] = _ => throw new InvalidOperationException("boom in the handler"),
            [(Known, 3)] = _ => new BlazeReply(ErrorCode: 12),
            // A tree that has no byte form: a handler's mistake like any other.
            [(Known, 4)] = _ => new BlazeReply(new TdfStruct([new TdfField("toolong", new TdfInteger(1))])),
        };
        _listener = BlazeListener.Start(
            IPAddress.Loopback, 0, "blaze", _log, new Dispatcher(config, handlers), config.MaxPacketBytes);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _listener.DisposeAsync();
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task A_request_reaches_its_handler_and_gets_its_reply()
    {
        using var client = await Client.ConnectAsync(_listener);

        var reply = await client.AskAsync(Request(Known, 1, 8, Sample));

        var received = Assert.Single(_handled);
        Assert.Equal(8, received.Frame.MessageNumber);
        Assert.Equal(TdfEncoder.Encode(Sample), TdfEncoder.Encode(received.Body));
        Assert.Equal((Known, (ushort)1, 8, FrameKind.Reply), Head(reply));
        Assert.Equal(TdfEncoder.Encode(Sample), reply.Body.ToArray());
        Assert.Equal(0, reply.Metadata.Length);

        var records = await RecordsAsync(r => r.Direction == MessageDirection.Out);
        var inbound = Assert.Single(records, r => r.Component is not null && r.Direction == MessageDirection.In);
        Assert.True(inbound.Handled);
    }

    [Fact]
    public async Task An_unknown_request_gets_the_default_reply_and_an_UNHANDLED_record()
    {
        var request = Request(0x1234, 0x56, 3, Sample);
        using var client = await Client.ConnectAsync(_listener);

        var reply = await client.AskAsync(request);

        Assert.Equal(((ushort)0x1234, (ushort)0x56, 3, FrameKind.Reply), Head(reply));
        Assert.Equal(0, reply.Body.Length);
        Assert.Equal(0, reply.Metadata.Length);

        var records = await RecordsAsync(r => r.Direction == MessageDirection.Out);
        var unhandled = Assert.Single(records, r => !r.Handled);
        Assert.Equal(MessageDirection.In, unhandled.Direction);
        Assert.Equal("blaze", unhandled.Transport);
        Assert.Equal(0x1234, unhandled.Component);
        Assert.Equal(0x56, unhandled.Command);
        Assert.Equal(3, unhandled.MessageNumber);
        Assert.Equal(request.ToBytes(), unhandled.Raw);
        Assert.StartsWith("UNHANDLED request", unhandled.Decoded);
        Assert.Contains("NAME", unhandled.Decoded);
        Assert.Contains("\"abc\"", unhandled.Decoded);
        Assert.Contains("300", unhandled.Decoded);
        var sent = Assert.Single(records, r => r.Direction == MessageDirection.Out);
        Assert.Equal(reply.ToBytes(), sent.Raw);
        Assert.Equal((0x1234, 0x56, 3), (sent.Component, sent.Command, sent.MessageNumber));
    }

    [Fact]
    public async Task A_component_can_have_an_error_as_its_default_reply()
    {
        using var client = await Client.ConnectAsync(_listener);

        var reply = await client.AskAsync(Request(30, 1, 4));

        Assert.Equal(((ushort)30, (ushort)1, 4, FrameKind.ErrorReply), Head(reply));
        Assert.Equal(5, ErrorCode(reply));
        Assert.Equal(0, reply.Body.Length);
    }

    [Fact]
    public async Task The_connection_stays_open_for_further_requests_in_any_pieces()
    {
        using var client = await Client.ConnectAsync(_listener);
        var first = Request(100, 1, 1).ToBytes();
        byte[] both = [.. Request(100, 2, 2).ToBytes(), .. Request(Known, 1, 3).ToBytes()];

        await client.SendAsync(first[..5]);
        await client.SendAsync(first[5..]);
        Assert.Equal(1, (await client.ReceiveAsync()).MessageNumber);
        await client.SendAsync(both);
        Assert.Equal(2, (await client.ReceiveAsync()).MessageNumber);
        Assert.Equal(3, (await client.ReceiveAsync()).MessageNumber);
        Assert.Equal(4, (await client.AskAsync(Request(100, 3, 4))).MessageNumber);
    }

    [Fact]
    public async Task A_keep_alive_ping_is_answered_with_a_ping_reply()
    {
        using var client = await Client.ConnectAsync(_listener);

        var reply = await client.AskAsync(new Frame(0, 0, 5, FrameKind.Ping));

        // The bytes of R-012 section 3.
        Assert.Equal(Convert.FromHexString("00000000000000000000000005A00000"), reply.ToBytes());
        Assert.All(await RecordsAsync(r => r.Direction == MessageDirection.Out), r => Assert.True(r.Handled));
    }

    [Theory]
    [InlineData(FrameKind.Reply)]
    [InlineData(FrameKind.Notification)]
    [InlineData(FrameKind.ErrorReply)]
    [InlineData(FrameKind.PingReply)]
    [InlineData((FrameKind)7)]
    public async Task A_packet_that_is_not_a_request_is_recorded_and_not_answered(FrameKind kind)
    {
        using var client = await Client.ConnectAsync(_listener);

        await client.SendAsync(new Frame(100, 1, 1, kind).ToBytes());

        // The next reply is the one to the next request.
        Assert.Equal(2, (await client.AskAsync(Request(100, 1, 2))).MessageNumber);
        var records = await RecordsAsync(r => r.Direction == MessageDirection.Out);
        Assert.Single(records, r => r.Direction == MessageDirection.Out);
        Assert.Contains(records, r => r.MessageNumber == 1 && !r.Handled);
    }

    [Theory]
    [InlineData(2, "boom in the handler")]
    [InlineData(4, "toolong")]
    public async Task A_handler_that_fails_gives_an_error_reply_and_the_connection_stays_open(
        int command, string logged)
    {
        using var client = await Client.ConnectAsync(_listener);

        var reply = await client.AskAsync(Request(Known, (ushort)command, 6));

        Assert.Equal((Known, (ushort)command, 6, FrameKind.ErrorReply), Head(reply));
        Assert.Equal(77, ErrorCode(reply));
        var records = await RecordsAsync(r => r.Direction == MessageDirection.Out);
        var sent = Assert.Single(records, r => r.Direction == MessageDirection.Out);
        // With the stack (design section 5).
        Assert.Contains(logged, sent.Decoded);
        Assert.Contains("   at ", sent.Decoded);
        Assert.Equal(7, (await client.AskAsync(Request(Known, 1, 7))).MessageNumber);
    }

    [Fact]
    public async Task A_handler_can_answer_with_an_error()
    {
        using var client = await Client.ConnectAsync(_listener);

        var reply = await client.AskAsync(Request(Known, 3, 1));

        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
        Assert.Equal(12, ErrorCode(reply));
    }

    [Theory]
    [InlineData(100, FrameKind.Reply, 0)]
    [InlineData(Known, FrameKind.ErrorReply, 77)]
    public async Task A_body_that_cannot_be_decoded_is_logged_and_answered(int component, FrameKind kind, int error)
    {
        var request = new Frame((ushort)component, 1, 2, FrameKind.Request, Body: new byte[] { 1, 2, 3 });
        using var client = await Client.ConnectAsync(_listener);

        var reply = await client.AskAsync(request);

        Assert.Equal(kind, reply.Kind);
        Assert.Equal(error, ErrorCode(reply));
        Assert.Empty(_handled);
        var records = await RecordsAsync(r => r.Direction == MessageDirection.Out);
        var unhandled = Assert.Single(records, r => !r.Handled);
        Assert.Equal(request.ToBytes(), unhandled.Raw);
        Assert.Contains("TDF at byte", unhandled.Decoded);
        Assert.Equal(3, (await client.AskAsync(Request(100, 1, 3))).MessageNumber);
    }

    [Fact]
    public async Task A_stream_that_cannot_be_read_closes_only_that_connection()
    {
        using var other = await Client.ConnectAsync(_listener);
        using var broken = await Client.ConnectAsync(_listener);
        // A body length far above the limit.
        var bytes = Convert.FromHexString("7FFFFFFF000000090002000000000000");

        await broken.SendAsync(bytes);

        await broken.WaitForEndAsync();
        Assert.Equal(1, (await other.AskAsync(Request(100, 1, 1))).MessageNumber);
        using var later = await Client.ConnectAsync(_listener);
        Assert.Equal(2, (await later.AskAsync(Request(100, 1, 2))).MessageNumber);
        var records = await RecordsAsync(r => !r.Handled && r.Raw.SequenceEqual(bytes));
        Assert.Contains(records, r => !r.Handled && r.Decoded!.Contains($"limit is {Limit}"));
    }

    [Fact]
    public async Task The_start_of_a_packet_that_never_arrives_whole_is_logged()
    {
        var bytes = Request(100, 1, 1, Sample).ToBytes()[..10];
        using (var client = await Client.ConnectAsync(_listener))
        {
            await client.SendAsync(bytes);
        }

        var records = await RecordsAsync(r => r.Decoded == "connection closed");
        var partial = Assert.Single(records, r => r.Raw.Length > 0);
        Assert.Equal(bytes, partial.Raw);
        Assert.False(partial.Handled);
        Assert.Contains("incomplete", partial.Decoded);
    }

    [Fact]
    public async Task Random_bytes_leave_the_server_running()
    {
        var random = new Random(50);
        for (var i = 0; i < 20; i++)
        {
            var noise = new byte[random.Next(1, 3000)];
            random.NextBytes(noise);
            // Short announced lengths, so that packets are cut out of the noise.
            noise.AsSpan(0, Math.Min(noise.Length, 5)).Clear();
            using var client = await Client.ConnectAsync(_listener);
            await client.SendAsync(noise);
        }

        using var last = await Client.ConnectAsync(_listener);
        Assert.Equal(1, (await last.AskAsync(Request(100, 1, 1))).MessageNumber);
    }

    private static Frame Request(ushort component, ushort command, int number, TdfStruct? body = null) =>
        new(component, command, number, FrameKind.Request, Body: body is null ? default : TdfEncoder.Encode(body));

    private static (ushort, ushort, int, FrameKind) Head(Frame frame) =>
        (frame.Component, frame.Command, frame.MessageNumber, frame.Kind);

    // Zero when the packet carries no error code.
    private static long ErrorCode(Frame frame)
    {
        if (frame.Metadata.Length == 0)
        {
            return 0;
        }

        var field = Assert.Single(TdfDecoder.Decode(frame.Metadata.Span).Fields);
        Assert.Equal("ERRC", field.Tag);
        return Assert.IsType<TdfInteger>(field.Value).Value;
    }

    // Waits until a record matches, then returns all of them.
    private async Task<List<ProtocolRecord>> RecordsAsync(Func<ProtocolRecord, bool> awaited)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            var records = ProtocolLog.Read(_log.FilePath).ToList();
            if (records.Any(awaited))
            {
                return records;
            }

            Assert.True(DateTime.UtcNow < deadline, $"Timed out with {records.Count} records in the log.");
            await Task.Delay(20);
        }
    }

    // Plays the game's side of a connection.
    private sealed class Client : IDisposable
    {
        private readonly TcpClient _tcp = new();
        private readonly FrameReader _reader = new(1 << 20);
        private readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(20));

        public static async Task<Client> ConnectAsync(RawListener listener)
        {
            var client = new Client();
            await client._tcp.ConnectAsync(listener.LocalEndPoint, client._timeout.Token);
            return client;
        }

        public async Task SendAsync(byte[] bytes) => await _tcp.GetStream().WriteAsync(bytes, _timeout.Token);

        public async Task<Frame> AskAsync(Frame request)
        {
            await SendAsync(request.ToBytes());
            return await ReceiveAsync();
        }

        public async Task<Frame> ReceiveAsync()
        {
            var buffer = new byte[4096];
            Frame? frame;
            while (_reader.TryRead(out frame) != FrameStatus.Ready)
            {
                var count = await _tcp.GetStream().ReadAsync(buffer, _timeout.Token);
                Assert.True(count > 0, "The server closed the connection.");
                _reader.Append(buffer.AsSpan(0, count));
            }

            return frame!;
        }

        // The server ends the connection without sending anything.
        public async Task WaitForEndAsync()
        {
            try
            {
                Assert.Equal(0, await _tcp.GetStream().ReadAsync(new byte[16], _timeout.Token));
            }
            catch (IOException)
            {
                // Reset instead of closed: also an end.
            }
        }

        public void Dispose()
        {
            _tcp.Dispose();
            _timeout.Dispose();
        }
    }
}
