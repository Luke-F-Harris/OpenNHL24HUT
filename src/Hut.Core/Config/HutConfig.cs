using System.Net;
using System.Text.Json;

namespace Hut.Core.Config;

/// <summary>One TCP port the server listens on. With Tls, connections are encrypted.</summary>
public sealed record ListenerConfig(string Name, int Port, bool Tls = false);

/// <summary>The configuration file is missing, unreadable or invalid.</summary>
public sealed class ConfigException(string message) : Exception(message);

/// <summary>Settings from config\hut.jsonc. A key that is absent keeps its default.</summary>
public sealed record HutConfig(
    IPAddress BindAddress,
    IReadOnlyList<ListenerConfig> Listeners,
    string LocalRoot,
    bool RedirectorSecure)
{
    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Reads the file. Relative paths in it start at the parent of the file's folder.</summary>
    public static HutConfig Load(string path)
    {
        var fullPath = Path.GetFullPath(path);
        string text;
        try
        {
            text = File.ReadAllText(fullPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ConfigException($"Cannot read config file {fullPath}: {e.Message}");
        }

        var folder = Path.GetDirectoryName(fullPath)!;
        return Parse(text, Path.GetDirectoryName(folder) ?? folder);
    }

    /// <summary>Parses and validates the file's text.</summary>
    public static HutConfig Parse(string json, string baseDirectory)
    {
        try
        {
            using var document = JsonDocument.Parse(json, JsonOptions);
            var root = Require(document.RootElement, JsonValueKind.Object, "the file");
            var server = Section(root, "server");
            var paths = Section(root, "paths");

            var bindAddress = ParseBindAddress(Text(server, "bind_address", "127.0.0.1", "server.bind_address"));
            var listeners = ParseListeners(server);
            var redirector = server is { } s ? Section(s, "redirector", "server.redirector") : null;
            var secure = Flag(redirector, "secure", "server.redirector.secure");
            var localRoot = Text(paths, "local_root", ".local", "paths.local_root");
            if (string.IsNullOrWhiteSpace(localRoot))
            {
                throw new ConfigException("paths.local_root must not be empty.");
            }

            return new HutConfig(bindAddress, listeners, Path.GetFullPath(localRoot, baseDirectory), secure);
        }
        catch (JsonException e)
        {
            throw new ConfigException($"The config file is not valid JSON: {e.Message}");
        }
    }

    // REQ-110: only loopback. A host name is refused too, because what it resolves to can change.
    private static IPAddress ParseBindAddress(string text) =>
        IPAddress.TryParse(text, out var address) && IPAddress.IsLoopback(address)
            ? address
            : throw new ConfigException(
                $"server.bind_address '{text}' is not a loopback address. REQ-110: the server listens on this PC only; use 127.0.0.1 or ::1.");

    private static IReadOnlyList<ListenerConfig> ParseListeners(JsonElement? server)
    {
        if (server is not { } section || !section.TryGetProperty("listeners", out var array))
        {
            return
            [
                new ListenerConfig("test", 42100),
                new ListenerConfig("redirector", 42230, Tls: true),
                new ListenerConfig("blaze", 42127),
            ];
        }

        var listeners = new List<ListenerConfig>();
        foreach (var item in Require(array, JsonValueKind.Array, "server.listeners").EnumerateArray())
        {
            var entry = Require(item, JsonValueKind.Object, "each entry of server.listeners");
            var name = Text(entry, "name", "", "a listener name");
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ConfigException("Every listener needs a name.");
            }

            if (!entry.TryGetProperty("port", out var value) || value.ValueKind != JsonValueKind.Number
                || !value.TryGetInt32(out var port) || port is < 1 or > 65535)
            {
                throw new ConfigException($"Listener '{name}' needs a port from 1 to 65535.");
            }

            if (listeners.Any(l => l.Name == name || l.Port == port))
            {
                throw new ConfigException($"Listener '{name}' (port {port}) repeats another listener's name or port.");
            }

            var tls = Flag(entry, "tls", $"Listener '{name}': tls");
            listeners.Add(new ListenerConfig(name, port, tls));
        }

        return listeners;
    }

    private static JsonElement? Section(JsonElement root, string name, string? label = null) =>
        root.TryGetProperty(name, out var section) ? Require(section, JsonValueKind.Object, label ?? name) : null;

    // False when the key is absent.
    private static bool Flag(JsonElement? section, string key, string label) =>
        section is { } s && s.TryGetProperty(key, out var value)
        && (value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : throw new ConfigException($"{label} must be true or false."));

    private static string Text(JsonElement? section, string key, string fallback, string label) =>
        section is { } s && s.TryGetProperty(key, out var value)
            ? Require(value, JsonValueKind.String, label).GetString()!
            : fallback;

    private static JsonElement Require(JsonElement element, JsonValueKind kind, string label) =>
        element.ValueKind == kind
            ? element
            : throw new ConfigException($"{label} must be of JSON type {kind}, not {element.ValueKind}.");
}
