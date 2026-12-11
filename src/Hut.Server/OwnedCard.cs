using Hut.Core.Starter;

namespace Hut.Server;

/// <summary>
/// A player as a card shows him (R-029 section 3): the numbers and names of the catalog, the five
/// ratings of the starter squad rules and a team number the game knows.
/// </summary>
/// <param name="Position">0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 goalie.</param>
/// <param name="TeamId">A roster team number, or <see cref="FreeAgentTeam"/>.</param>
/// <param name="Ratings">The five card ratings, 0 to 99.</param>
/// <param name="Detailed">The detailed ratings from the catalog, 27 for a skater, 23 for a goalie (R-041, T-133).</param>
/// <param name="JerseyNumber">The catalog's jersey number, 0 where it has none (R-043, T-137).</param>
public sealed record CardPlayer(
    string FirstName,
    string LastName,
    int Position,
    int GameId,
    int ArtId,
    int TeamId,
    int Overall,
    IReadOnlyList<int> Ratings,
    IReadOnlyList<int> Detailed,
    int JerseyNumber = 0)
{
    /// <summary>The team number the game reads as "free agent" (R-029 section 3).</summary>
    public const int FreeAgentTeam = 777;

    /// <summary>
    /// The card's player of a catalog player. A team number that is not a team of the roster (none, -1,
    /// the numbers of unrostered players) becomes the free agent number. Null when the player lacks
    /// an overall rating or an attribute the rules need.
    /// </summary>
    public static CardPlayer? From(CatalogPlayer player, StarterSquadConfig rules, IReadOnlySet<int> teams)
    {
        if (player.Overall is not { } overall)
        {
            return null;
        }

        IReadOnlyList<int> ratings;
        try
        {
            ratings = StarterSquad.Ratings(player, rules);
        }
        catch (KeyNotFoundException)
        {
            return null;
        }

        return new CardPlayer(
            player.FirstName,
            player.LastName,
            player.Position,
            player.GameId,
            player.ArtId,
            teams.Contains(player.Team) ? player.Team : FreeAgentTeam,
            Math.Clamp(overall, 0, StarterSquad.HighestRating),
            ratings,
            DetailedRatings.For(player.Position, player.Attributes),
            // One byte on the card (R-043 section 2).
            Math.Clamp(player.JerseyNumber ?? 0, 0, byte.MaxValue));
    }
}

/// <summary>A card of the saved club with its player: the card's number is the club's.</summary>
/// <param name="CardType">The card's type number, sent as PCTY (T-159); 0 is the ordinary card.</param>
public sealed record OwnedCard(long Id, CardPlayer Player, int CardType = 0);
