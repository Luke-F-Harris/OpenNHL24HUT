namespace Hut.Core.Jerseys;

/// <summary>A stock jersey of the catalog: its team, its number within that team, and its two marks.</summary>
public sealed record StockJersey(int TeamId, int Index, bool IsDefault, bool IsLight);

/// <summary>
/// The jerseys a squad is sent with (R-043 section 1): the pair it wears as the home side (JERH, JEHA)
/// and the pair it wears as the away side (JERA, JEAA), each a team number and a jersey number.
/// </summary>
public sealed record SquadJerseys(int HomeTeam, int HomeJersey, int AwayTeam, int AwayJersey);

/// <summary>
/// Which jerseys a squad wears (T-137): at home its team's default dark jersey, away its team's default
/// light one, the lowest number where a team has several. A home jersey is therefore never any side's
/// away jersey, so the two sides of a match never share one, also when both are of the same team. Pure
/// rules, no input or output.
/// </summary>
public static class JerseyRule
{
    // R-043 section 1: jersey 0 of team 0 showed dark and jersey 1 light.
    private static readonly SquadJerseys LastResort = new(0, 0, 0, 1);

    /// <summary>
    /// The jerseys of <paramref name="team"/>. A team without both a default dark and a default light
    /// jersey gets those of <paramref name="fallbackTeam"/>; if that team lacks them too, jerseys 0
    /// and 1 of team 0.
    /// </summary>
    public static SquadJerseys For(int team, IReadOnlyList<StockJersey> stock, int fallbackTeam) =>
        Defaults(team, stock) ?? Defaults(fallbackTeam, stock) ?? LastResort;

    private static SquadJerseys? Defaults(int team, IReadOnlyList<StockJersey> stock)
    {
        int? Lowest(bool light) => stock
            .Where(j => j.TeamId == team && j.IsDefault && j.IsLight == light)
            .Select(j => (int?)j.Index)
            .Min();

        return Lowest(light: false) is { } dark && Lowest(light: true) is { } pale
            ? new SquadJerseys(team, dark, team, pale)
            : null;
    }
}
