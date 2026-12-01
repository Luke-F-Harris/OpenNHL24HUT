using System.Text.Json;

namespace Hut.Core.Config;

/// <summary>One player of the list.</summary>
/// <param name="Position">The roster's number: 0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 goalie (R-009).</param>
/// <param name="GameId">The roster's number of the player (game_id).</param>
/// <param name="ArtId">The roster's picture number (artid).</param>
/// <param name="TeamId">The roster's team number.</param>
/// <param name="Overall">The card's overall rating, 0 to 99.</param>
/// <param name="Ratings">
/// The card's five ratings, 0 to 99; for a skater skating, shooting, hands, checking and
/// defense (R-029).
/// </param>
/// <param name="InPack">Whether the starter pack holds this player.</param>
public sealed record PlayerEntry(
    string FirstName,
    string LastName,
    int Position,
    int GameId,
    int ArtId,
    int TeamId,
    int Overall,
    IReadOnlyList<int> Ratings,
    bool InPack);

/// <summary>
/// The temporary player list in the local data folder (design 3.9): real players of the
/// owner's own game files, never committed. It stands in for catalog.db until
/// hut-extract exists. A player's place in the list is part of the list's meaning: the
/// server numbers the cards by it.
/// </summary>
public sealed record PlayerList(IReadOnlyList<PlayerEntry> Players)
{
    /// <summary>The reveal screen of the starter pack assumes ten cards (R-029).</summary>
    public const int PackSize = 10;

    private const int HighestRating = 99;

    private static readonly string[] Positions = ["C", "LW", "RW", "LD", "RD", "G"];

    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static string PathIn(string localRoot) => Path.Combine(localRoot, "catalog", "player-list.json");

    /// <summary>Reads the file; null if it does not exist.</summary>
    /// <exception cref="ConfigException">The file cannot be read or holds something wrong.</exception>
    public static PlayerList? Load(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path), JsonOptions);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("players", out var array)
                || array.ValueKind != JsonValueKind.Array)
            {
                throw new ConfigException("it needs a list named players.");
            }

            var players = array.EnumerateArray().Select((item, at) => Player(item, at + 1)).ToList();
            var repeated = players.GroupBy(p => p.GameId).FirstOrDefault(g => g.Count() > 1);
            if (repeated is not null)
            {
                throw new ConfigException($"game_id {repeated.Key} is listed more than once.");
            }

            var marked = players.Count(p => p.InPack);
            return marked == PackSize
                ? new PlayerList(players)
                : throw new ConfigException(
                    $"exactly {PackSize} players need \"pack\": true; {marked} have it.");
        }
        catch (Exception e) when (e is ConfigException or JsonException or IOException or UnauthorizedAccessException)
        {
            var why = e is JsonException ? $"it is not valid JSON: {e.Message}" : e.Message;
            throw new ConfigException($"Cannot use the player list {path}: {why}");
        }
    }

    private static PlayerEntry Player(JsonElement item, int place)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            throw new ConfigException($"player {place} is not an object.");
        }

        ConfigException Wrong(string key, string needed) => new($"player {place}: {key} must be {needed}.");

        JsonElement Value(string key, string needed) =>
            item.TryGetProperty(key, out var value) ? value : throw Wrong(key, needed);

        string Text(string key)
        {
            const string Needed = "text that is not empty";
            var value = Value(key, Needed);
            return value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
                ? value.GetString()!
                : throw Wrong(key, Needed);
        }

        int Number(JsonElement value, string key, int lowest, int highest) =>
            value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            && number >= lowest && number <= highest
                ? number
                : throw Wrong(key, $"a whole number from {lowest} to {highest}");

        int Field(string key, int lowest, int highest) =>
            Number(Value(key, "a whole number"), key, lowest, highest);

        var position = Array.IndexOf(Positions, Text("position"));
        if (position < 0)
        {
            throw Wrong("position", $"one of {string.Join(", ", Positions)}");
        }

        const string FiveRatings = "a list of five ratings";
        var ratings = Value("ratings", FiveRatings);
        if (ratings.ValueKind != JsonValueKind.Array || ratings.GetArrayLength() != 5)
        {
            throw Wrong("ratings", FiveRatings);
        }

        var pack = Value("pack", "true or false");
        if (pack.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw Wrong("pack", "true or false");
        }

        // The card's own definition number is the game_id, and the game wants it above 0;
        // the highest leaves room for the card's asset number (100000 more).
        return new PlayerEntry(
            Text("first_name"),
            Text("last_name"),
            position,
            Field("game_id", 1, int.MaxValue - 100000),
            Field("art_id", 0, int.MaxValue),
            Field("team_id", 0, int.MaxValue),
            Field("overall", 0, HighestRating),
            ratings.EnumerateArray().Select(r => Number(r, "ratings", 0, HighestRating)).ToList(),
            pack.GetBoolean());
    }
}
