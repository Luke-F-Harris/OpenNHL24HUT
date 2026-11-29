using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using Hut.Core.Logging;

namespace Hut.Server;

/// <summary>
/// Accepts TCP connections on a loopback port and records them in the protocol log:
/// opened, the first bytes received, closed. It never answers and has no protocol logic.
/// With a handshake (see <see cref="TlsListener"/>), the bytes logged are those after it.
/// </summary>
public sealed class RawListener : IAsyncDisposable
{
    /// <summary>How many bytes of each connection are logged; the rest is read and dropped.</summary>
    public const int MaxLoggedBytes = 4096;

    private static long _lastConnection;

    private readonly TcpListener _listener;
    private readonly string _name;
    private readonly ProtocolLog _log;
    private readonly Func<Stream, CancellationToken, Task<(Stream Stream, string Note)>>? _handshake;
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentDictionary<long, Task> _connections = new();
    private Task _accepting = Task.CompletedTask;

    private RawListener(
        TcpListener listener,
        string name,
        ProtocolLog log,
        Func<Stream, CancellationToken, Task<(Stream Stream, string Note)>>? handshake)
    {
        _handshake = handshake;
        _listener = listener;
        _name = name;
        _log = log;
    }

    public IPEndPoint LocalEndPoint => (IPEndPoint)_listener.LocalEndpoint;

    /// <summary>Binds the port and starts accepting. Throws SocketException if the port is taken.</summary>
    public static RawListener Start(
        IPAddress address,
        int port,
        string name,
        ProtocolLog log,
        Func<Stream, CancellationToken, Task<(Stream Stream, string Note)>>? handshake = null)
    {
        if (!IPAddress.IsLoopback(address))
        {
            throw new ArgumentException($"{address} is not a loopback address (REQ-110).", nameof(address));
        }

        // Exclusive: no other program may share the port.
        var listener = new TcpListener(address, port) { ExclusiveAddressUse = true };
        listener.Start();
        var result = new RawListener(listener, name, log, handshake);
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

            var id = Interlocked.Increment(ref _lastConnection);
            var handling = Task.Run(() => HandleAsync(socket, id));
            _connections[id] = handling;
            _ = handling.ContinueWith(_ => _connections.TryRemove(id, out Task? _), TaskScheduler.Default);
        }
    }

    private async Task HandleAsync(Socket socket, long id)
    {
        var ending = "connection closed";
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
                var buffer = new byte[MaxLoggedBytes];
                var logged = 0;
                int count;
                while ((count = await stream.ReadAsync(buffer, _stop.Token)) > 0)
                {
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
            ending = "connection closed: server stopping";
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
            Log(id, handled: true, [], ending);
        }
        catch (IOException e)
        {
            Console.Error.WriteLine($"{_name}: cannot write the protocol log: {e.Message}");
        }
    }

    // "Handled" is false for received bytes: nothing in the server answers them yet.
    private void Log(long id, bool handled, byte[] raw, string? note = null) =>
        _log.Write(id, MessageDirection.In, _name, handled, raw, note);
}
