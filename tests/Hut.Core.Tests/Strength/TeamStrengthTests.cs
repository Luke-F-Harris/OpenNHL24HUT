using Hut.Core.Strength;

namespace Hut.Core.Tests.Strength;

/// <summary>
/// T-106: the team's overall rating, the weighted mean of design 3.7 (REQ-040) over the lineup's
/// overall ratings. Every number here is made up.
/// </summary>
public sealed class TeamStrengthTests
{
    private const int Center = 0;
    private const int LeftWing = 1;
    private const int RightWing = 2;
    private const int LeftDefense = 3;
    private const int RightDefense = 4;
    private const int Goalie = 5;

    [Fact]
    public void The_default_weights_are_those_of_design_3_7()
    {
        Assert.Equal([1.5, 1.2, 1.0, 0.8], StrengthWeights.Default.ForwardLines);
        Assert.Equal([1.5, 1.1, 0.9], StrengthWeights.Default.DefensePairs);
        Assert.Equal([3.0, 0.3], StrengthWeights.Default.Goalies);
    }

    [Fact]
    public void A_team_of_one_rating_has_that_rating()
    {
        Assert.Equal(74, TeamStrength.Overall(FullLineup((_, _) => 74), StrengthWeights.Default));
    }

    [Fact]
    public void The_nth_player_of_a_position_takes_the_weight_of_the_nth_line()
    {
        // The second center and the starting goalie only: (1.2 * 60 + 3.0 * 81) / 4.2 = 75.
        var weights = new StrengthWeights([0, 1.2, 0, 0], [0, 0, 0], [3.0, 0]);
        var lineup = FullLineup((position, at) => (position, at) switch
        {
            (Center, 1) => 60,
            (Goalie, 0) => 81,
            _ => 10,
        });

        // Every left and right wing of line 2 counts too.
        var expected = (1.2 * (60 + 10 + 10) + (3.0 * 81)) / ((1.2 * 3) + 3.0);
        Assert.Equal(expected, TeamStrength.Of(lineup, weights), 9);
    }

    [Fact]
    public void The_default_weights_give_the_weighted_mean_of_a_made_up_lineup()
    {
        // Line 1 forwards 90, all other skaters 70, starting goalie 80, backup 60.
        var lineup = FullLineup((position, at) => position == Goalie ? (at == 0 ? 80 : 60)
            : position <= RightWing && at == 0 ? 90 : 70);

        // Weights: forwards 3 * 4.5 = 13.5, defense 2 * 3.5 = 7, goalies 3.3: 23.8 in all.
        var expected = ((4.5 * 90) + (9.0 * 70) + (7.0 * 70) + (3.0 * 80) + (0.3 * 60)) / 23.8;
        Assert.Equal(expected, TeamStrength.Of(lineup, StrengthWeights.Default), 9);
        Assert.Equal(75, TeamStrength.Overall(lineup, StrengthWeights.Default));
    }

    [Fact]
    public void Equal_weights_give_the_plain_average_rounded_half_up()
    {
        var weights = new StrengthWeights([1, 1, 1, 1], [1, 1, 1], [1, 1]);

        Assert.Equal(73, TeamStrength.Overall([(Center, 72), (LeftDefense, 73)], weights));
    }

    [Fact]
    public void Players_beyond_the_lines_of_their_position_do_not_count()
    {
        var weights = new StrengthWeights([1, 1, 1, 1], [1, 1, 1], [1, 1]);
        List<(int, int)> lineup = [(Goalie, 70), (Goalie, 70), (Goalie, 10)];
        lineup.AddRange(Enumerable.Repeat((RightDefense, 70), 3));
        lineup.Add((RightDefense, 10));
        lineup.AddRange(Enumerable.Repeat((LeftWing, 70), 4));
        lineup.Add((LeftWing, 10));

        Assert.Equal(70, TeamStrength.Overall(lineup, weights));
    }

    [Fact]
    public void A_lineup_with_nothing_that_counts_has_rating_0()
    {
        Assert.Equal(0, TeamStrength.Overall([], StrengthWeights.Default));
        Assert.Equal(0, TeamStrength.Overall([(Center, 80)], new StrengthWeights([0, 1, 1, 1], [1, 1, 1], [1, 1])));
    }

    // 4 players at each forward position, 3 at each defense position, 2 goalies, in lineup order.
    private static List<(int Position, int Overall)> FullLineup(Func<int, int, int> overall) =>
        new[] { 4, 4, 4, 3, 3, 2 }
            .SelectMany((count, position) => Enumerable.Range(0, count).Select(at => (position, overall(position, at))))
            .ToList();
}
