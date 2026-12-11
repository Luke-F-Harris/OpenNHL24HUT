using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>A request as a handler gets it: the packet and its decoded body.</summary>
public sealed record BlazeRequest(Frame Frame, TdfStruct Body);

/// <summary>A handler's answer: a body, or an error when the code is not 0.</summary>
/// <param name="Note">Added to the protocol log's text for the reply.</param>
/// <param name="Notifications">Sent after the reply, in this order, unless it is an error.</param>
/// <param name="Declined">
/// The handler does not answer this request now: it is treated as if there were no handler
/// (the configured default reply, logged UNHANDLED). Its notifications are still sent after
/// that reply.
/// </param>
public sealed record BlazeReply(
    TdfStruct? Body = null,
    int ErrorCode = 0,
    string? Note = null,
    IReadOnlyList<BlazeNotification>? Notifications = null,
    bool Declined = false);

/// <summary>A message the server sends without being asked for it.</summary>
/// <param name="Name">The binary's name for it, for the protocol log.</param>
public sealed record BlazeNotification(ushort Component, ushort Number, string Name, TdfStruct Body);

/// <summary>A notification as a packet, with the protocol log's text for it.</summary>
public sealed record SentNotification(Frame Frame, string Note);

public delegate BlazeReply BlazeHandler(BlazeRequest request);

/// <summary>What to do with one packet.</summary>
/// <param name="Handled">False marks the packet UNHANDLED in the protocol log (REQ-120).</param>
/// <param name="Note">The protocol log's text for the packet, with its decoded values.</param>
/// <param name="Reply">The packet to send back, or null for none.</param>
/// <param name="ReplyNote">The protocol log's text for the reply.</param>
/// <param name="Notifications">The packets to send after the reply, or null for none.</param>
public sealed record Dispatched(
    bool Handled,
    string Note,
    Frame? Reply = null,
    string? ReplyNote = null,
    IReadOnlyList<SentNotification>? Notifications = null);

/// <summary>
/// Routes a request by component and command to its handler (design section 3.4). A
/// request nothing handles gets the component's configured default reply. The reply
/// carries the request's message number, which is how the game finds the waiting
/// request, and an error is told by the error code in the metadata (R-012 section 1).
/// Component, command and user index are copied from the request.
/// </summary>
/// <param name="onKeepAlive">
/// The messages to send after the reply to a keep-alive ping, which is the server's chance to
/// send one while the game asks nothing (T-151); none if null.
/// </param>
public sealed class Dispatcher(
    BlazeConfig config,
    IReadOnlyDictionary<(ushort Component, ushort Command), BlazeHandler>? handlers = null,
    Func<BlazeNotification?>? onKeepAlive = null)
{
    public Dispatched Dispatch(Frame frame)
    {
        var (body, shown) = Decode(frame.Body);
        var note = $"{Name(frame.Kind)} component {frame.Component} command {frame.Command} "
            + $"number {frame.MessageNumber}, user index {frame.UserIndex}";
        if (frame.Metadata.Length > 0)
        {
            note += $"\nmetadata:\n{Decode(frame.Metadata).Shown}";
        }

        note += $"\nbody:\n{shown}";

        // The keep-alive of R-012: a ping is answered with a ping reply.
        if (frame.Kind == FrameKind.Ping)
        {
            return new Dispatched(
                true,
                note,
                Answer(frame, FrameKind.PingReply),
                "ping reply",
                onKeepAlive?.Invoke() is { } due ? [Notify(frame, due)] : null);
        }

        // Nothing else but a request asks for an answer.
        if (frame.Kind != FrameKind.Request)
        {
            return new Dispatched(false, $"UNHANDLED {note}");
        }

        var handler = handlers?.GetValueOrDefault((frame.Component, frame.Command));
        if (handler is null)
        {
            var (reply, said) = Reply(frame, null, config.DefaultReplyError(frame.Component));
            return new Dispatched(false, $"UNHANDLED {note}", reply, $"default reply: {said}");
        }

        if (body is null)
        {
            var (reply, said) = Reply(frame, null, config.HandlerErrorCode);
            return new Dispatched(false, $"UNHANDLED {note}", reply, $"the body cannot be read: {said}");
        }

        try
        {
            var answer = handler(new BlazeRequest(frame, body));
            if (answer.Declined)
            {
                var (declined, why) = Reply(frame, null, config.DefaultReplyError(frame.Component));
                return new Dispatched(
                    false,
                    $"UNHANDLED {note}",
                    declined,
                    $"default reply: {why}",
                    answer.Notifications?.Select(n => Notify(frame, n)).ToList());
            }

            var (reply, said) = Reply(frame, answer.Body, answer.ErrorCode);
            // Built before anything is sent: one without a byte form fails the whole answer.
            IReadOnlyList<SentNotification>? after = answer.ErrorCode == 0
                ? answer.Notifications?.Select(n => Notify(frame, n)).ToList()
                : null;
            return new Dispatched(
                true, note, reply, answer.Note is null ? said : $"{answer.Note}: {said}", after);
        }
        catch (Exception e)
        {
            // One handler's mistake must not end the connection or the server (REQ-103).
            var (reply, said) = Reply(frame, null, config.HandlerErrorCode);
            return new Dispatched(true, note, reply, $"handler failed: {said}\n{e}");
        }
    }

    // An error reply carries no body; a normal one carries no metadata.
    private static (Frame Reply, string Note) Reply(Frame request, TdfStruct? body, int errorCode)
    {
        if (errorCode != 0)
        {
            var metadata = TdfEncoder.Encode(new TdfStruct([new TdfField("ERRC", new TdfInteger(errorCode))]));
            return (Answer(request, FrameKind.ErrorReply) with { Metadata = metadata }, $"error reply, code {errorCode}");
        }

        var note = body is null ? "empty reply" : $"reply\nbody:\n{TdfPrinter.Print(body)}";
        var bytes = body is null ? [] : TdfEncoder.Encode(body);
        return (Answer(request, FrameKind.Reply) with { Body = bytes }, note);
    }

    // R-022: the notification's number stands where a command does. Message number 0 and
    // the request's user index are inferred.
    private static SentNotification Notify(Frame request, BlazeNotification notification) => new(
        new Frame(notification.Component, notification.Number, 0, FrameKind.Notification, request.UserIndex)
        {
            Body = TdfEncoder.Encode(notification.Body),
        },
        $"notification {notification.Name}\nbody:\n{TdfPrinter.Print(notification.Body)}");

    private static Frame Answer(Frame request, FrameKind kind) =>
        new(request.Component, request.Command, request.MessageNumber, kind, request.UserIndex);

    private static (TdfStruct? Body, string Shown) Decode(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            var body = TdfDecoder.Decode(bytes.Span);
            return (body, TdfPrinter.Print(body));
        }
        catch (TdfException e)
        {
            return (null, $"cannot be read: {e.Message}");
        }
    }

    private static string Name(FrameKind kind) => kind switch
    {
        FrameKind.Request => "request",
        FrameKind.Reply => "reply",
        FrameKind.Notification => "notification",
        FrameKind.ErrorReply => "error reply",
        FrameKind.Ping => "ping",
        FrameKind.PingReply => "ping reply",
        _ => $"kind {(int)kind}",
    };
}
