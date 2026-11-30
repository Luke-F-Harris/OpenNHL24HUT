using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>A request as a handler gets it: the packet and its decoded body.</summary>
public sealed record BlazeRequest(Frame Frame, TdfStruct Body);

/// <summary>A handler's answer: a body, or an error when the code is not 0.</summary>
/// <param name="Note">Added to the protocol log's text for the reply.</param>
public sealed record BlazeReply(TdfStruct? Body = null, int ErrorCode = 0, string? Note = null);

public delegate BlazeReply BlazeHandler(BlazeRequest request);

/// <summary>What to do with one packet.</summary>
/// <param name="Handled">False marks the packet UNHANDLED in the protocol log (REQ-120).</param>
/// <param name="Note">The protocol log's text for the packet, with its decoded values.</param>
/// <param name="Reply">The packet to send back, or null for none.</param>
/// <param name="ReplyNote">The protocol log's text for the reply.</param>
public sealed record Dispatched(bool Handled, string Note, Frame? Reply = null, string? ReplyNote = null);

/// <summary>
/// Routes a request by component and command to its handler (design section 3.4). A
/// request nothing handles gets the component's configured default reply. The reply
/// carries the request's message number, which is how the game finds the waiting
/// request, and an error is told by the error code in the metadata (R-012 section 1).
/// Component, command and user index are copied from the request.
/// </summary>
public sealed class Dispatcher(
    BlazeConfig config,
    IReadOnlyDictionary<(ushort Component, ushort Command), BlazeHandler>? handlers = null)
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
            return new Dispatched(true, note, Answer(frame, FrameKind.PingReply), "ping reply");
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
            var (reply, said) = Reply(frame, answer.Body, answer.ErrorCode);
            return new Dispatched(true, note, reply, answer.Note is null ? said : $"{answer.Note}: {said}");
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
