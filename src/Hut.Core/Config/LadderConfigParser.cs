using System.Globalization;
using System.Text.Json;
using Hut.Core.Packs;
using Hut.Core.Rivals;

namespace Hut.Core.Config;

public sealed partial record HutConfig
{
    /// <summary>The rules of the local Rivals ladder (T-152; config section rivals).</summary>
    public LadderConfig Ladder { get; init; } = LadderConfig.Default;

    private static LadderConfig ParseLadder(JsonElement? section, PackConfig packs)
    {
        var fallback = LadderConfig.Default;
        var points = section is { } s ? Section(s, "points", "rivals.points") : null;
        int Points(string key, int value, int least) => Bounded(points, key, value, $"rivals.points.{key}", least, 1000);

        var promotion = Real(section, "promotion_from", fallback.PromotionFraction, "rivals.promotion_from", 1);
        var relegation = Real(section, "relegation_up_to", fallback.RelegationFraction, "rivals.relegation_up_to", 1);
        var upper = Real(section, "upper_reward_tier_from", fallback.UpperTierFraction, "rivals.upper_reward_tier_from", 1);
        if (relegation >= promotion || upper < relegation || upper > promotion)
        {
            throw new ConfigException(
                "rivals: relegation_up_to must be below promotion_from, and upper_reward_tier_from between the two.");
        }

        var bonus = section is { } b ? Section(b, "opponent_bonus", "rivals.opponent_bonus") : null;
        return new LadderConfig(
            Bounded(section, "game_mode", fallback.GameMode, "rivals.game_mode", 0, int.MaxValue),
            Bounded(section, "period_matches", fallback.PeriodMatches, "rivals.period_matches", 1, 1000),
            Points("win", fallback.WinPoints, 1),
            Points("overtime_loss", fallback.OvertimeLossPoints, 0),
            Points("loss", fallback.LossPoints, 0),
            promotion,
            relegation,
            upper,
            ParsePeriodRewards(section, packs, fallback.Rewards),
            ParseDivisionBonus(bonus, fallback.DivisionBonus),
            Real(bonus, "streak_step", fallback.StreakStep, "rivals.opponent_bonus.streak_step", 99),
            Bounded(bonus, "streak_cap", fallback.StreakCap, "rivals.opponent_bonus.streak_cap", 0, 1000))
        {
            CpuDifficulty = ParseCpuDifficulty(section, fallback.CpuDifficulty),
        };
    }

    private static IReadOnlyList<int> ParseCpuDifficulty(JsonElement? section, IReadOnlyList<int> fallback)
    {
        const string Label = "rivals.cpu_difficulty";
        if (section is not { } s || Section(s, "cpu_difficulty", Label) is not { } table)
        {
            return fallback;
        }

        return Enumerable.Range(1, LadderConfig.Divisions).Select(division =>
        {
            var key = division.ToString(CultureInfo.InvariantCulture);
            return table.TryGetProperty(key, out _)
                ? Bounded(table, key, 0, $"{Label}.{key}", 0, LadderConfig.HighestDifficulty)
                : throw new ConfigException($"{Label}.{key} is missing: every division needs its difficulty.");
        }).ToList();
    }

    private static IReadOnlyList<IReadOnlyList<PeriodReward>> ParsePeriodRewards(
        JsonElement? section, PackConfig packs, IReadOnlyList<IReadOnlyList<PeriodReward>> fallback)
    {
        const string Label = "rivals.rewards";
        if (section is not { } s || Section(s, "rewards", Label) is not { } table)
        {
            // Settings that define their own packs may lack one the default table names.
            return fallback
                .Select(d => (IReadOnlyList<PeriodReward>)d
                    .Select(r => r with { Packs = r.Packs.Where(id => packs.Find(id) is not null).ToList() })
                    .ToList())
                .ToList();
        }

        return Enumerable.Range(1, LadderConfig.Divisions).Select(division =>
        {
            var where = $"{Label}.{division}";
            if (!table.TryGetProperty(division.ToString(CultureInfo.InvariantCulture), out var tiers)
                || Require(tiers, JsonValueKind.Array, where).GetArrayLength() != LadderConfig.Tiers)
            {
                throw new ConfigException($"{where} must list {LadderConfig.Tiers} rewards: one for each tier of every division.");
            }

            return (IReadOnlyList<PeriodReward>)tiers.EnumerateArray().Select(item =>
            {
                var reward = Require(item, JsonValueKind.Object, $"each entry of {where}");
                var coins = Bounded(reward, "coins", 0, $"{where}: coins", 0, MatchConfig.LargestReward);
                var named = List(reward, "packs", [], $"{where}: packs", 1, int.MaxValue).Select(id => (int)id).ToList();
                foreach (var id in named.Where(id => packs.Find(id) is null))
                {
                    throw new ConfigException($"{where}: {id} is no pack of packs.definitions.");
                }

                return new PeriodReward(coins, named);
            }).ToList();
        }).ToList();
    }

    private static IReadOnlyList<double> ParseDivisionBonus(JsonElement? bonus, IReadOnlyList<double> fallback)
    {
        const string Label = "rivals.opponent_bonus.division";
        if (bonus is not { } b || Section(b, "division", Label) is not { } table)
        {
            return fallback;
        }

        return Enumerable.Range(1, LadderConfig.Divisions).Select(division =>
        {
            var key = division.ToString(CultureInfo.InvariantCulture);
            return table.TryGetProperty(key, out _)
                ? Real(table, key, 0, $"{Label}.{key}", 99)
                : throw new ConfigException($"{Label}.{key} is missing: every division needs its bonus.");
        }).ToList();
    }

    // A number from 0 to the most.
    private static double Real(JsonElement? section, string key, double fallback, string label, double most)
    {
        if (section is not { } s || !s.TryGetProperty(key, out var value))
        {
            return fallback;
        }

        var number = Require(value, JsonValueKind.Number, label).GetDouble();
        return number >= 0 && number <= most
            ? number
            : throw new ConfigException($"{label} must be from 0 to {most.ToString(CultureInfo.InvariantCulture)}.");
    }
}
