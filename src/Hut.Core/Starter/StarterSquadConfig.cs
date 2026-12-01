namespace Hut.Core.Starter;

/// <summary>One attribute of a catalog player and how much it counts towards a card rating.</summary>
public sealed record AttributeWeight(string Attribute, double Weight);

/// <summary>
/// How the five card ratings are made from a player's attributes: for each rating a weighted
/// average of the listed attributes. The order is the card's (R-029): skating, shooting, hands,
/// checking, defense.
/// </summary>
public sealed record RatingFormula(IReadOnlyList<IReadOnlyList<AttributeWeight>> Ratings)
{
    /// <summary>The names of the five card ratings, in the card's order.</summary>
    public static IReadOnlyList<string> Names { get; } = ["skating", "shooting", "hands", "checking", "defense"];

    /// <summary>Every attribute name the formula reads.</summary>
    public IEnumerable<string> Attributes => Ratings.SelectMany(r => r.Select(w => w.Attribute)).Distinct();
}

/// <summary>
/// The settings of the starter squad rules (config\hut.jsonc, section starter_club). The shape of
/// the squad (20 cards, 10 in the pack) is not a setting: the design fixes it (3.5).
/// </summary>
/// <param name="Seed">The same seed with the same players gives the same squad.</param>
/// <param name="FirstTeam">Lowest team number of a player who may be chosen (inclusive).</param>
/// <param name="LastTeam">Highest team number of a player who may be chosen (inclusive).</param>
/// <param name="RequirePortrait">Only players whose picture exists in the game files.</param>
/// <param name="OverallMin">Lowest overall rating of a chosen player.</param>
/// <param name="OverallMax">Highest overall rating of a chosen player.</param>
/// <param name="SkaterRatings">The card ratings of a skater.</param>
/// <param name="GoalieRatings">The card ratings of a goalie.</param>
public sealed record StarterSquadConfig(
    int Seed,
    int FirstTeam,
    int LastTeam,
    bool RequirePortrait,
    int OverallMin,
    int OverallMax,
    RatingFormula SkaterRatings,
    RatingFormula GoalieRatings)
{
    /// <summary>The same values as the shipped config file (a test checks that).</summary>
    public static StarterSquadConfig Default { get; } = new(
        Seed: 1,
        FirstTeam: 0,
        LastTeam: 31,
        RequirePortrait: true,
        OverallMin: 70,
        OverallMax: 79,
        SkaterRatings: Formula("skill_skate", "skill_shoot", "skill_puck", "skill_physical", "skill_defense"),
        GoalieRatings: Formula("skill_athletics", "skill_control", "skill_control", "skill_athletics", "skill_reflex"));

    private static RatingFormula Formula(params string[] attributes) =>
        new(attributes.Select(a => (IReadOnlyList<AttributeWeight>)[new AttributeWeight(a, 1)]).ToList());
}
