using System.Text.Json;
using Hut.Core.Champions;
using Hut.Core.Packs;
using Hut.Core.Rivals;

namespace Hut.Core.Config;

public sealed partial record HutConfig
{
    /// <summary>The rules of local Champions (T-176; config section champions).</summary>
    public ChampionsConfig Champions { get; init; } = ChampionsConfig.Default;

    private static ChampionsConfig ParseChampions(JsonElement? section, PackConfig packs)
    {
        var fallback = ChampionsConfig.Default;
        var modes = List(
            section, "qualify_modes", fallback.QualifyModes.Select(m => (long)m).ToList(),
            "champions.qualify_modes", 0, int.MaxValue);
        if (modes.Count == 0)
        {
            throw new ConfigException("champions.qualify_modes must hold at least one mode number.");
        }

        var matches = Bounded(section, "run_matches", fallback.RunMatches, "champions.run_matches", 1, 1000);
        var match = section is { } s ? Section(s, "match", "champions.match") : null;
        return new ChampionsConfig(
            modes.Select(m => (int)m).ToList(),
            Bounded(section, "qualify_wins", fallback.QualifyWins, "champions.qualify_wins", 1, 1000),
            matches,
            ParseChampionsRewards(section, packs, matches, fallback.Rewards),
            Real(section, "opponent_bonus", fallback.OpponentBonus, "champions.opponent_bonus", 99),
            Real(section, "win_step", fallback.WinStep, "champions.win_step", 99),
            Bounded(
                section, "cpu_difficulty", fallback.CpuDifficulty, "champions.cpu_difficulty", 0,
                LadderConfig.HighestDifficulty),
            ParseMatchSettings(match, "champions.match", fallback.Match));
    }

    private static IReadOnlyList<ChampionsReward> ParseChampionsRewards(
        JsonElement? section, PackConfig packs, int matches, IReadOnlyList<ChampionsReward> fallback)
    {
        const string Label = "champions.rewards";
        // Settings that define their own packs may lack one the default table names.
        var rewards = Items(section, "rewards", Label)?.Select(item =>
        {
            var coins = Bounded(item, "coins", 0, $"{Label}: coins", 0, MatchConfig.LargestReward);
            var named = List(item, "packs", [], $"{Label}: packs", 1, int.MaxValue).Select(id => (int)id).ToList();
            foreach (var id in named.Where(id => packs.Find(id) is null))
            {
                throw new ConfigException($"{Label}: {id} is no pack of packs.definitions.");
            }

            return new ChampionsReward(coins, named);
        }).ToList()
            ?? fallback.Select(r => r with { Packs = r.Packs.Where(id => packs.Find(id) is not null).ToList() }).ToList();

        return rewards.Count == matches + 1
            ? rewards
            : throw new ConfigException(
                $"{Label} must list {matches + 1} rewards: one for each number of wins of champions.run_matches, 0 included.");
    }
}
