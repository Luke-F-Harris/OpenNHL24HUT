using System.Globalization;
using System.Text.Json;
using Hut.Core.Matches;

namespace Hut.Core.Config;

/// <summary>What is recorded of a played match (T-119; config section matches).</summary>
/// <param name="RankedByMode">
/// The game modes whose matches are stored, by the game's mode number, and whether each is ranked
/// (REQ-031). A mode not named here is not stored.
/// </param>
/// <param name="Rewards">The coins a finished match credits, by outcome: placeholders.</param>
/// <param name="RefusalErrorCode">The error a match report that cannot be recorded is answered with; never 0.</param>
/// <param name="RivalsFinishedAfterSeconds">
/// The fewest seconds the goalies' cards show after a Rivals match that was played out (T-151).
/// </param>
/// <param name="RivalsRemovalAfterSeconds">
/// How long after the cards of a Rivals match the game is told it was removed from the match, if
/// it has not opened the end screens by itself before (T-151, R-055).
/// </param>
public sealed record MatchConfig(
    IReadOnlyDictionary<int, bool> RankedByMode,
    MatchRewards Rewards,
    int RefusalErrorCode,
    int RivalsFinishedAfterSeconds = 3480,
    int RivalsRemovalAfterSeconds = 120)
{
    /// <summary>GameMode of a Squad Battles match (R-040 section 2).</summary>
    public const int SquadBattlesMode = 72;

    /// <summary>GameMode of a Rivals match (R-051).</summary>
    public const int RivalsMode = 73;

    /// <summary>GameMode of a Champions match (R-063, R-065).</summary>
    public const int ChampionsMode = 51;

    // The most one match may be set to credit.
    internal const int LargestReward = 1_000_000;

    // Squad Battles is unranked: the owner, 2026-12-04 (ADR-0011). Rivals is ranked (ADR-0006),
    // and so is Champions (ADR-0012).
    public static MatchConfig Default { get; } = new(
        new Dictionary<int, bool> { [SquadBattlesMode] = false, [RivalsMode] = true, [ChampionsMode] = true },
        new MatchRewards(600, 400, 300),
        1);
}

public sealed partial record HutConfig
{
    private const string Ranked = "ranked";
    private const string Unranked = "unranked";

    private static MatchConfig ParseMatches(JsonElement? section)
    {
        var fallback = MatchConfig.Default;
        var modes = fallback.RankedByMode;
        const string Kinds = "matches.mode_kinds";
        if (section is { } s && Section(s, "mode_kinds", Kinds) is { } named)
        {
            var read = new Dictionary<int, bool>();
            foreach (var entry in named.EnumerateObject())
            {
                if (!int.TryParse(entry.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var mode))
                {
                    throw new ConfigException($"{Kinds}: '{entry.Name}' is not a game mode number.");
                }

                var kind = Text(named, entry.Name, "", $"{Kinds}: {mode}");
                if (kind is not (Ranked or Unranked))
                {
                    throw new ConfigException($"{Kinds}: {mode} must be \"{Ranked}\" or \"{Unranked}\".");
                }

                if (!read.TryAdd(mode, kind == Ranked))
                {
                    throw new ConfigException($"{Kinds}: mode {mode} is named twice.");
                }
            }

            modes = read;
        }

        var rewards = section is { } m ? Section(m, "rewards", "matches.rewards") : null;
        int Reward(string key, int value) =>
            Bounded(rewards, key, value, $"matches.rewards.{key}", 0, MatchConfig.LargestReward);

        var refusal = Number(section, "refusal_error_code", fallback.RefusalErrorCode, "matches.refusal_error_code");
        if (refusal == 0)
        {
            throw new ConfigException("matches.refusal_error_code must not be 0, which means success.");
        }

        return new MatchConfig(
            modes,
            new MatchRewards(
                Reward("win", fallback.Rewards.Win),
                Reward("overtime_loss", fallback.Rewards.OvertimeLoss),
                Reward("loss", fallback.Rewards.Loss)),
            refusal,
            Bounded(
                section, "rivals_finished_after_seconds", fallback.RivalsFinishedAfterSeconds,
                "matches.rivals_finished_after_seconds", 0, 3600),
            Bounded(
                section, "rivals_removal_after_seconds", fallback.RivalsRemovalAfterSeconds,
                "matches.rivals_removal_after_seconds", 0, 3600));
    }
}
