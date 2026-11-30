using System.Net;
using Hut.Blaze;
using Hut.Core.Logging;

namespace Hut.Server;

/// <summary>
/// A listener that reads Blaze packets, gives each to the <see cref="Dispatcher"/>,
/// logs it and sends the reply. The connection stays open until the game ends it or
/// the bytes can no longer be cut into packets.
/// </summary>
public static class BlazeListener
{
    public static RawListener Start(
        IPAddress address,
        int port,
        string name,
        ProtocolLog log,
        Dispatcher dispatcher,
        int maxPacketBytes,
        TlsCertificate? certificate = null) =>
        RawListener.Start(
            address,
            port,
            name,
            log,
            certificate is null ? null : certificate.AuthenticateAsync,
            conversation: (stream, id, stop) =>
                ConverseAsync(stream, id, name, log, dispatcher, new FrameReader(maxPacketBytes), stop));

    private static async Task ConverseAsync(
        Stream stream,
        long id,
        string name,
        ProtocolLog log,
        Dispatcher dispatcher,
        FrameReader reader,
        CancellationToken stop)
    {
        var buffer = new byte[4096];
        try
        {
            int count;
            while ((count = await stream.ReadAsync(buffer, stop)) > 0)
            {
                reader.Append(buffer.AsSpan(0, count));
                FrameStatus status;
                while ((status = reader.TryRead(out var frame)) == FrameStatus.Ready)
                {
                    var result = dispatcher.Dispatch(frame!);
                    Log(MessageDirection.In, frame!, result.Handled, result.Note);
                    if (result.Reply is { } reply)
                    {
                        await stream.WriteAsync(reply.ToBytes(), stop);
                        Log(MessageDirection.Out, reply, true, result.ReplyNote);
                    }

                    foreach (var notification in result.Notifications ?? [])
                    {
                        await stream.WriteAsync(notification.Frame.ToBytes(), stop);
                        Log(MessageDirection.Out, notification.Frame, true, notification.Note);
                    }
                }

                if (status == FrameStatus.Invalid)
                {
                    // Nothing marks where the next packet starts: this connection ends.
                    return;
                }
            }
        }
        finally
        {
            if (reader.Pending.Length > 0)
            {
                var why = reader.Error is null
                    ? "incomplete packet when the connection ended"
                    : $"the stream cannot be read, closing: {reader.Error}";
                log.Write(id, MessageDirection.In, name, false, reader.Pending, why);
            }
        }

        void Log(MessageDirection direction, Frame frame, bool handled, string? note) => log.Write(
            id,
            direction,
            name,
            handled,
            frame.ToBytes(),
            note,
            new MessageIdentity(frame.Component, frame.Command, frame.MessageNumber));
    }
}
