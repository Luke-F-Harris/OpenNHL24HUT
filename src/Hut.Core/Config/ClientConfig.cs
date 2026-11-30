using System.Text.Json;

namespace Hut.Core.Config;

/// <summary>
/// The sections of settings the game asks for with fetchClientConfig, from
/// config\client-config.jsonc. A section is a list of names and text values.
/// </summary>
public sealed record ClientConfig(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Sections)
{
    public const string FileName = "client-config.jsonc";

    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static ClientConfig Empty { get; } =
        new(new Dictionary<string, IReadOnlyDictionary<string, string>>());

    /// <summary>Reads the file. One that does not exist holds no sections.</summary>
    /// <exception cref="ConfigException">The file cannot be read or is damaged.</exception>
    public static ClientConfig Load(string path)
    {
        if (!File.Exists(path))
        {
            return Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path), JsonOptions);
            var root = Object(document.RootElement, "the file");
            if (!root.TryGetProperty("sections", out var sections))
            {
                throw new ConfigException("it needs an object named sections.");
            }

            var read = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
            foreach (var section in Object(sections, "sections").EnumerateObject())
            {
                if (!read.TryAdd(section.Name, Pairs(section.Value, section.Name)))
                {
                    throw new ConfigException($"sections: '{section.Name}' repeats a section.");
                }
            }

            return new ClientConfig(read);
        }
        catch (Exception e) when (e is ConfigException or JsonException or IOException or UnauthorizedAccessException)
        {
            var why = e is JsonException ? $"it is not valid JSON: {e.Message}" : e.Message;
            throw new ConfigException($"Cannot use the client settings file {path}: {why}");
        }
    }

    private static Dictionary<string, string> Pairs(JsonElement section, string label)
    {
        // The game compares the names without letter case (R-017).
        var pairs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in Object(section, label).EnumerateObject())
        {
            if (pair.Name.Length == 0)
            {
                throw new ConfigException($"{label} holds an empty name.");
            }

            if (pair.Value.ValueKind != JsonValueKind.String)
            {
                throw new ConfigException($"{label}: {pair.Name} must be text in quotes.");
            }

            if (!pairs.TryAdd(pair.Name, pair.Value.GetString()!))
            {
                throw new ConfigException($"{label}: '{pair.Name}' repeats a name (letter case is ignored).");
            }
        }

        return pairs;
    }

    private static JsonElement Object(JsonElement element, string label) =>
        element.ValueKind == JsonValueKind.Object
            ? element
            : throw new ConfigException($"{label} must be an object, not {element.ValueKind}.");
}
