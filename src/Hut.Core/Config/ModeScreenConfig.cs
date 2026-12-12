using System.Text.Json;
using Hut.Core.Starter;

namespace Hut.Core.Config;

/// <summary>One tier of a Squad Battles season: sent in the season state and, as a rank, in the ranks.</summary>
public sealed record SquadBattlesTierConfig(string Name, string Description, int BattlePoints);

/// <summary>
/// One club of the local list the Squad Battles opponents are drawn from (REQ-042). It names no
/// players: they are generated from the catalog (T-113).
/// </summary>
public sealed record SquadBattlesClubConfig(string Name, string Abbreviation, int Logo, int Difficulty);

/// <summary>
/// What the Squad Battles replies hold (T-112, R-036 sections 1 and 2): the season state (4000),
/// the user state with its opponents (4001) and the ranks (4005). All are placeholders.
/// </summary>
/// <param name="Tiers">
/// At least one. The season state and the ranks are both made from this list, so there are never
/// fewer ranks than tiers: an empty rank list crashes the game (R-036 section 8).
/// </param>
/// <param name="Tier">The user's tier, its place in <paramref name="Tiers"/> from 1.</param>
/// <param name="MaxPoints">At least <see cref="SmallestPoints"/> numbers, sent with each opponent.</param>
/// <param name="Opponents">The local list of clubs; <paramref name="OpponentCount"/> of them are listed.</param>
/// <param name="OpponentSeed">With the season's number and the same catalog it gives the same opponents.</param>
/// <param name="OpponentOverallMin">Lowest overall rating of a player of an opponent.</param>
/// <param name="OpponentOverallMax">Highest overall rating of a player of an opponent.</param>
/// <param name="UnknownOpponentErrorCode">The error a squad request for no listed opponent gets; never 0.</param>
public sealed record SquadBattlesConfig(
    int SeasonId,
    string SeasonName,
    int SeasonEndsInSeconds,
    int NextSeasonStartsInSeconds,
    int ReplayCost,
    IReadOnlyList<SquadBattlesTierConfig> Tiers,
    int Tier,
    int Rank,
    int RankType,
    int RefreshesLeft,
    int Difficulty,
    int PeriodLength,
    IReadOnlyList<int> MaxPoints,
    int FirstOpponentUserId,
    int FirstPoolId,
    IReadOnlyList<SquadBattlesClubConfig> Opponents,
    int OpponentCount,
    int OpponentSeed,
    int OpponentOverallMin,
    int OpponentOverallMax,
    int UnknownOpponentErrorCode)
{
    /// <summary>The length of the points list that was run (R-036); what the game does with less is unknown.</summary>
    public const int SmallestPoints = 25;

    public static SquadBattlesConfig Default { get; } = new(
        1,
        "Local season",
        7 * 24 * 60 * 60,
        8 * 24 * 60 * 60,
        0,
        Enumerable.Range(1, 5).Select(n => new SquadBattlesTierConfig($"Tier {n}", $"Tier {n}", 1000 * (n - 1))).ToList(),
        1,
        1,
        0,
        1,
        2,
        5,
        Enumerable.Range(0, SmallestPoints).Select(n => 1000 + (10 * n)).ToList(),
        2000000101,
        11,
        [
            new("Local Owls", "LOW", 5, 2),
            new("Local Bears", "LBR", 8, 2),
            new("Local Foxes", "LFX", 12, 2),
            new("Local Rams", "LRM", 20, 2),
            new("Local Wolves", "LWV", 2, 2),
            new("Local Hawks", "LHK", 15, 2),
            new("Local Otters", "LOT", 24, 2),
            new("Local Lynx", "LLX", 27, 2),
        ],
        4,
        2024,
        74,
        86,
        1);
}

/// <summary>One of the two tiers of the Rivals user state.</summary>
public sealed record RivalsTierConfig(int Tier, int Asset, string Name, int MinPoints, int MaxPoints);

/// <summary>
/// The match settings of the Rivals user state, which the Rivals screen shows (R-010, R-036). The
/// last three are the rules of the match (R-056): a rule the reply leaves out is "off" (0), so
/// without them no penalty, offside or icing is called. Values as the game names them in its
/// type tables: icing 0 off, 1 on, 2 no-touch, 3 hybrid; offsides 0 off, 1 on, 2 delayed;
/// penalties 0 to 4 (0 none).
/// </summary>
public sealed record RivalsMatchConfig(
    int SkillLevel, int PeriodLength, int PeriodCount, int LineupSize, int GameType, int GameplayStyle,
    int Icing, int Offsides, int Penalties);

/// <summary>
/// What the Rivals replies hold (T-112, R-036 sections 1 and 3): the user state (4103) and the
/// error the two reward requests (4100, 4102) are refused with. All are placeholders.
/// </summary>
/// <param name="ScheduleId">Above 0, or the Rivals tile cannot be selected.</param>
public sealed record RivalsConfig(
    int ScheduleId,
    int SeasonEndsInSeconds,
    int Division,
    int DivisionAsset,
    int SkillRating,
    int GamesRemaining,
    RivalsTierConfig CurrentTier,
    RivalsTierConfig NextTier,
    RivalsMatchConfig Match,
    int Theme,
    int ThemeAsset,
    string RulesText,
    string RulesButtonText,
    int RewardsErrorCode)
{
    /// <summary>
    /// How far a Rivals opponent's target strength may be from the player's, either way (REQ-041,
    /// design 3.7; T-150).
    /// </summary>
    public int OpponentBand { get; init; } = 2;

    /// <summary>
    /// The Rivals opponents' user numbers start here: each setup gets one of the 100000 from it
    /// (T-150). None may be the signed-in user's or a Squad Battles opponent's.
    /// </summary>
    public int FirstOpponentUserId { get; init; } = 2_100_000_000;

    public static RivalsConfig Default { get; } = new(
        1,
        7 * 24 * 60 * 60,
        1,
        1,
        500,
        10,
        new(1, 1, "Local tier", 0, 100),
        new(2, 2, "Next tier", 100, 200),
        new(2, 5, 3, 5, 0, 2, 3, 1, 2),
        0,
        0,
        "Local rules",
        "Rules",
        1);
}

public sealed partial record HutConfig
{
    // Ten years: far enough, and the date still fits the replies' unsigned 32 bits.
    private const int LongestAhead = 10 * 365 * 24 * 60 * 60;

    private static SquadBattlesConfig ParseSquadBattles(JsonElement? blaze, int userId)
    {
        const string Label = "blaze.card_house.squad_battles";
        var cardHouse = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var section = cardHouse is { } c ? Section(c, "squad_battles", Label) : null;
        var fallback = SquadBattlesConfig.Default;
        int Value(string key, int value, int least, int most) => Bounded(section, key, value, $"{Label}.{key}", least, most);

        var tiers = Items(section, "tiers", $"{Label}.tiers")?.Select(item =>
        {
            var where = $"each entry of {Label}.tiers";
            var name = Name(item, "name", "", $"{where}: name", 64);
            return new SquadBattlesTierConfig(
                name,
                Text(item, "description", name, $"{where}: description"),
                Bounded(item, "battle_points", 0, $"{where}: battle_points", 0, int.MaxValue));
        }).ToList() ?? fallback.Tiers;
        if (tiers.Count is 0 or > byte.MaxValue)
        {
            // R-036 section 8: an empty rank list crashes the game.
            throw new ConfigException($"{Label}.tiers must hold 1 to {byte.MaxValue} tiers.");
        }

        var points = List(
            section, "max_points", fallback.MaxPoints.Select(p => (long)p).ToList(), $"{Label}.max_points", 0, int.MaxValue);
        if (points.Count < SquadBattlesConfig.SmallestPoints)
        {
            throw new ConfigException(
                $"{Label}.max_points must hold at least {SquadBattlesConfig.SmallestPoints} numbers.");
        }

        var difficulty = Value("difficulty", fallback.Difficulty, 0, byte.MaxValue);
        var opponents = Items(section, "opponents", $"{Label}.opponents")?.Select(item =>
        {
            var where = $"each entry of {Label}.opponents";
            return new SquadBattlesClubConfig(
                Name(item, "name", "", $"{where}: name", 64),
                Name(item, "abbreviation", "", $"{where}: abbreviation", 4),
                Bounded(item, "logo", 0, $"{where}: logo", 0, int.MaxValue),
                Bounded(item, "difficulty", difficulty, $"{where}: difficulty", 0, byte.MaxValue));
        }).ToList() ?? fallback.Opponents;
        if (opponents.Count is 0 or > byte.MaxValue)
        {
            throw new ConfigException($"{Label}.opponents must hold 1 to {byte.MaxValue} opponents.");
        }

        var count = Value("opponent_count", Math.Min(fallback.OpponentCount, opponents.Count), 1, opponents.Count);
        var lowest = Value("opponent_overall_min", fallback.OpponentOverallMin, 0, StarterSquad.HighestRating);
        var highest = Value("opponent_overall_max", fallback.OpponentOverallMax, 0, StarterSquad.HighestRating);
        if (highest < lowest)
        {
            throw new ConfigException($"{Label}.opponent_overall_max must not be below opponent_overall_min.");
        }

        var unknown = Number(
            section, "unknown_opponent_error_code", fallback.UnknownOpponentErrorCode, $"{Label}.unknown_opponent_error_code");
        if (unknown == 0)
        {
            throw new ConfigException($"{Label}.unknown_opponent_error_code must not be 0, which means success.");
        }

        var firstUser = Value("first_opponent_user_id", fallback.FirstOpponentUserId, 1, int.MaxValue - byte.MaxValue);
        if (userId >= firstUser && userId < (long)firstUser + count)
        {
            throw new ConfigException(
                $"{Label}.first_opponent_user_id gives an opponent the number of the signed-in user (blaze.login.blaze_id).");
        }

        var ends = Value("season_ends_in_seconds", fallback.SeasonEndsInSeconds, 1, LongestAhead);
        var next = Value("next_season_starts_in_seconds", Math.Max(fallback.NextSeasonStartsInSeconds, ends), 1, LongestAhead);
        if (next < ends)
        {
            throw new ConfigException($"{Label}.next_season_starts_in_seconds must not be below season_ends_in_seconds.");
        }

        return new SquadBattlesConfig(
            Value("season_id", fallback.SeasonId, 1, ushort.MaxValue),
            Name(section, "season_name", fallback.SeasonName, $"{Label}.season_name", 64),
            ends,
            next,
            Value("replay_cost", fallback.ReplayCost, 0, int.MaxValue),
            tiers,
            Value("tier", fallback.Tier, 1, tiers.Count),
            Value("rank", fallback.Rank, 0, int.MaxValue),
            // SquadBattlesRankType: absolute 0, percent 1, unranked 2.
            Value("rank_type", fallback.RankType, 0, 2),
            Value("refreshes_left", fallback.RefreshesLeft, 0, byte.MaxValue),
            difficulty,
            Value("period_length", fallback.PeriodLength, 0, byte.MaxValue),
            points.Select(p => (int)p).ToList(),
            firstUser,
            Value("first_pool_id", fallback.FirstPoolId, 1, int.MaxValue - byte.MaxValue),
            opponents,
            count,
            Number(section, "opponent_seed", fallback.OpponentSeed, $"{Label}.opponent_seed"),
            lowest,
            highest,
            unknown);
    }

    private static RivalsConfig ParseRivals(JsonElement? blaze)
    {
        const string Label = "blaze.card_house.rivals";
        var cardHouse = blaze is { } b ? Section(b, "card_house", "blaze.card_house") : null;
        var section = cardHouse is { } c ? Section(c, "rivals", Label) : null;
        var fallback = RivalsConfig.Default;
        int Value(string key, int value, int most, int least = 0) => Bounded(section, key, value, $"{Label}.{key}", least, most);
        JsonElement? Part(string key) => section is { } s ? Section(s, key, $"{Label}.{key}") : null;

        RivalsTierConfig Tier(string key, RivalsTierConfig value)
        {
            var part = Part(key);
            int Field(string name, int of, int most) => Bounded(part, name, of, $"{Label}.{key}.{name}", 0, most);
            return new RivalsTierConfig(
                Field("tier", value.Tier, byte.MaxValue),
                Field("asset", value.Asset, byte.MaxValue),
                Name(part, "name", value.Name, $"{Label}.{key}.name", 64),
                Field("min_points", value.MinPoints, ushort.MaxValue),
                Field("max_points", value.MaxPoints, ushort.MaxValue));
        }

        var error = Number(section, "rewards_error_code", fallback.RewardsErrorCode, $"{Label}.rewards_error_code");
        if (error == 0)
        {
            throw new ConfigException($"{Label}.rewards_error_code must not be 0, which means success.");
        }

        return new RivalsConfig(
            Value("schedule_id", fallback.ScheduleId, byte.MaxValue, least: 1),
            Value("season_ends_in_seconds", fallback.SeasonEndsInSeconds, LongestAhead, least: 1),
            Value("division", fallback.Division, byte.MaxValue),
            Value("division_asset", fallback.DivisionAsset, byte.MaxValue),
            Value("skill_rating", fallback.SkillRating, ushort.MaxValue),
            Value("games_remaining", fallback.GamesRemaining, byte.MaxValue),
            Tier("current_tier", fallback.CurrentTier),
            Tier("next_tier", fallback.NextTier),
            ParseMatchSettings(Part("match"), $"{Label}.match", fallback.Match),
            Value("theme", fallback.Theme, byte.MaxValue),
            Value("theme_asset", fallback.ThemeAsset, byte.MaxValue),
            Text(section, "rules_text", fallback.RulesText, $"{Label}.rules_text"),
            Text(section, "rules_button_text", fallback.RulesButtonText, $"{Label}.rules_button_text"),
            error)
        {
            OpponentBand = Value("opponent_band", fallback.OpponentBand, StarterSquad.HighestRating),
            FirstOpponentUserId = Value(
                "first_opponent_user_id", fallback.FirstOpponentUserId, int.MaxValue - 100_000, least: 1),
        };
    }

    // The match settings of a section, 0 to 255 each.
    private static RivalsMatchConfig ParseMatchSettings(JsonElement? match, string label, RivalsMatchConfig fallback)
    {
        int Setting(string name, int value) => Bounded(match, name, value, $"{label}.{name}", 0, byte.MaxValue);

        return new RivalsMatchConfig(
            Setting("skill_level", fallback.SkillLevel),
            Setting("period_length", fallback.PeriodLength),
            Setting("period_count", fallback.PeriodCount),
            Setting("lineup_size", fallback.LineupSize),
            Setting("game_type", fallback.GameType),
            Setting("gameplay_style", fallback.GameplayStyle),
            Setting("icing", fallback.Icing),
            Setting("offsides", fallback.Offsides),
            Setting("penalties", fallback.Penalties));
    }

    private static int Bounded(JsonElement? section, string key, int fallback, string label, int least, int most)
    {
        var number = Number(section, key, fallback, label);
        return number >= least && number <= most
            ? number
            : throw new ConfigException($"{label} must be from {least} to {most}.");
    }

    // A text of 1 to the longest number of characters.
    private static string Name(JsonElement? section, string key, string fallback, string label, int longest)
    {
        var text = Text(section, key, fallback, label);
        return text.Length > 0 && text.Length <= longest
            ? text
            : throw new ConfigException($"{label} must hold 1 to {longest} characters.");
    }

    // The objects of a list, or null if the key is absent.
    private static List<JsonElement?>? Items(JsonElement? section, string key, string label) =>
        section is { } s && s.TryGetProperty(key, out var value)
            ? Require(value, JsonValueKind.Array, label).EnumerateArray()
                .Select(item => (JsonElement?)Require(item, JsonValueKind.Object, $"each entry of {label}"))
                .ToList()
            : null;
}
