using Hut.Core.Matches;

namespace Hut.Core.Milestones;

/// <summary>What a recorded match tells the milestones.</summary>
/// <param name="Mode">The game's mode number of the match.</param>
/// <param name="Score">The result, from the player's side.</param>
/// <param name="Assists">The assists of the player's cards; 0 when the match's report holds none (only a Rivals match's cards do).</param>
public sealed record MatchFacts(int Mode, MatchScore Score, int Assists = 0);

/// <summary>
/// The counting rules of the milestones (T-166, REQ-026, R-059 section 4): what one recorded match
/// adds to each milestone. Pure: no stored state, so the result is the same for any order of
/// matches, and the store makes a match count once.
/// </summary>
public static class MilestoneCounter
{
    /// <summary>
    /// The amount a match adds to every milestone it adds to (never 0, never a milestone twice).
    /// A match counts for a milestone of mode 0 and for one of its own mode. A level score is no
    /// recorded match and adds nothing.
    /// </summary>
    public static IReadOnlyList<MilestoneIncrement> Count(MilestoneConfig milestones, MatchFacts match)
    {
        var score = match.Score;
        if (score.For == score.Against)
        {
            return [];
        }

        var won = score.For > score.Against;
        var increments = new List<MilestoneIncrement>();
        foreach (var milestone in milestones.All.Where(m => m.Mode == 0 || m.Mode == match.Mode))
        {
            var amount = milestone.Event switch
            {
                MilestoneEvent.GamesPlayed => 1,
                MilestoneEvent.Wins => won ? 1 : 0,
                MilestoneEvent.OvertimeWins => won && (score.Overtime || score.Shootout) ? 1 : 0,
                MilestoneEvent.Goals => Math.Max(score.For, 0),
                MilestoneEvent.Assists => Math.Max(match.Assists, 0),
                MilestoneEvent.Shutouts => won && score.Against == 0 ? 1 : 0,
                _ => 0,
            };
            if (amount > 0)
            {
                increments.Add(new MilestoneIncrement(milestone.Id, amount, milestone.Goal));
            }
        }

        return increments;
    }
}
