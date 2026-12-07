namespace Hut.Core.Lineups;

/// <summary>One line type of a lineup: its lines and the cards in each, and where its positions start.</summary>
/// <param name="Type">The line type's number in the squad message (TeamLine, R-029 section 5).</param>
/// <param name="Start">The first of its positions among the 75, from 0.</param>
public sealed record LineType(int Type, string Name, int Lines, int Cards, int Start);

/// <summary>
/// The shape of a lineup (design 3.10, R-037 section 3): 75 positions, the lines of the line types
/// in order, each line's cards in its own order. A position holds a card's number or 0 (empty), and
/// one card may hold several. Pure rules, no input or output.
/// </summary>
public static class LineupShape
{
    public const int Positions = 75;

    /// <summary>The strategy values of a lineup (STGY): one per strategy number 0 to 181 (R-041 section 4).</summary>
    public const int StrategyValues = 182;

    /// <summary>
    /// The strategy numbers that say who stands at which faceoff spot (T-138, R-045): one entry for
    /// each special team line, holding the numbers of its spots in the order of the line's cards.
    /// The value of such a strategy is a card's place within the line, from 0.
    /// </summary>
    private static readonly int[][] FaceoffUnits =
    [
        // 3 man penalty kill, lines 1 to 3: C, LD, RD.
        [77, 78, 79], [83, 84, 85], [89, 90, 91],
        // Penalty kill, lines 1 to 3: C, winger, LD, RD (numbered C, LD, winger, RD).
        [95, 97, 96, 98], [102, 104, 103, 105], [109, 111, 110, 112],
        // 4 man power play, lines 1 and 2: C, winger, LD, RD (numbered C, LD, winger, RD).
        [119, 121, 120, 122], [133, 135, 134, 136],
        // Power play, lines 1 and 2: LW, C, RW, LD, RD (numbered C, LD, LW, RD, RW).
        [149, 147, 151, 148, 150], [164, 162, 166, 163, 165],
    ];

    /// <summary>
    /// A set of strategy values of our own for a lineup that never saved any (T-134, owner's decision
    /// of 2026-12-05): all 0 but the four power play Finisher roles of R-041 section 4 (numbers 127,
    /// 141, 156, 171), which the game saved as 1, 1, 2, 2 when its screen showed no duplicated roles,
    /// and the faceoff spots of the special team lines, each its own card of the line (T-138).
    /// A placeholder; it is also what the setting in config\hut.jsonc holds, and the value used when
    /// that setting is left out.
    /// </summary>
    public static IReadOnlyList<long> PlaceholderStrategies { get; } = WithFaceoffSpots(
        Enumerable.Range(0, StrategyValues)
            .Select(number => number switch { 127 or 141 => 1L, 156 or 171 => 2L, _ => 0L })
            .ToList());

    /// <summary>
    /// The values with every special team line whose faceoff spots are all 0 given one card of the
    /// line for each spot (T-138): all 0 puts the line's first card at every spot. A line with any
    /// other value there, and every other strategy, stays as it is, as does a list that does not
    /// hold <see cref="StrategyValues"/> values.
    /// </summary>
    public static IReadOnlyList<long> WithFaceoffSpots(IReadOnlyList<long> values)
    {
        var result = values.ToArray();
        if (result.Length != StrategyValues)
        {
            return result;
        }

        foreach (var unit in FaceoffUnits.Where(unit => unit.All(number => result[number] == 0)))
        {
            for (var place = 0; place < unit.Length; place++)
            {
                result[unit[place]] = place;
            }
        }

        return result;
    }

    private const int Forwards = 0;
    private const int Defense = 1;
    private const int PowerPlay5 = 2;
    private const int PowerPlay4 = 3;
    private const int PenaltyKill4 = 4;
    private const int PenaltyKill3 = 5;
    private const int Shootout = 6;
    private const int ExtraAttackers = 7;
    private const int Goalies = 8;
    private const int Overtime3 = 9;

    public static IReadOnlyList<LineType> LineTypes { get; } =
    [
        new(Forwards, "forwards", 4, 3, 0),
        new(Defense, "defense", 3, 2, 12),
        new(PowerPlay5, "power play", 2, 5, 18),
        new(PowerPlay4, "4 man power play", 2, 4, 28),
        new(PenaltyKill4, "penalty kill", 3, 4, 36),
        new(PenaltyKill3, "3 man penalty kill", 3, 3, 48),
        new(Shootout, "shootout", 1, 5, 57),
        new(ExtraAttackers, "extra attackers", 1, 2, 62),
        new(Goalies, "goalies", 1, 2, 64),
        new(Overtime3, "3 man overtime", 3, 3, 66),
    ];

    /// <summary>
    /// The 75 positions of a new lineup, filled by the players' positions (0 C, 1 LW, 2 RW, 3 LD,
    /// 4 RD, 5 goalie): the nth player of a position, in the order given, is the nth of that
    /// position; a position with fewer players than lines repeats them. A line that would need a
    /// position without players, or one card twice, stays empty.
    /// </summary>
    public static long[] Fill(IReadOnlyList<(long Card, int Position)> cards)
    {
        var byPosition = Enumerable.Range(0, 6)
            .Select(position => cards.Where(c => c.Position == position).Select(c => c.Card).ToList())
            .ToList();
        var c = byPosition[0];
        var lw = byPosition[1];
        var rw = byPosition[2];
        var ld = byPosition[3];
        var rd = byPosition[4];
        var g = byPosition[5];

        var filled = new long[Positions];

        void Add(int type, Func<int, long[]> line)
        {
            var shape = LineTypes[type];
            for (var i = 0; i < shape.Lines; i++)
            {
                var ids = line(i);
                if (!ids.Contains(0) && ids.Distinct().Count() == ids.Length)
                {
                    ids.CopyTo(filled, shape.Start + (i * shape.Cards));
                }
            }
        }

        Add(Forwards, i => [At(lw, i), At(c, i), At(rw, i)]);
        Add(Defense, i => [At(ld, i), At(rd, i)]);
        Add(PowerPlay5, i => [At(lw, i), At(c, i), At(rw, i), At(ld, i), At(rd, i)]);
        Add(PowerPlay4, i => [At(c, i), At(rw, i), At(ld, i), At(rd, i)]);
        Add(PenaltyKill4, i => [At(c, i), At(lw, i), At(ld, i), At(rd, i)]);
        Add(PenaltyKill3, i => [At(c, i), At(ld, i), At(rd, i)]);
        Add(Shootout, _ => [At(c, 0), At(lw, 0), At(rw, 0), At(c, 1), At(lw, 1)]);
        Add(ExtraAttackers, _ => [At(c, 2), At(lw, 2)]);
        Add(Goalies, _ => [At(g, 0), At(g, 1)]);
        Add(Overtime3, i => [At(c, i), At(lw, i), At(ld, i)]);
        return filled;
    }

    // The player at that place of the position's players, repeating from the start; 0 (no
    // card) when the position has none.
    private static long At(List<long> ids, int place) => ids.Count == 0 ? 0 : ids[place % ids.Count];
}
