using Hut.Core.Matches;

namespace Hut.Core.Tests.Matches;

/// <summary>
/// The score of a Rivals match from the numbers of the club's cards (T-151; R-040 section 4,
/// R-055). A skater's numbers are games, goals, assists, plus/minus, penalty minutes; a goalie's
/// games, wins, seconds played, goals against, shots against. The shapes are those of logged
/// matches; the numbers are made up.
/// </summary>
public class RivalsResultTests
{
    private const int FinishedAfter = 3480;

    private static CardNumbers Skater(int goals) => new(1, [1, goals, 0, 0, 0]);

    private static CardNumbers Goalie(int wins, int seconds, int against) => new(5, [1, wins, seconds, against, 20]);

    private static CardNumbers Bench => new(5, [0, 0, 0, 0, 0]);

    private static MatchScore? Read(params CardNumbers[] cards) => RivalsResult.Read(cards, FinishedAfter);

    [Fact]
    public void A_regulation_win_adds_up_the_skaters_goals_and_the_goals_against_the_goalie() =>
        Assert.Equal(new MatchScore(3, 1, false, false), Read(Skater(2), Skater(1), Skater(0), Goalie(1, 3600, 1), Bench));

    [Fact]
    public void A_regulation_loss_adds_up_both_goalies() =>
        Assert.Equal(new MatchScore(0, 6, false, false), Read(Skater(0), Goalie(0, 2827, 5), Goalie(0, 773, 1)));

    // A goalie off the ice for a while (an extra skater) plays fewer seconds than the match has.
    [Fact]
    public void A_regulation_match_with_the_goalie_pulled_for_a_while_still_counts() =>
        Assert.Equal(new MatchScore(3, 0, false, false), Read(Skater(3), Goalie(1, 3558, 0), Bench));

    [Theory]
    [InlineData(1, 0, 3850, 1, 0)]
    [InlineData(0, 0, 3792, 0, 1)]
    [InlineData(0, 0, 10798, 0, 1)]
    public void More_seconds_than_regulation_has_is_overtime(int goals, int wins, int seconds, int expected, int against) =>
        Assert.Equal(
            new MatchScore(expected, against, true, false),
            Read(Skater(goals), Goalie(wins, seconds, against), Bench));

    // A shootout's goals are on no card (R-040 section 4): the winner gets one, as on the end screen.
    [Fact]
    public void A_level_match_the_goalie_won_is_a_shootout_win() =>
        Assert.Equal(new MatchScore(2, 1, true, true), Read(Skater(1), Goalie(1, 3900, 1), Bench));

    [Fact]
    public void A_level_match_after_the_whole_five_minute_overtime_without_a_goalie_win_is_a_shootout_loss() =>
        Assert.Equal(new MatchScore(0, 1, true, true), Read(Skater(0), Goalie(0, 3900, 0), Bench));

    [Theory]
    // Quit after one minute, as logged.
    [InlineData(0, 64, 0)]
    // Quit while leading, before the end.
    [InlineData(2, 3000, 0)]
    // Level at the end of regulation or in a long overtime: nobody has won.
    [InlineData(1, 3600, 1)]
    [InlineData(1, 5000, 1)]
    [InlineData(0, 0, 0)]
    public void A_match_that_was_not_played_out_has_no_result(int goals, int seconds, int against) =>
        Assert.Null(Read(Skater(goals), Goalie(0, seconds, against), Bench));

    [Fact]
    public void Cards_without_a_goalie_have_no_result() => Assert.Null(Read(Skater(1)));

    [Fact]
    public void A_card_without_its_five_numbers_gives_no_result() =>
        Assert.Null(Read(new CardNumbers(1, [1, 1]), Goalie(1, 3600, 0)));
}
