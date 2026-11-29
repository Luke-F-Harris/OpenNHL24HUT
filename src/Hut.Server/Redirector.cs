using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Xml;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>What a listener does with the bytes received so far: reply, or never reply.</summary>
/// <param name="Reply">The bytes to send before closing, or null: the bytes are only recorded.</param>
/// <param name="RequestNote">The protocol log's note on the received bytes.</param>
/// <param name="ReplyNote">The protocol log's note on the reply.</param>
public sealed record RequestVerdict(byte[]? Reply, string RequestNote, string? ReplyNote = null);

/// <summary>Returns null while more bytes are needed. Gets everything received so far.</summary>
public delegate RequestVerdict? Responder(ReadOnlySpan<byte> received);

/// <summary>
/// Answers the game's first question, "where is the Blaze server?", with the Blaze
/// listener on this PC. The reply is the one of R-011, read from the game's code and
/// not yet proven on the running game (T-045). Any other request gets no reply.
/// </summary>
public sealed class Redirector
{
    public const string ListenerName = "redirector";
    public const string BlazeListenerName = "blaze";

    // The game's request is about 1,100 bytes (protocol.md section 3).
    private const int MaxRequestBytes = 16 * 1024;

    private readonly RequestVerdict _answer;

    private Redirector(IPAddress address, int port, bool secure)
    {
        // The reply carries the address as one number, its first byte highest (R-011).
        var ip = BinaryPrimitives.ReadUInt32BigEndian(address.GetAddressBytes());
        var body = string.Join(
            '\n',
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>",
            "<serverinstanceinfo>",
            "  <address member=\"0\">",
            "    <valu>",
            $"      <ip>{ip}</ip>",
            $"      <port>{port}</port>",
            "    </valu>",
            "  </address>",
            $"  <secure>{(secure ? 1 : 0)}</secure>",
            "</serverinstanceinfo>",
            "");
        var reply = "HTTP/1.1 200 OK\r\nContent-Type: application/xml\r\n"
            + $"Content-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}";
        Description = $"Blaze at {address}:{port}, secure {(secure ? "on" : "off")}";
        _answer = new RequestVerdict(
            Encoding.ASCII.GetBytes(reply), "getServerInstance request", $"getServerInstance reply: {Description}");
    }

    /// <summary>Where the reply sends the game.</summary>
    public string Description { get; }

    /// <summary>Null when no redirector listener is configured. Refuses a setup that cannot work.</summary>
    public static Redirector? FromConfig(HutConfig config)
    {
        if (!config.Listeners.Any(l => l.Name == ListenerName))
        {
            return null;
        }

        var blaze = config.Listeners.FirstOrDefault(l => l.Name == BlazeListenerName)
            ?? throw new ConfigException(
                $"server.listeners has '{ListenerName}' but no '{BlazeListenerName}' listener to send the game to.");
        if (config.BindAddress.AddressFamily != AddressFamily.InterNetwork)
        {
            throw new ConfigException(
                $"server.bind_address '{config.BindAddress}': the redirector reply can only name an IPv4 address; use 127.0.0.1.");
        }

        if (blaze.Tls != config.RedirectorSecure)
        {
            throw new ConfigException(
                $"server.redirector.secure and \"tls\" of the '{BlazeListenerName}' listener must both be true or both false.");
        }

        return new Redirector(config.BindAddress, blaze.Port, config.RedirectorSecure);
    }

    /// <summary>The <see cref="Responder"/> of the redirector listener.</summary>
    public RequestVerdict? Respond(ReadOnlySpan<byte> received)
    {
        var start = "POST "u8;
        var compared = Math.Min(received.Length, start.Length);
        if (!received[..compared].SequenceEqual(start[..compared]))
        {
            return Refuse("not a POST request");
        }

        var headerLength = received.IndexOf("\r\n\r\n"u8);
        if (headerLength < 0)
        {
            return received.Length > MaxRequestBytes ? Refuse("headers too long") : null;
        }

        var lines = Encoding.Latin1.GetString(received[..headerLength]).Split("\r\n");
        if (lines[0] != "POST /redirector/getServerInstance HTTP/1.1")
        {
            return Refuse("unknown request line");
        }

        var lengths = lines.Skip(1)
            .Where(l => l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
            .Select(l => l[(l.IndexOf(':') + 1)..].Trim())
            .ToList();
        var bodyStart = headerLength + 4;
        if (lengths is not [var text]
            || !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var length)
            || length > MaxRequestBytes - bodyStart)
        {
            return Refuse("no usable Content-Length");
        }

        if (received.Length - bodyStart < length)
        {
            return null;
        }

        return IsServerInstanceRequest(received.Slice(bodyStart, length).ToArray())
            ? _answer
            : Refuse("the body is not a serverinstancerequest");
    }

    private static bool IsServerInstanceRequest(byte[] body)
    {
        try
        {
            // The default settings refuse a document type declaration.
            using var reader = XmlReader.Create(new MemoryStream(body));
            reader.MoveToContent();
            var root = reader.NodeType == XmlNodeType.Element ? reader.Name : "";
            while (reader.Read())
            {
                // Read to the end: all of it must be well formed.
            }

            return root == "serverinstancerequest";
        }
        catch (XmlException)
        {
            return false;
        }
    }

    private static RequestVerdict Refuse(string reason) => new(null, $"no reply: {reason}");
}
