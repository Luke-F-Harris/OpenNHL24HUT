namespace Hut.Core.Matches;

/// <summary>A card's position and its numbers of one match, as the game sends them.</summary>
/// <param name="Position">5 is a goalie.</param>
/// <param name="Stats">
/// Five numbers (R-040 section 4). A skater: games, goals, assists, plus/minus, penalty minutes.
/// A goalie: games, wins, seconds played, goals against, shots against.
/// </param>
public sealed record CardNumbers(long Position, IReadOnlyList<long> Stats);

/// <summary>
/// The result of a Rivals match from the numbers of the club's cards (T-151). The game sends no
/// result report for Rivals, only the cards (R-055). It sends them too when a match is quit, so a
/// match counts as played out only if the goalies were on the ice for about the length of one.
/// </summary>
public static class RivalsResult
{
    private const int GoaliePosition = 5;

    // The game clock: three periods of 20 minutes, whatever the period length setting (R-040).
    private const long Regulation = 3600;

    // The end of the five-minute overtime after which a shootout comes (R-040, two matches).
    private const long BeforeShootout = Regulation + 300;

    /// <summary>
    /// The score, or null for a match that was not played out. The club's goals are its skaters'
    /// goals, the opponent's are those against its goalies; a goal into an empty net is therefore
    /// not counted. More goalie seconds than three periods have means overtime. A shootout's goals
    /// are on no card: the winner is told by the goalie's "wins" and gets one goal, as on the end
    /// screen.
    /// </summary>
    /// <param name="cards">The club's cards.</param>
    /// <param name="finishedAfterSeconds">The fewest goalie seconds of a match that was played out.</param>
    public static MatchScore? Read(IReadOnlyList<CardNumbers> cards, int finishedAfterSeconds)
    {
        if (cards.Any(c => c.Stats.Count < 5))
        {
            return null;
        }

        var goalies = cards.Where(c => c.Position == GoaliePosition).ToList();
        var seconds = goalies.Sum(c => c.Stats[2]);
        if (goalies.Count == 0 || seconds < finishedAfterSeconds)
        {
            return null;
        }

        var scored = (int)Math.Clamp(cards.Where(c => c.Position != GoaliePosition).Sum(c => c.Stats[1]), 0, 999);
        var against = (int)Math.Clamp(goalies.Sum(c => c.Stats[3]), 0, 999);
        var overtime = seconds > Regulation;
        if (scored != against)
        {
            return new MatchScore(scored, against, overtime, false);
        }

        if (goalies.Any(c => c.Stats[1] > 0))
        {
            return new MatchScore(scored + 1, against, true, true);
        }

        // Level and not won: lost in a shootout, or left while it was still open.
        return seconds == BeforeShootout ? new MatchScore(scored, against + 1, true, true) : null;
    }

    /// <summary>The assists of the club's skaters in the match (a skater's third number); 0 for numbers it cannot read.</summary>
    public static int Assists(IReadOnlyList<CardNumbers> cards) =>
        (int)Math.Clamp(cards.Where(c => c.Position != GoaliePosition && c.Stats.Count >= 5).Sum(c => c.Stats[2]), 0, 9999);
}
