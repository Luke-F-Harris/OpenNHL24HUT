namespace Hut.Core.Lineups;

/// <summary>
/// Which lineup a save may store (REQ-013, owner 2026-12-03): 75 positions, each empty or a card
/// of the club; nothing named with it may be a card the club does not own. Pure rules, no input or
/// output.
/// </summary>
public static class LineupRules
{
    /// <summary>Why a lineup may not be stored, or null when it may.</summary>
    /// <param name="positions">The positions to store: a card number, or 0 for an empty one.</param>
    /// <param name="named">The other cards named with the lineup (those of its Ability activations).</param>
    /// <param name="owned">The numbers of the club's cards.</param>
    public static string? Refusal(IReadOnlyList<long> positions, IEnumerable<long> named, IReadOnlySet<long> owned)
    {
        if (positions.Count != LineupShape.Positions)
        {
            return $"a lineup has {LineupShape.Positions} positions, not {positions.Count}";
        }

        foreach (var card in positions.Where(card => card != 0).Concat(named))
        {
            if (!owned.Contains(card))
            {
                return $"the club owns no card {card}";
            }
        }

        return null;
    }
}
