using Hut.Core.Lineups;

namespace Hut.Tests.Shared;

/// <summary>A lineup for tests: these cards in the first positions, the rest empty.</summary>
internal static class TestLineup
{
    public static long[] Of(params long[] cards) =>
        [.. cards, .. new long[LineupShape.Positions - cards.Length]];
}
