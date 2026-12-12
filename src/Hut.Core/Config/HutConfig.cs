using System.Globalization;
using System.Net;
using System.Text.Json;
using Hut.Core.Lineups;
using Hut.Core.Packs;
using Hut.Core.Starter;
using Hut.Core.Strength;

namespace Hut.Core.Config;

/// <summary>One TCP port the server listens on. With Tls, connections are encrypted.</summary>
public sealed record ListenerConfig(string Name, int Port, bool Tls = false);

/// <summary>
/// What the preAuth reply holds (R-017): a client id and the name and value pairs the game
/// reads as its server settings. All are local placeholders.
/// </summary>
public sealed record PreAuthConfig(string ClientId, IReadOnlyDictionary<string, string> Config)
{
    public static PreAuthConfig Default { get; } = new("HUTLOCAL-client-id", DefaultPairs());

    private static Dictionary<string, string> DefaultPairs()
    {
        var pairs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["consoleClientId"] = "HUTLOCAL-client-id",
            ["consoleClientSecret"] = "HUTLOCAL-client-secret",
            ["identityRedirectUri"] = "http://127.0.0.1/hutlocal-redirect",
            // The name of the game group's attribute that holds its mode; without it the game
            // leaves the group (R-039 section 2).
            ["GAMESETUP_MODE_KEY"] = "NHL_GAMETYPE",
            // No repeats of the profile request; missing means one on every update (R-020).
            ["APPEAR_OFFLINE_POLL_INTERVAL"] = "-1",
            // Off, the owner's decision of 2026-12-03; missing, the asking job fails (R-032).
            ["ONBOARDING_SETTINGS_ENABLED_HUT"] = "0",
            ["MAIN_HUB_FEATURED_TILE_1"] = "0",
            ["MAIN_HUB_FEATURED_TILE_2"] = "0",
            ["MAIN_HUB_FEATURED_TILE_3"] = "0",
            ["MAIN_HUB_FEATURED_TILE_4"] = "0",
        };

        // The main menu asks for one of these four groups of four (R-018).
        foreach (var group in new[] { "NEW", "NOT_RECENT", "EXPERIENCED", "EXPERT" })
        {
            for (var tile = 1; tile <= 4; tile++)
            {
                pairs[$"MAIN_HUB_RECOMMENDED_{group}_{tile}"] = "0";
            }
        }

        return pairs;
    }
}

/// <summary>The one local user a login is answered with (R-022). All are local placeholders.</summary>
public sealed record LoginConfig(
    int BlazeId, int PersonaId, int AccountId, string DisplayName, string SessionKey)
{
    public static LoginConfig Default { get; } =
        new(2000000001, 2000000002, 2000000003, "HUTPlayer", "HUTLOCAL-session-key");
}

/// <summary>
/// The made-up values of the EA Sports sign-in reply (R-024). The numbers and the name
/// in that reply are those of <see cref="LoginConfig"/>.
/// </summary>
public sealed record SportsSignInConfig(
    string Token, string TokenVersion, string Session, int TokenLifetimeSeconds)
{
    public static SportsSignInConfig Default { get; } = new(
        "HUTLOCAL-sports-token", "HUTLOCAL-token-version", "HUTLOCAL-sports-session", 30 * 24 * 60 * 60);
}

/// <summary>
/// The values of the replies of the hub start (T-101, R-034) and of the rest of the hub loading
/// (T-104, R-035). All are placeholders.
/// </summary>
/// <param name="ConfigNumbers">
/// The numbers of the getConfig reply; the game knows each by its place from 0. At least
/// <see cref="Smallest"/>: the game reads number 144 without checking that it is there.
/// </param>
/// <param name="DailyRewardSecondsLeft">Seconds until the next daily reward, above 0 (0 would offer one).</param>
/// <param name="DailyRewardDays">The reward number of each day, 0 to 65535 each.</param>
/// <param name="AuctionHouseDisabled">
/// True: the auction house user state (777) says that the auction house is disabled; false: it is
/// an empty success.
/// </param>
/// <param name="SeasonConfigErrorCode">The error CompetitiveSeasons getSeasonConfig is refused with; never 0.</param>
public sealed record HubConfig(
    IReadOnlyList<long> ConfigNumbers,
    int DailyRewardSecondsLeft,
    IReadOnlyList<int> DailyRewardDays,
    int FavoriteTeam,
    int HutRushSeason,
    int RivalsSeason,
    int SquadBattlesSeason,
    bool AuctionHouseDisabled,
    int SeasonConfigErrorCode)
{
    /// <summary>The shortest table that holds number 144.</summary>
    public const int Smallest = 145;

    private const int Day = 24 * 60 * 60;

    public static HubConfig Default { get; } = new(DefaultNumbers(), Day, new int[7], 0, 0, 0, 0, true, 1);

    // R-034 "Consequences" 1: 160 numbers, zeros but number 144, the seconds between daily rewards.
    private static long[] DefaultNumbers()
    {
        var numbers = new long[160];
        numbers[144] = Day;
        return numbers;
    }
}

/// <summary>What the entry login answers when a club is saved (R-034 section 5, T-102).</summary>
/// <param name="OpenSavedClub">
/// True: a saved, usable club makes the entry login a success, so the game opens the hub; false:
/// the entry always answers "no team".
/// </param>
/// <param name="ConsecutiveDays">The consecutive days of the success, 0 to 65535 (a placeholder).</param>
public sealed record EntryConfig(bool OpenSavedClub, int ConsecutiveDays)
{
    public static EntryConfig Default { get; } = new(true, 1);
}

/// <summary>How the store's requests are answered (T-126, R-038).</summary>
/// <param name="OpenPacks">
/// True: a bought pack is opened when the game asks; false: the opening is refused and the pack stays
/// unopened (for test runs).
/// </param>
/// <param name="NotEnoughCoinsErrorCode">The error of a purchase the coins do not cover; never 0.</param>
/// <param name="RefusalErrorCode">The error of every other refused store request; never 0.</param>
/// <param name="ActiveCardErrorCode">The error of a quick sell of a card a lineup uses; never 0.</param>
public sealed record StoreConfig(
    bool OpenPacks, int NotEnoughCoinsErrorCode, int RefusalErrorCode, int ActiveCardErrorCode)
{
    // R-038 section 6: CardHouse error 5, which the game shows as "Insufficient coin balance", and
    // error 198756, "Cannot quick sell an active team item".
    public static StoreConfig Default { get; } = new(true, 329828, 1, 198756);
}

/// <summary>Which teams' jerseys are worn (T-137, R-043).</summary>
/// <param name="ClubTeam">The roster team number whose jerseys the club wears (a placeholder).</param>
/// <param name="FallbackTeam">The team used for a team without a default dark and light jersey.</param>
public sealed record JerseyConfig(int ClubTeam, int FallbackTeam)
{
    public static JerseyConfig Default { get; } = new(11, 0);
}

/// <summary>How the Blaze listener behaves. An error code of 0 means no error.</summary>
/// <param name="MaxPacketBytes">The largest packet accepted, header included.</param>
/// <param name="HandlerErrorCode">Sent when a handler fails; never 0.</param>
/// <param name="DefaultReplyErrorCode">
/// The reply to a request nothing handles: 0, an empty success; else an error with this code.
/// </param>
/// <param name="ComponentReplyErrorCodes">The same, for single components.</param>
/// <param name="CardHouseLoginErrorCode">The error the card login is answered with; never 0.</param>
/// <param name="CardHouseCardGrade">The grade every player card is sent with, 0 to 255.</param>
/// <param name="CardHousePlayerType">The player type STYL every player card is sent with (a placeholder, T-133).</param>
/// <param name="CardHouseStartingCoins">The coins a new team starts with, 0 or more (a placeholder).</param>
/// <param name="Hub">The values of the replies of the hub start.</param>
/// <param name="Entry">What the entry login answers when a club is saved.</param>
/// <param name="SquadBattles">The values of the Squad Battles replies.</param>
/// <param name="Rivals">The values of the Rivals replies.</param>
/// <param name="MatchSetup">The values of the replies before match setup.</param>
/// <param name="LineupRefusalErrorCode">The error a refused lineup save or card search is answered with; never 0.</param>
/// <param name="Store">How the store's requests are answered.</param>
/// <param name="DefaultStrategies">The 182 strategy values a lineup that never saved any is sent (a placeholder, T-134).</param>
/// <param name="Jerseys">Whose jerseys the squads wear.</param>
public sealed record BlazeConfig(
    int MaxPacketBytes,
    int HandlerErrorCode,
    int DefaultReplyErrorCode,
    IReadOnlyDictionary<int, int> ComponentReplyErrorCodes,
    PreAuthConfig PreAuth,
    LoginConfig Login,
    int CardHouseLoginErrorCode,
    int CardHouseCardGrade,
    int CardHousePlayerType,
    int CardHouseStartingCoins,
    HubConfig Hub,
    EntryConfig Entry,
    SquadBattlesConfig SquadBattles,
    RivalsConfig Rivals,
    MatchSetupConfig MatchSetup,
    int LineupRefusalErrorCode,
    StoreConfig Store,
    IReadOnlyList<long> DefaultStrategies,
    JerseyConfig Jerseys)
{
    public int DefaultReplyError(ushort component) =>
        ComponentReplyErrorCodes.TryGetValue(component, out var code) ? code : DefaultReplyErrorCode;
}

/// <summary>The configuration file is missing, unreadable or invalid.</summary>
public sealed class ConfigException(string message) : Exception(message);

/// <summary>Settings from config\hut.jsonc. A key that is absent keeps its default.</summary>
public sealed partial record HutConfig(
    IPAddress BindAddress,
    IReadOnlyList<ListenerConfig> Listeners,
    string LocalRoot,
    bool RedirectorSecure,
    bool RedirectorSendsAuthority,
    string AccountAuthCode,
    int AccountTokenLifetimeSeconds,
    SportsSignInConfig SportsSignIn,
    BlazeConfig Blaze,
    StarterSquadConfig StarterClub,
    StrengthWeights Strength,
    MatchConfig Matches,
    PackConfig Packs,
    string OodleLibrary = "")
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
            var sendAuthority = Flag(redirector, "send_authority", "server.redirector.send_authority");
            var account = Section(root, "account");
            var authCode = Text(account, "auth_code", "HUTLOCAL-auth-code", "account.auth_code");
            if (string.IsNullOrWhiteSpace(authCode))
            {
                throw new ConfigException("account.auth_code must not be empty: the game takes that as no answer.");
            }

            var lifetime = Number(
                account, "token_lifetime_seconds", 30 * 24 * 60 * 60, "account.token_lifetime_seconds");
            if (lifetime < 600)
            {
                // R-021: the game warns at 300 seconds and renews a token past half its life.
                throw new ConfigException("account.token_lifetime_seconds must be at least 600.");
            }

            var localRoot = Text(paths, "local_root", ".local", "paths.local_root");
            if (string.IsNullOrWhiteSpace(localRoot))
            {
                throw new ConfigException("paths.local_root must not be empty.");
            }

            var config = new HutConfig(
                bindAddress,
                listeners,
                Path.GetFullPath(localRoot, baseDirectory),
                secure,
                sendAuthority,
                authCode,
                lifetime,
                ParseSportsSignIn(Section(root, "sports_sign_in")),
                ParseBlaze(Section(root, "blaze")),
                ParseStarterClub(Section(root, "starter_club")),
                ParseStrength(Section(root, "strength")),
                ParseMatches(Section(root, "matches")),
                ParsePacks(Section(root, "packs")),
                ParseOodleLibrary(Section(root, "extract"), baseDirectory));
            // The ladder's and the milestones' rewards name packs, so it is read after them.
            return config with
            {
                Ladder = ParseLadder(Section(root, "rivals"), config.Packs),
                Milestones = ParseMilestones(Section(root, "milestones"), config.Packs),
                Champions = ParseChampions(Section(root, "champions"), config.Packs),
            };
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
                new ListenerConfig("account", 443, Tls: true),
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

    // Design 3.9, R-009: the owner's own library, loaded where it is. Empty means not set, which the
    // extraction tool reports; a relative path starts at the repository folder.
    private static string ParseOodleLibrary(JsonElement? extract, string baseDirectory)
    {
        var path = Text(extract, "oodle_library", "", "extract.oodle_library").Trim();
        return path.Length == 0 ? "" : Path.GetFullPath(path, baseDirectory);
    }

    private static SportsSignInConfig ParseSportsSignIn(JsonElement? section)
    {
        var fallback = SportsSignInConfig.Default;
        // Each text goes into an HTTP header, and the game percent-decodes the token (R-024).
        string Value(string key, string value)
        {
            var text = Text(section, key, value, $"sports_sign_in.{key}");
            return !string.IsNullOrWhiteSpace(text) && text.All(c => c is >= ' ' and <= '~' and not '%')
                ? text
                : throw new ConfigException(
                    $"sports_sign_in.{key} must be plain printable text, not empty and without '%'.");
        }

        var lifetime = Number(
            section, "token_lifetime_seconds", fallback.TokenLifetimeSeconds,
            "sports_sign_in.token_lifetime_seconds");
        // R-024 section 4: the game renews a token 300 seconds before it expires.
        return lifetime >= 600
            ? new SportsSignInConfig(
                Value("token", fallback.Token),
                Value("token_version", fallback.TokenVersion),
                Value("session", fallback.Session),
                lifetime)
            : throw new ConfigException("sports_sign_in.token_lifetime_seconds must be at least 600.");
    }

    private static BlazeConfig ParseBlaze(JsonElement? blaze)
    {
        // 16 bytes are the packet header.
        const int Smallest = 16;
        const int Largest = 64 * 1024 * 1024;
        var max = Number(blaze, "max_packet_bytes", 1024 * 1024, "blaze.max_packet_bytes");
        if (max is < Smallest or > Largest)
        {
            throw new ConfigException($"blaze.max_packet_bytes must be from {Smallest} to {Largest}.");
        }

        var handlerError = Number(blaze, "handler_error_code", 1, "blaze.handler_error_code");
        if (handlerError == 0)
        {
            throw new ConfigException("blaze.handler_error_code must not be 0, which means no error.");
        }

        const string Label = "blaze.component_reply_error_codes";
        var codes = new Dictionary<int, int>();
        if (blaze is { } section && Section(section, "component_reply_error_codes", Label) is { } components)
        {
            foreach (var entry in components.EnumerateObject())
            {
                if (!ushort.TryParse(entry.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var component)
                    || !codes.TryAdd(component, Number(components, entry.Name, 0, $"{Label}: {component}")))
                {
                    throw new ConfigException(
                        $"{Label}: '{entry.Name}' is not a component number from 0 to 65535, or repeats one.");
                }
            }
        }

        var defaultError = Number(blaze, "default_reply_error_code", 1, "blaze.default_reply_error_code");
        var login = ParseLogin(blaze);
        return new BlazeConfig(
            max, handlerError, defaultError, codes, ParsePreAuth(blaze), login,
            ParseCardHouseLogin(blaze), ParseCardGrade(blaze), ParsePlayerType(blaze), ParseStartingCoins(blaze), ParseHub(blaze),
            ParseEntry(blaze), ParseSquadBattles(blaze, login.BlazeId), ParseRivals(blaze),
            ParseMatchSetup(blaze), ParseLineupRefusal(blaze), ParseStore(blaze),
            ParseDefaultStrategies(blaze), ParseJerseys(blaze));
    }

    // R-027: CARDHOUSE_ERR_NO_PLAYER_INFO. A success (0) with no club data crashes the game.
    private static int ParseCardHouseLogin(JsonElement? blaze)
    {
        const string Label = "blaze.card_house.login_error_code";
        var section = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var code = Number(section, "login_error_code", 67684, Label);
        return code != 0 ? code : throw new ConfigException($"{Label} must not be 0, which means success.");
    }

    // R-037 section 5: any error of a save becomes the same popup in the game.
    private static int ParseLineupRefusal(JsonElement? blaze)
    {
        const string Label = "blaze.card_house.lineup_refusal_error_code";
        var section = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var code = Number(section, "lineup_refusal_error_code", 1, Label);
        return code != 0 ? code : throw new ConfigException($"{Label} must not be 0, which means success.");
    }

    // T-134, R-041 section 4: one value per strategy number. The range of a value is not known, so only
    // the kind of number is checked; the length is what the game's own read needs.
    private static IReadOnlyList<long> ParseDefaultStrategies(JsonElement? blaze)
    {
        const string Label = "blaze.card_house.default_strategies";
        var section = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var values = List(section, "default_strategies", LineupShape.PlaceholderStrategies, Label, 0, int.MaxValue);
        return values.Count == LineupShape.StrategyValues
            ? values
            : throw new ConfigException($"{Label} must hold {LineupShape.StrategyValues} numbers, not {values.Count}.");
    }

    private static StoreConfig ParseStore(JsonElement? blaze)
    {
        const string Label = "blaze.card_house.store";
        var house = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var section = house is { } h ? Section(h, "store", Label) : null;
        var fallback = StoreConfig.Default;
        var open = section is { } s && s.TryGetProperty("open_packs", out _)
            ? Flag(section, "open_packs", $"{Label}.open_packs")
            : fallback.OpenPacks;

        int Code(string key, int value)
        {
            var code = Number(section, key, value, $"{Label}.{key}");
            return code != 0 ? code : throw new ConfigException($"{Label}.{key} must not be 0, which means success.");
        }

        return new StoreConfig(
            open,
            Code("not_enough_coins_error_code", fallback.NotEnoughCoinsErrorCode),
            Code("refusal_error_code", fallback.RefusalErrorCode),
            Code("active_card_error_code", fallback.ActiveCardErrorCode));
    }

    // Design 3.5, T-099: which players may become the starter club and how their card ratings are made.
    private static StarterSquadConfig ParseStarterClub(JsonElement? section)
    {
        var fallback = StarterSquadConfig.Default;
        var first = Number(section, "first_team", fallback.FirstTeam, "starter_club.first_team");
        var last = Number(section, "last_team", fallback.LastTeam, "starter_club.last_team");
        if (first > last)
        {
            throw new ConfigException("starter_club.first_team must not be above starter_club.last_team.");
        }

        var min = Number(section, "overall_min", fallback.OverallMin, "starter_club.overall_min");
        var max = Number(section, "overall_max", fallback.OverallMax, "starter_club.overall_max");
        if (min < 0 || max > 99 || min > max)
        {
            throw new ConfigException("starter_club.overall_min and overall_max must be from 0 to 99, the first not above the second.");
        }

        return new StarterSquadConfig(
            Number(section, "seed", fallback.Seed, "starter_club.seed"),
            first,
            last,
            section is { } s && s.TryGetProperty("require_portrait", out _)
                ? Flag(section, "require_portrait", "starter_club.require_portrait")
                : fallback.RequirePortrait,
            min,
            max,
            ParseFormula(section, "skater_ratings", fallback.SkaterRatings),
            ParseFormula(section, "goalie_ratings", fallback.GoalieRatings));
    }

    private static RatingFormula ParseFormula(JsonElement? section, string key, RatingFormula fallback)
    {
        var label = $"starter_club.{key}";
        if (section is not { } s || Section(s, key, label) is not { } formula)
        {
            return fallback;
        }

        foreach (var entry in formula.EnumerateObject())
        {
            if (!RatingFormula.Names.Contains(entry.Name))
            {
                throw new ConfigException($"{label}: '{entry.Name}' is not one of {string.Join(", ", RatingFormula.Names)}.");
            }
        }

        var ratings = new List<IReadOnlyList<AttributeWeight>>();
        foreach (var name in RatingFormula.Names)
        {
            var where = $"{label}.{name}";
            if (!formula.TryGetProperty(name, out var parts))
            {
                throw new ConfigException($"{where} is missing: a formula names all five card ratings.");
            }

            var weights = new List<AttributeWeight>();
            foreach (var part in Require(parts, JsonValueKind.Object, where).EnumerateObject())
            {
                var weight = Require(part.Value, JsonValueKind.Number, $"{where}: {part.Name}").GetDouble();
                if (part.Name.Length == 0 || weight is not (> 0 and < 1000))
                {
                    throw new ConfigException($"{where}: every attribute needs a name and a weight above 0 (and below 1000).");
                }

                weights.Add(new AttributeWeight(part.Name, weight));
            }

            ratings.Add(weights.Count > 0
                ? weights
                : throw new ConfigException($"{where} needs at least one attribute."));
        }

        return new RatingFormula(ratings);
    }

    // Design 3.7, REQ-040: the weight of each line, pair and goalie in the team's strength. The
    // lengths are those of the lineup.
    private static StrengthWeights ParseStrength(JsonElement? section)
    {
        const string Label = "strength.weights";
        var weights = section is { } s ? Section(s, "weights", Label) : null;
        var fallback = StrengthWeights.Default;
        IReadOnlyList<double> Read(string key, IReadOnlyList<double> value)
        {
            if (weights is not { } w || !w.TryGetProperty(key, out var list))
            {
                return value;
            }

            var read = Require(list, JsonValueKind.Array, $"{Label}.{key}").EnumerateArray()
                .Select(item => Require(item, JsonValueKind.Number, $"each entry of {Label}.{key}").GetDouble())
                .ToList();
            return read.Count == value.Count && read.All(n => n is >= 0 and < 1000)
                ? read
                : throw new ConfigException($"{Label}.{key} must hold {value.Count} numbers from 0 to below 1000.");
        }

        var result = new StrengthWeights(
            Read("forward_lines", fallback.ForwardLines),
            Read("defense_pairs", fallback.DefensePairs),
            Read("goalies", fallback.Goalies));
        return result.ForwardLines.Concat(result.DefensePairs).Concat(result.Goalies).Any(n => n > 0)
            ? result
            : throw new ConfigException($"{Label}: at least one weight must be above 0.");
    }

    // The card's grade field is one byte (R-029).
    private static int ParseCardGrade(JsonElement? blaze)
    {
        const string Label = "blaze.card_house.card_grade";
        var section = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var grade = Number(section, "card_grade", 1, Label);
        return grade is >= 0 and <= 255 ? grade : throw new ConfigException($"{Label} must be from 0 to 255.");
    }

    // T-133, R-041 section 2 and the owner's decision of 2026-12-05: one fixed player type for every card.
    // Only 1 is known to work (a skater shows "DFD", a goalie "HYB"); the width of the field is not known.
    private static int ParsePlayerType(JsonElement? blaze)
    {
        const string Label = "blaze.card_house.player_type";
        var section = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var type = Number(section, "player_type", 1, Label);
        return type is >= 0 and <= 255 ? type : throw new ConfigException($"{Label} must be from 0 to 255.");
    }

    // T-137, owner's decision of 2026-12-07 on R-043: the club's jersey team is a placeholder setting.
    // The width of the team field is not known; 65535 is far above the roster's team numbers.
    private static JerseyConfig ParseJerseys(JsonElement? blaze)
    {
        const string Label = "blaze.card_house.jerseys";
        var house = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var section = house is { } h ? Section(h, "jerseys", Label) : null;
        int Team(string key, int fallback)
        {
            var team = Number(section, key, fallback, $"{Label}.{key}");
            return team is >= 0 and <= ushort.MaxValue
                ? team
                : throw new ConfigException($"{Label}.{key} must be a team number from 0 to 65535.");
        }

        return new JerseyConfig(
            Team("club_team", JerseyConfig.Default.ClubTeam),
            Team("fallback_team", JerseyConfig.Default.FallbackTeam));
    }

    // The coins are sent as a signed 32 bit number (R-029 section 5).
    private static int ParseStartingCoins(JsonElement? blaze)
    {
        const string Label = "blaze.card_house.starting_coins";
        var section = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var coins = Number(section, "starting_coins", 10000, Label);
        return coins >= 0 ? coins : throw new ConfigException($"{Label} must not be negative.");
    }

    // R-034 section 5: the entry of a saved club. The consecutive days are a 16 bit number.
    private static EntryConfig ParseEntry(JsonElement? blaze)
    {
        const string Open = "blaze.card_house.open_saved_club";
        const string Days = "blaze.card_house.entry_consecutive_days";
        var section = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var fallback = EntryConfig.Default;
        var open = section is { } s && s.TryGetProperty("open_saved_club", out _)
            ? Flag(section, "open_saved_club", Open)
            : fallback.OpenSavedClub;
        var days = Number(section, "entry_consecutive_days", fallback.ConsecutiveDays, Days);
        return days is >= 0 and <= ushort.MaxValue
            ? new EntryConfig(open, days)
            : throw new ConfigException($"{Days} must be from 0 to {ushort.MaxValue}.");
    }

    // R-034: the values of the replies of the hub start.
    private static HubConfig ParseHub(JsonElement? blaze)
    {
        const string Label = "blaze.card_house.hub";
        var cardHouse = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var section = cardHouse is { } c ? Section(c, "hub", Label) : null;
        var fallback = HubConfig.Default;

        var numbers = List(section, "config_numbers", fallback.ConfigNumbers, $"{Label}.config_numbers", long.MinValue, long.MaxValue);
        if (numbers.Count < HubConfig.Smallest)
        {
            // R-034 section 3: the game reads number 144 without checking that it exists, and crashes.
            throw new ConfigException(
                $"{Label}.config_numbers must hold at least {HubConfig.Smallest} numbers, not {numbers.Count}.");
        }

        var left = Number(section, "daily_reward_seconds_left", fallback.DailyRewardSecondsLeft, $"{Label}.daily_reward_seconds_left");
        if (left <= 0)
        {
            // R-034 section 4: the game takes 0 or less as "a reward is available", which is not answered.
            throw new ConfigException($"{Label}.daily_reward_seconds_left must be above 0.");
        }

        var days = List(
            section, "daily_reward_days", fallback.DailyRewardDays.Select(d => (long)d).ToList(),
            $"{Label}.daily_reward_days", 0, ushort.MaxValue);
        if (days.Count == 0)
        {
            throw new ConfigException($"{Label}.daily_reward_days needs at least one day.");
        }

        int Short(string key, int value)
        {
            var number = Number(section, key, value, $"{Label}.{key}");
            return number is >= 0 and <= ushort.MaxValue
                ? number
                : throw new ConfigException($"{Label}.{key} must be from 0 to {ushort.MaxValue}.");
        }

        // R-035 section 5: the champions tile is refused, not filled; 0 would mean success.
        var seasonError = Number(
            section, "season_config_error_code", fallback.SeasonConfigErrorCode, $"{Label}.season_config_error_code");
        if (seasonError == 0)
        {
            throw new ConfigException($"{Label}.season_config_error_code must not be 0, which means success.");
        }

        var disabled = section is { } s && s.TryGetProperty("auction_house_disabled", out _)
            ? Flag(section, "auction_house_disabled", $"{Label}.auction_house_disabled")
            : fallback.AuctionHouseDisabled;

        return new HubConfig(
            numbers,
            left,
            days.Select(d => (int)d).ToList(),
            Short("favorite_team", fallback.FavoriteTeam),
            Short("hut_rush_season", fallback.HutRushSeason),
            Short("rivals_season", fallback.RivalsSeason),
            Short("squad_battles_season", fallback.SquadBattlesSeason),
            disabled,
            seasonError);
    }

    // A list of whole numbers within the bounds.
    private static IReadOnlyList<long> List(
        JsonElement? section, string key, IReadOnlyList<long> fallback, string label, long least, long most) =>
        section is { } s && s.TryGetProperty(key, out var value)
            ? Require(value, JsonValueKind.Array, label).EnumerateArray()
                .Select(item => Require(item, JsonValueKind.Number, $"each entry of {label}").TryGetInt64(out var number)
                    && number >= least && number <= most
                    ? number
                    : throw new ConfigException($"Each entry of {label} must be a whole number from {least} to {most}."))
                .ToList()
            : fallback;

    private static PreAuthConfig ParsePreAuth(JsonElement? blaze)
    {
        var section = blaze is { } b ? Section(b, "pre_auth", "blaze.pre_auth") : null;
        var clientId = Text(section, "client_id", PreAuthConfig.Default.ClientId, "blaze.pre_auth.client_id");
        const string Label = "blaze.pre_auth.config";
        if (section is not { } s || Section(s, "config", Label) is not { } pairs)
        {
            return PreAuthConfig.Default with { ClientId = clientId };
        }

        // The game compares the names without letter case (R-017).
        var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in pairs.EnumerateObject())
        {
            if (pair.Name.Length == 0)
            {
                throw new ConfigException($"{Label} holds an empty name.");
            }

            var value = Require(pair.Value, JsonValueKind.String, $"{Label}: {pair.Name}").GetString()!;
            if (!config.TryAdd(pair.Name, value))
            {
                throw new ConfigException($"{Label}: '{pair.Name}' repeats a name (letter case is ignored).");
            }
        }

        return new PreAuthConfig(clientId, config);
    }

    private static LoginConfig ParseLogin(JsonElement? blaze)
    {
        var section = blaze is { } b ? Section(b, "login", "blaze.login") : null;
        var fallback = LoginConfig.Default;
        int Id(string key, int value)
        {
            var id = Number(section, key, value, $"blaze.login.{key}");
            return id > 0 ? id : throw new ConfigException($"blaze.login.{key} must be above 0.");
        }

        string Name(string key, string value, int longest)
        {
            var text = Text(section, key, value, $"blaze.login.{key}");
            return text.Length > 0 && text.Length <= longest
                ? text
                : throw new ConfigException($"blaze.login.{key} must hold 1 to {longest} characters.");
        }

        // The name's limit is the game's field, less the end byte. R-022: from 34
        // characters the game does more with the session key, which was not studied.
        return new LoginConfig(
            Id("blaze_id", fallback.BlazeId),
            Id("persona_id", fallback.PersonaId),
            Id("account_id", fallback.AccountId),
            Name("display_name", fallback.DisplayName, 256),
            Name("session_key", fallback.SessionKey, 33));
    }

    private static int Number(JsonElement? section, string key, int fallback, string label) =>
        section is { } s && s.TryGetProperty(key, out var value)
            ? Require(value, JsonValueKind.Number, label).TryGetInt32(out var number)
                ? number
                : throw new ConfigException($"{label} must be a whole number that fits in 32 bits.")
            : fallback;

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
