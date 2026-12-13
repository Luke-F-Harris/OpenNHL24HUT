using System.Globalization;
using Hut.Blaze;
using Hut.Core.Opponents;

namespace Hut.Server;

/// <summary>
/// What a setup request changes in the open group (R-039 section 3), or why it is refused. A
/// message that is given is kept, for the requests after it, and written to its attribute.
/// </summary>
internal sealed record SetupChange(
    string? Refusal = null,
    TdfStruct? State = null,
    TdfStruct? User = null,
    TdfStruct? Controller = null,
    IReadOnlyList<(string Name, string Value)>? Game = null,
    IReadOnlyList<(string Name, string Value)>? Player = null,
    Opponent? Opponent = null);

/// <summary>
/// The attributes of one game group and of its one player, with the version number the game waits
/// for (R-039 section 3). A new group starts a new store.
/// </summary>
internal sealed class SetupAttributes
{
    // GameState: configuring the game, and in it (R-042 section 3).
    public const long ConfiguringGame = 8;
    public const long InGame = 9;

    private readonly SortedDictionary<string, string> game = new(StringComparer.OrdinalIgnoreCase);
    private readonly SortedDictionary<string, string> player = new(StringComparer.OrdinalIgnoreCase);

    // The most pieces each value was written in, so that a later shorter one leaves none behind.
    private readonly Dictionary<(bool OfPlayer, string Name), int> pieces = [];

    public SetupAttributes(IEnumerable<(string Name, string Value)> groupAttributes)
    {
        foreach (var (name, value) in groupAttributes)
        {
            game[name] = value;
        }
    }

    /// <summary>The number of the last change; 0 before the first.</summary>
    public long Version { get; private set; }

    /// <summary>The GameStateInfo of the group, once the group was joined.</summary>
    public TdfStruct? State { get; private set; }

    /// <summary>The GameSetupGroupUserInfo of the player, once the group was joined.</summary>
    public TdfStruct? User { get; private set; }

    /// <summary>The ControllerInfo of the one controller, once it was added.</summary>
    public TdfStruct? Controller { get; private set; }

    /// <summary>The CPU opponent of a Rivals setup, once the server wrote it into a side (T-150).</summary>
    public Opponent? Opponent { get; private set; }

    /// <summary>
    /// Whether this is a setup run the way of Rivals, once the group was joined: the game makes a
    /// game of its own against a generated CPU opponent. Rivals, and Champions (R-065).
    /// </summary>
    public bool IsRivals => IsChampions || HasSetupMode(GameSetupHandlers.RivalsSetupMode);

    /// <summary>Whether it is the setup of a Champions match.</summary>
    public bool IsChampions => HasSetupMode(GameSetupHandlers.ChampionsSetupMode);

    private bool HasSetupMode(long mode) => State?.Fields.Any(
        f => f.Tag == "NGMT" && f.Value is TdfInteger value && value.Value == mode) ?? false;

    /// <summary>
    /// Whether a match is being prepared or runs: a side was readied, or the game state is
    /// configuring or in game (R-042 section 4).
    /// </summary>
    public bool PreparingMatch => State is { } state
        && state.Fields.Any(f => f.Value is TdfInteger value
            && (f.Tag is "HRFL" or "ARFL" ? value.Value == 1
                : f.Tag == "GMST" && value.Value is ConfiguringGame or InGame));

    public TdfMap Game => Map(game);

    public TdfMap Player => Map(player);

    /// <summary>
    /// Makes the change under the next version number; true if a player attribute was written. A
    /// message without a text form throws, and nothing is changed.
    /// </summary>
    public bool Apply(SetupChange change)
    {
        List<(string Name, string Value)> forGame = [.. change.Game ?? []];
        List<(string Name, string Value)> forPlayer = [.. change.Player ?? []];
        if (change.State is { } state)
        {
            forGame.Add(("gamestateinfo", AttributeText.Write(state)));
        }

        if (change.User is { } user)
        {
            forPlayer.Add(("userinfo", AttributeText.Write(user)));
        }

        // A list of ControllerInfo, each in braces; there is only ever one.
        if (change.Controller is { } controller)
        {
            forPlayer.Add(("controllersinfo", "{" + AttributeText.Write(controller) + "}"));
        }

        State = change.State ?? State;
        User = change.User ?? User;
        Controller = change.Controller ?? Controller;
        Opponent = change.Opponent ?? Opponent;
        Version++;
        // VersionInfo, whose one value is the number.
        forGame.Add(("version", Version.ToString(CultureInfo.InvariantCulture)));
        forGame.ForEach(a => Set(false, game, a.Name, a.Value));
        forPlayer.ForEach(a => Set(true, player, a.Name, a.Value));
        return forPlayer.Count > 0;
    }

    private void Set(bool ofPlayer, SortedDictionary<string, string> into, string name, string value)
    {
        var written = AttributeText.Pieces(name, value);
        foreach (var (piece, text) in written)
        {
            into[piece] = text;
        }

        // Emptied, not removed: that a notification adds to what the game holds is inferred.
        var most = pieces.GetValueOrDefault((ofPlayer, name), 1);
        for (var old = written.Count; old < most; old++)
        {
            into[string.Create(CultureInfo.InvariantCulture, $"{name}_{old - 1}")] = "";
        }

        pieces[(ofPlayer, name)] = Math.Max(written.Count, most);
    }

    private static TdfMap Map(SortedDictionary<string, string> attributes) => new(
        TdfType.Text,
        TdfType.Text,
        [.. attributes.Select(a => ((TdfValue)new TdfText(a.Key), (TdfValue)new TdfText(a.Value)))]);
}
