using System.Net;
using System.Net.Sockets;
using System.Text;
using Hut.Core.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Connections.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core.Features;
using Microsoft.AspNetCore.Server.Kestrel.Transport.Sockets;
using Microsoft.Extensions.DependencyInjection;

namespace Hut.Server;

/// <summary>A successful reply: the framed message and the protocol log's note on it.</summary>
public sealed record GrpcReply(byte[] Frame, string Note);

/// <summary>Answers one method. Gets the request as it arrived, framing included.</summary>
public delegate GrpcReply GrpcHandler(byte[] request);

/// <summary>A reply to a web request that is not gRPC: a status and where to go next.</summary>
public sealed record WebReply(int Status, string Location);

/// <summary>Answers a web request that is not gRPC, or returns null for one it does not.</summary>
public delegate WebReply? WebHandler(HttpRequest request);

/// <summary>
/// A listener on a loopback port (ADR-0010) for gRPC and, since R-021, other web
/// requests: HTTP/2 or HTTP/1.1 over TLS on ASP.NET Core's web server. It records
/// connections and requests in the protocol log. A request nothing handles is marked
/// UNHANDLED and answered with the gRPC status for "not implemented", or, when it is
/// not gRPC, with "not found".
/// </summary>
public sealed class GrpcListener : IAsyncDisposable
{
    /// <summary>The listener in server.listeners that this class serves.</summary>
    public const string AccountListenerName = "account";

    // The gRPC status codes "OK" and "unimplemented".
    private const string Ok = "0";
    private const string Unimplemented = "12";

    // The game's request is a few hundred bytes (R-019); a longer one than this is refused.
    private const int MaxRequestBytes = 64 * 1024;

    // How long open connections get to end when the server stops.
    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(1);

    // What a connection carries with it: its number in the protocol log, and whether the
    // handshake succeeded.
    private static readonly object ConnectionKey = new();
    private static readonly object HandshakeKey = new();

    private readonly WebApplication _app;
    private bool _disposed;

    private GrpcListener(WebApplication app, IPEndPoint localEndPoint)
    {
        _app = app;
        LocalEndPoint = localEndPoint;
    }

    public IPEndPoint LocalEndPoint { get; }

    /// <summary>Binds the port and starts accepting. Throws IOException if the port is taken.</summary>
    public static async Task<GrpcListener> StartAsync(
        IPAddress address,
        int port,
        string name,
        ProtocolLog log,
        TlsCertificate certificate,
        IReadOnlyDictionary<string, GrpcHandler>? handlers = null,
        WebHandler? web = null)
    {
        if (!IPAddress.IsLoopback(address))
        {
            throw new ArgumentException($"{address} is not a loopback address (REQ-110).", nameof(address));
        }

        // An empty builder reads no settings from files or the environment, so nothing but
        // the code below decides where the server listens.
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        // Exclusive: no other program may share the port.
        builder.Services.Configure<SocketTransportOptions>(o => o.CreateBoundListenSocket = BindExclusively);
        ListenOptions? bound = null;
        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            kestrel.Limits.MaxRequestBodySize = MaxRequestBytes;
            kestrel.Listen(address, port, listen =>
            {
                bound = listen;
                // HTTP/2 for gRPC; HTTP/1.1 for the game's web request (R-021).
                listen.Protocols = HttpProtocols.Http1AndHttp2;
                // Around TLS: sees every connection, also one whose handshake fails.
                listen.Use(next => connection => RecordAsync(next, connection, name, log));
                listen.UseHttps(certificate.Certificate);
                // Inside TLS: reached only when the handshake succeeded.
                listen.Use(next => connection => RecordHandshakeAsync(next, connection, name, log));
            });
        });
        var app = builder.Build();
        handlers ??= new Dictionary<string, GrpcHandler>();
        app.Run(context =>
            context.Request.ContentType?.StartsWith("application/grpc", StringComparison.Ordinal) == true
                ? AnswerAsync(context, name, log, handlers)
                : AnswerWebAsync(context, name, log, web));
        try
        {
            await app.StartAsync();
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }

        return new GrpcListener(app, bound!.IPEndPoint!);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        using var grace = new CancellationTokenSource(Grace);
        await _app.StopAsync(grace.Token);
        await _app.DisposeAsync();
    }

    private static Socket BindExclusively(EndPoint endPoint)
    {
        var socket = new Socket(endPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
        {
            ExclusiveAddressUse = true,
        };
        try
        {
            socket.Bind(endPoint);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static async Task RecordAsync(
        ConnectionDelegate next, ConnectionContext connection, string name, ProtocolLog log)
    {
        var id = RawListener.NextConnection();
        connection.Items[ConnectionKey] = id;
        log.Write(id, MessageDirection.In, name, true, [], "connection opened");
        try
        {
            await next(connection);
        }
        finally
        {
            var ending = connection.Items.ContainsKey(HandshakeKey)
                ? "connection closed"
                : "connection closed: TLS handshake failed";
            log.Write(id, MessageDirection.In, name, true, [], ending);
        }
    }

    private static Task RecordHandshakeAsync(
        ConnectionDelegate next, ConnectionContext connection, string name, ProtocolLog log)
    {
        connection.Items[HandshakeKey] = true;
        var tls = connection.Features.Get<ITlsHandshakeFeature>()!;
        var protocol = connection.Features.Get<ITlsApplicationProtocolFeature>()!.ApplicationProtocol;
        // A client may offer no protocol at all; HTTP/1.1 is then what it gets.
        var agreed = protocol.IsEmpty ? "no ALPN" : Encoding.ASCII.GetString(protocol.Span);
        log.Write(
            (long)connection.Items[ConnectionKey]!,
            MessageDirection.In,
            name,
            true,
            [],
            $"TLS handshake complete ({tls.Protocol}, {agreed})");
        return next(connection);
    }

    private static async Task AnswerAsync(
        HttpContext context, string name, ProtocolLog log, IReadOnlyDictionary<string, GrpcHandler> handlers)
    {
        var request = context.Request;
        var (id, bytes, headers) = await ReadAsync(context);
        var handler = HttpMethods.IsPost(request.Method)
            ? handlers.GetValueOrDefault(request.Path.Value ?? "")
            : null;
        log.Write(
            id,
            MessageDirection.In,
            name,
            handler is not null,
            bytes[..Math.Min(bytes.Length, RawListener.MaxLoggedBytes)],
            $"{(handler is null ? "UNHANDLED " : "")}gRPC request {request.Method} {request.Path} "
                + $"({bytes.Length} bytes); {headers}");

        var response = context.Response;
        response.StatusCode = StatusCodes.Status200OK;
        response.ContentType = "application/grpc";
        if (handler is null)
        {
            // A reply without a message: the status goes with the headers ("trailers only").
            response.Headers["grpc-status"] = Unimplemented;
            log.Write(id, MessageDirection.Out, name, true, [], "gRPC reply: status 12 (unimplemented)");
        }
        else
        {
            var reply = handler(bytes);
            log.Write(id, MessageDirection.Out, name, true, reply.Frame, $"gRPC reply: {reply.Note}, status 0");
            await response.Body.WriteAsync(reply.Frame, context.RequestAborted);
            // After the message, in the trailers.
            response.AppendTrailer("grpc-status", Ok);
        }

        await response.CompleteAsync();
    }

    private static async Task AnswerWebAsync(HttpContext context, string name, ProtocolLog log, WebHandler? web)
    {
        var request = context.Request;
        var (id, bytes, headers) = await ReadAsync(context);
        var reply = web?.Invoke(request);
        log.Write(
            id,
            MessageDirection.In,
            name,
            reply is not null,
            bytes[..Math.Min(bytes.Length, RawListener.MaxLoggedBytes)],
            $"{(reply is null ? "UNHANDLED " : "")}web request {request.Method} "
                + $"{request.Path}{request.QueryString} ({bytes.Length} bytes); {headers}");

        var response = context.Response;
        response.StatusCode = reply?.Status ?? StatusCodes.Status404NotFound;
        response.ContentLength = 0;
        if (reply is not null)
        {
            response.Headers.Location = reply.Location;
        }

        log.Write(
            id,
            MessageDirection.Out,
            name,
            true,
            [],
            reply is null ? "web reply: 404 (not found)" : $"web reply: {reply.Status} to {reply.Location}");
        await response.CompleteAsync();
    }

    // The connection's number in the protocol log, the request's bytes and its headers.
    private static async Task<(long Id, byte[] Body, string Headers)> ReadAsync(HttpContext context)
    {
        var id = (long)context.Features.Get<IConnectionItemsFeature>()!.Items[ConnectionKey]!;
        using var body = new MemoryStream();
        await context.Request.Body.CopyToAsync(body, context.RequestAborted);
        var headers = string.Join(
            "; ", context.Request.Headers.Select(h => $"{h.Key.ToLowerInvariant()}: {h.Value}"));
        return (id, body.ToArray(), headers);
    }
}
