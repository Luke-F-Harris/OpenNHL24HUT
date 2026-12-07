using Hut.Core.Lineups;
using Hut.Core.Strength;

namespace Hut.Core.Tests.Lineups;

/// <summary>
/// The 75 positions of a lineup (T-120, R-037 section 3): the line types of the squad message in
/// order, how a list of cards by position fills them, and the strength of a lineup with empty
/// positions (design 3.7, 3.10). Every card here is made up.
/// </summary>
public sealed class LineupShapeTests
{
    // The starter squad's shape, numbered as the creation numbers it: centres 1 to 4, left wingers
    // 5 to 8, right wingers 9 to 12, left defense 13 to 15, right defense 16 to 18, goalies 19, 20.
    private static readonly (long Card, int Position)[] Squad = new[] { 4, 4, 4, 3, 3, 2 }
        .SelectMany((count, position) => Enumerable.Repeat(position, count))
        .Select((position, at) => ((long)at + 1, position))
        .ToArray();

    [Fact]
    public void The_line_types_cover_75_positions_in_the_order_of_a_save()
    {
        Assert.Equal(75, LineupShape.Positions);
        Assert.Equal(Enumerable.Range(0, 10), LineupShape.LineTypes.Select(t => t.Type));
        Assert.Equal([0, 12, 18, 28, 36, 48, 57, 62, 64, 66], LineupShape.LineTypes.Select(t => t.Start));
        Assert.Equal(
            [(4, 3), (3, 2), (2, 5), (2, 4), (3, 4), (3, 3), (1, 5), (1, 2), (1, 2), (3, 3)],
            LineupShape.LineTypes.Select(t => (t.Lines, t.Cards)));
    }

    [Fact]
    public void A_squad_fills_the_lines_by_the_players_positions()
    {
        long[] expected =
        [
            5, 1, 9, 6, 2, 10, 7, 3, 11, 8, 4, 12,
            13, 16, 14, 17, 15, 18,
            5, 1, 9, 13, 16, 6, 2, 10, 14, 17,
            1, 9, 13, 16, 2, 10, 14, 17,
            1, 5, 13, 16, 2, 6, 14, 17, 3, 7, 15, 18,
            1, 13, 16, 2, 14, 17, 3, 15, 18,
            1, 5, 9, 2, 6,
            3, 7,
            19, 20,
            1, 5, 13, 2, 6, 14, 3, 7, 15,
        ];

        Assert.Equal(expected, LineupShape.Fill(Squad));
    }

    [Fact]
    public void A_line_that_needs_a_position_without_players_stays_empty()
    {
        var filled = LineupShape.Fill(Squad.Where(c => c.Position != 5).ToList());

        Assert.Equal(75, filled.Length);
        Assert.Equal([0L, 0], filled[64..66]);
        Assert.Equal([5L, 1, 9], filled[..3]);
    }

    [Fact]
    public void A_full_squad_has_the_same_strength_by_lines_as_by_its_players_in_order()
    {
        var overall = Squad.ToDictionary(c => c.Card, c => 60 + (int)c.Card);

        var byLines = TeamStrength.OfLineup(
            LineupShape.Fill(Squad).Select(card => card == 0 ? (int?)null : overall[card]).ToList(),
            StrengthWeights.Default);

        Assert.Equal(TeamStrength.Of(Squad.Select(c => (c.Position, overall[c.Card])), StrengthWeights.Default), byLines, 9);
    }

    [Fact]
    public void Empty_positions_do_not_count_towards_the_strength()
    {
        var lineup = new int?[75];
        lineup[0] = 80;   // forward line 1, weight 1.5
        lineup[65] = 60;  // backup goalie, weight 0.3
        lineup[20] = 10;  // a power play place: not counted

        Assert.Equal(((1.5 * 80) + (0.3 * 60)) / 1.8, TeamStrength.OfLineup(lineup, StrengthWeights.Default), 9);
        Assert.Equal(0, TeamStrength.OfLineup(new int?[75], StrengthWeights.Default));
    }

    [Fact]
    public void A_card_counts_at_every_even_strength_place_it_holds()
    {
        var lineup = new int?[75];
        lineup[0] = 90;   // line 1
        lineup[3] = 90;   // line 2, the same card again
        lineup[9] = 50;   // line 4

        Assert.Equal(((1.5 * 90) + (1.2 * 90) + (0.8 * 50)) / 3.5, TeamStrength.OfLineup(lineup, StrengthWeights.Default), 9);
    }

    // T-138 (R-045): the strategy numbers of "who stands at which faceoff spot", one row for each
    // special team line, in the order of the line's cards (C, winger, LD, RD and so on).
    private static readonly int[][] FaceoffUnits =
    [
        [77, 78, 79], [83, 84, 85], [89, 90, 91],
        [95, 97, 96, 98], [102, 104, 103, 105], [109, 111, 110, 112],
        [119, 121, 120, 122], [133, 135, 134, 136],
        [149, 147, 151, 148, 150], [164, 162, 166, 163, 165],
    ];

    [Fact]
    public void The_placeholder_strategies_give_every_faceoff_spot_its_own_player_of_the_line()
    {
        var values = LineupShape.PlaceholderStrategies;

        Assert.All(FaceoffUnits, unit =>
            Assert.Equal(Enumerable.Range(0, unit.Length).Select(i => (long)i), unit.Select(n => values[n])));
        var others = Enumerable.Range(0, 182).Except(FaceoffUnits.SelectMany(u => u)).Where(n => values[n] != 0);
        Assert.Equal([127, 141, 156, 171], others);
    }

    [Fact]
    public void A_faceoff_unit_that_is_all_zero_is_given_its_players_and_nothing_else_changes()
    {
        var kept = Enumerable.Repeat(0L, 182).ToArray();
        kept[75] = 2;
        kept[99] = 1;

        var repaired = LineupShape.WithFaceoffSpots(kept);

        Assert.Equal([0L, 1, 2, 3], new[] { 95, 97, 96, 98 }.Select(n => repaired[n]));
        Assert.All(
            Enumerable.Range(0, 182).Except(FaceoffUnits.SelectMany(u => u)),
            n => Assert.Equal(kept[n], repaired[n]));
        Assert.Equal(0, kept[97]);
    }

    [Fact]
    public void A_faceoff_unit_with_any_value_of_its_own_is_left_as_it_is()
    {
        var kept = Enumerable.Repeat(0L, 182).ToArray();
        (kept[95], kept[97], kept[96], kept[98]) = (3, 2, 1, 0);
        kept[103] = 1;

        var repaired = LineupShape.WithFaceoffSpots(kept);

        Assert.Equal([3L, 2, 1, 0], new[] { 95, 97, 96, 98 }.Select(n => repaired[n]));
        Assert.Equal([0L, 0, 1, 0], new[] { 102, 104, 103, 105 }.Select(n => repaired[n]));
    }

    [Fact]
    public void A_strategy_list_of_another_length_is_not_touched()
    {
        long[] values = [3, 0, 7];

        Assert.Equal(values, LineupShape.WithFaceoffSpots(values));
    }
}
