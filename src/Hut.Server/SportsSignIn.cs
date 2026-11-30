using System.Net;
using System.Text;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// Answers the EA Sports sign-in the game makes after the Blaze login (R-024, read from
/// the game's code). It arrives on the redirector listener, and only a reply with all
/// eight headers is accepted. The request's access token is neither read nor noted.
/// </summary>
public sealed class SportsSignIn
{
    private const string SectionName = "NHL_CTS_CONNECTION";

    // The request carries our account token in its address; the size is our own limit.
    private const int MaxRequestBytes = 16 * 1024;

    private readonly RequestVerdict _answer;

    private SportsSignIn(SportsSignInConfig values, LoginConfig user)
    {
        string[] lines =
        [
            "HTTP/1.1 200 OK",
            "Content-Length: 0",
            "Connection: close",
            $"EASW-Token: {values.Token}",
            $"EASW-Token-Version: {values.TokenVersion}",
            // In microseconds from receipt (R-024 section 4).
            $"EASW-Token-Expiry-Time: {values.TokenLifetimeSeconds * 1_000_000L}",
            $"EASW-Nucleus-Persona: {user.PersonaId}",
            $"EASW-Nucleus-Display-Name: {user.DisplayName}",
            $"EASW-Nucleus-User: {user.AccountId}",
            $"EASW-Userid: {user.BlazeId}",
            $"EASW-Session: {values.Session}",
        ];
        _answer = new RequestVerdict(
            Encoding.ASCII.GetBytes(string.Join("\r\n", lines) + "\r\n\r\n"),
            "EA Sports sign-in request",
            "EA Sports sign-in reply: local placeholder values");
    }

    /// <summary>
    /// Null when the client settings give the game no sign-in address. Refuses an address
    /// that is not our redirector listener, so the game is never sent off this PC.
    /// </summary>
    public static SportsSignIn? FromConfig(HutConfig config, ClientConfig clientConfig)
    {
        if (!clientConfig.Sections.TryGetValue(SectionName, out var section)
            || section.GetValueOrDefault("CTS_AUTH_SERVER", "") is not { Length: > 0 } address)
        {
            return null;
        }

        var listener = config.Listeners.FirstOrDefault(l => l.Name == Redirector.ListenerName)
            ?? throw new ConfigException(
                $"CTS_AUTH_SERVER is set, but server.listeners has no '{Redirector.ListenerName}' listener to answer it.");
        var scheme = listener.Tls ? "https" : "http";
        var wanted = $"{scheme}://{new IPEndPoint(config.BindAddress, listener.Port)}";
        // The whole text is compared: the game gets it as written, only in lower case.
        if (!string.Equals(address, wanted, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(address, wanted + "/", StringComparison.OrdinalIgnoreCase))
        {
            throw new ConfigException(
                $"CTS_AUTH_SERVER in {ClientConfig.FileName} is '{address}'. It must be '{wanted}', "
                + $"the '{Redirector.ListenerName}' listener on this PC, or empty.");
        }

        if (section.GetValueOrDefault("CTS_SKU", "").Length == 0)
        {
            throw new ConfigException("CTS_SKU must not be empty when CTS_AUTH_SERVER is set (R-024).");
        }

        return config.Blaze.Login.DisplayName.All(c => c is >= ' ' and <= '~')
            ? new SportsSignIn(config.SportsSignIn, config.Blaze.Login)
            : throw new ConfigException(
                "blaze.login.display_name must be plain printable text: the sign-in reply puts it in a header.");
    }

    /// <summary>
    /// A <see cref="Responder"/> that takes the requests under <c>/nv2/</c> and passes the
    /// rest on.
    /// </summary>
    public Responder Before(Responder others) => received =>
    {
        var start = "POST /nv2/"u8;
        var compared = Math.Min(received.Length, start.Length);
        if (!received[..compared].SequenceEqual(start[..compared]))
        {
            return others(received);
        }

        // Until the start is whole, it may still be the other request.
        return compared < start.Length ? null : Respond(received);
    };

    /// <summary>
    /// The reply to <c>POST /nv2/auth</c> with any query; any other request gets none. The
    /// game sends it with an empty body (R-024 "Follow-up"), so none is waited for.
    /// </summary>
    public RequestVerdict? Respond(ReadOnlySpan<byte> received)
    {
        var headerLength = received.IndexOf("\r\n\r\n"u8);
        if (headerLength < 0)
        {
            return received.Length > MaxRequestBytes ? Refuse("headers too long") : null;
        }

        var line = Encoding.Latin1.GetString(received[..headerLength]).Split("\r\n")[0].Split(' ');
        return line is ["POST", var target, "HTTP/1.1"] && target.Split('?')[0] == "/nv2/auth"
            ? _answer
            : Refuse("unknown request line");
    }

    private static RequestVerdict Refuse(string reason) => new(null, $"no reply: {reason}");
}
