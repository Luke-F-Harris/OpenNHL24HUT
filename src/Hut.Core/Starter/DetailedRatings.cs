namespace Hut.Core.Starter;

/// <summary>
/// The detailed ratings of a player card, the CardData field ATRT (R-041 section 2): a list of bytes
/// in the order of the game's own two tables, 27 places for a skater and 23 for a goalie. Each place
/// is a catalog attribute (<c>c_*</c>). Pure rules, no input or output.
/// </summary>
public static class DetailedRatings
{
    /// <summary>The position number of a goalie, whose card has its own table (R-041 section 2).</summary>
    public const int GoaliePosition = 5;

    // Places 0 to 26, R-041 section 2. Places the game does not show (Fighting, Potential) are still
    // sent, so that the later places keep theirs.
    private static readonly string[] Skater =
    [
        "c_acceleration", "c_aggression", "c_agility", "c_balance", "c_bodychecking",
        "c_defawareness", "c_deking", "c_discipline", "c_durability", "c_endurance",
        "c_faceoffs", "c_fighting", "c_fightingskill", "c_handeye", "c_offawareness",
        "c_passing", "c_poise", "c_potential", "c_puckcontrol", "c_shotblocking",
        "c_slapaccuracy", "c_slapshotpower", "c_speed", "c_stickchecking", "c_strength",
        "c_wristaccuracy", "c_wristshotpower",
    ];

    // Places 0 to 22 of card type 5, R-041 section 2.
    private static readonly string[] Goalie =
    [
        "c_5hole", "c_aggression", "c_agility", "c_breakaway", "c_consistency",
        "c_durability", "c_endurance", "c_fighting", "c_gsh", "c_gsl",
        "c_paddledown", "c_passing", "c_poise", "c_pokecheck", "c_positioning",
        "c_potential", "c_puckplayfrequency", "c_reboundcontrol", "c_shotrecover", "c_speed",
        "c_ssh", "c_ssl", "c_vision",
    ];

    /// <summary>The catalog attribute names of the places, in order, for a skater or a goalie.</summary>
    public static IReadOnlyList<string> Places(bool goalie) => goalie ? Goalie : Skater;

    /// <summary>
    /// The list for a player: one value per place, 0 to 99. A place the catalog has no value for is
    /// sent as 0, so that the list keeps its length (a shorter list would move every later place);
    /// R-041 does not say what the game does with a 0 there.
    /// </summary>
    public static IReadOnlyList<int> For(int position, IReadOnlyDictionary<string, int> attributes) =>
        Places(position == GoaliePosition)
            .Select(name => attributes.TryGetValue(name, out var value) ? Math.Clamp(value, 0, 99) : 0)
            .ToList();
}
