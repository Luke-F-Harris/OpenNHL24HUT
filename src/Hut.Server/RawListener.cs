using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using Hut.Core.Logging;

namespace Hut.Server;

/// <summary>Everything said on one connection, by a protocol that does its own logging.</summary>
public delegate Task Conversation(Stream stream, long connection, CancellationToken stop);

/// <summary>
/// Accepts TCP connections on a loopback port and records them in the protocol log:
/// opened, the first bytes received, closed. It has no protocol logic of its own: it
/// answers only through a <see cref="Responder"/>, once, and then ends the connection.
/// With a <see cref="Conversation"/> (see <see cref="BlazeListener"/>), that reads,
/// logs and answers instead, until it returns.
/// With a handshake (see <see cref="TlsListener"/>), the bytes logged are those after it.
/// </summary>
public sealed class RawListener : IAsyncDisposable
{
    /// <summary>How many bytes of each connection are logged; the rest is read and dropped.</summary>
    public const int MaxLoggedBytes = 4096;

    // How long the client gets to hang up after a reply before the server does.
    private static readonly TimeSpan Linger = TimeSpan.FromSeconds(5);

    private static long _lastConnection;

    private readonly TcpListener _listener;
    private readonly string _name;
    private readonly ProtocolLog _log;
    private readonly Func<Stream, CancellationToken, Task<(Stream Stream, string Note)>>? _handshake;
    private readonly Responder? _respond;
    private readonly Conversation? _conversation;
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentDictionary<long, Task> _connections = new();
    private Task _accepting = Task.CompletedTask;

    private RawListener(
        TcpListener listener,
        string name,
        ProtocolLog log,
        Func<Stream, CancellationToken, Task<(Stream Stream, string Note)>>? handshake,
        Responder? respond,
        Conversation? conversation)
    {
        _conversation = conversation;
        _handshake = handshake;
        _respond = respond;
        _listener = listener;
        _name = name;
        _log = log;
    }

    /// <summary>The next connection number of the protocol log, shared by all listeners.</summary>
    public static long NextConnection() => Interlocked.Increment(ref _lastConnection);

    public IPEndPoint LocalEndPoint => (IPEndPoint)_listener.LocalEndpoint;

    /// <summary>Binds the port and starts accepting. Throws SocketException if the port is taken.</summary>
    public static RawListener Start(
        IPAddress address,
        int port,
        string name,
        ProtocolLog log,
        Func<Stream, CancellationToken, Task<(Stream Stream, string Note)>>? handshake = null,
        Responder? respond = null,
        Conversation? conversation = null)
    {
        if (!IPAddress.IsLoopback(address))
        {
            throw new ArgumentException($"{address} is not a loopback address (REQ-110).", nameof(address));
        }

        // Exclusive: no other program may share the port.
        var listener = new TcpListener(address, port) { ExclusiveAddressUse = true };
        listener.Start();
        var result = new RawListener(listener, name, log, handshake, respond, conversation);
        result._accepting = result.AcceptAsync();
        return result;
    }

    /// <summary>Stops accepting, closes open connections and waits until they are logged.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_stop.IsCancellationRequested)
        {
            return;
        }

        await _stop.CancelAsync();
        await _accepting;
        _listener.Stop();
        await Task.WhenAll(_connections.Values);
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            Socket socket;
            try
            {
                socket = await _listener.AcceptSocketAsync(_stop.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException e)
            {
                // One failed accept must not end the server (REQ-103).
                Console.Error.WriteLine($"{_name}: accept failed: {e.Message}");
                await Task.Delay(100);
                continue;
            }

            var id = NextConnection();
            var handling = Task.Run(() => HandleAsync(socket, id));
            _connections[id] = handling;
            _ = handling.ContinueWith(_ => _connections.TryRemove(id, out Task? _), TaskScheduler.Default);
        }
    }

    private async Task HandleAsync(Socket socket, long id)
    {
        var ending = "connection closed";
        // With a responder: the bytes received until it has decided what they are.
        var undecided = _respond is null ? null : new MemoryStream();
        try
        {
            await using (var network = new NetworkStream(socket, ownsSocket: true))
            {
                Log(id, handled: true, [], "connection opened");
                Stream stream = network;
                if (_handshake is not null)
                {
                    try
                    {
                        (stream, var note) = await _handshake(network, _stop.Token);
                        Log(id, handled: true, [], note);
                    }
                    catch (Exception e) when (e is AuthenticationException or IOException)
                    {
                        Log(id, handled: true, [], $"connection closed: TLS handshake failed: {e.Message}");
                        return;
                    }
                }

                await using var decrypted = stream;
                if (_conversation is not null)
                {
                    await _conversation(stream, id, _stop.Token);
                }

                var buffer = new byte[MaxLoggedBytes];
                var logged = 0;
                int count;
                using var reading = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                while (_conversation is null && (count = await stream.ReadAsync(buffer, reading.Token)) > 0)
                {
                    if (undecided is not null)
                    {
                        undecided.Write(buffer, 0, count);
                        var received = undecided.ToArray();
                        if (_respond!(received) is not { } verdict)
                        {
                            continue;
                        }

                        undecided = null;
                        logged = received.Length;
                        Log(id, handled: verdict.Reply is not null, received, verdict.RequestNote);
                        if (verdict.Reply is not null)
                        {
                            await SendAsync(socket, stream, verdict.Reply);
                            _log.Write(id, MessageDirection.Out, _name, true, verdict.Reply, verdict.ReplyNote);
                            reading.CancelAfter(Linger);
                        }

                        continue;
                    }

                    var keep = Math.Min(count, MaxLoggedBytes - logged);
                    if (keep > 0)
                    {
                        Log(id, handled: false, buffer[..keep]);
                        logged += keep;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            ending = _stop.IsCancellationRequested ? "connection closed: server stopping" : "connection closed";
        }
        catch (IOException e) when (e.InnerException is SocketException socketError)
        {
            ending = $"connection closed: {socketError.SocketErrorCode}";
        }
        catch (Exception e)
        {
            ending = "connection closed: error";
            Console.Error.WriteLine($"{_name}: connection {id}: {e}");
        }

        try
        {
            if (undecided is { Length: > 0 })
            {
                Log(id, handled: false, undecided.ToArray(), "no reply: the request did not arrive whole");
            }

            Log(id, handled: true, [], ending);
        }
        catch (IOException e)
        {
            Console.Error.WriteLine($"{_name}: cannot write the protocol log: {e.Message}");
        }
    }

    // Sends the reply and says that nothing more will come.
    private async Task SendAsync(Socket socket, Stream stream, byte[] reply)
    {
        await stream.WriteAsync(reply, _stop.Token);
        if (stream is SslStream tls)
        {
            await tls.ShutdownAsync();
        }

        socket.Shutdown(SocketShutdown.Send);
    }

    // "Handled" is false for received bytes that got no answer.
    private void Log(long id, bool handled, byte[] raw, string? note = null) =>
        _log.Write(id, MessageDirection.In, _name, handled, raw, note);
}
