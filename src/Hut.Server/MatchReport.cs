using System.Security.Cryptography;
using Hut.Blaze;
using Hut.Core.Matches;
using Hut.Data;

namespace Hut.Server;

/// <summary>
/// Reads the result out of the game's offline report, GameReporting 28/2 (R-040 section 3): the
/// opponent's place (CHAL of the report's game attributes), the one user's score and the
/// opponent's, and whether overtime or a shootout was played. The report's other fields,
/// its WINS, LOSS and OTL among them (0 in every report), are not read.
/// </summary>
public static class MatchReport
{
    // More goals than any match has: a larger number is no score.
    private const long MostGoals = 999;

    /// <param name="body">The request's decoded body.</param>
    /// <param name="bytes">The request's body as received: its hash knows the same report again.</param>
    /// <param name="user">The one user's number, under which the report holds its player entry.</param>
    /// <param name="why">Why there is no result; empty otherwise.</param>
    public static MatchResult? Read(TdfStruct body, ReadOnlySpan<byte> bytes, long user, out string why)
    {
        var game = Held(Field(Field(body, "RPRT"), "GAME"));
        var attributes = Field(game, "GAMR");
        var place = Number(Held(Field(attributes, "CGRT")), "CHAL");
        var overtime = Number(attributes, "OVRT");
        var shootout = Number(attributes, "SHOO");
        var player = Field(game, "PLYR") is TdfMap players
            ? players.Entries.FirstOrDefault(e => e.Key is TdfInteger key && key.Value == user).Value
            : null;
        var goals = Number(player, "SCOR");
        var against = Number(player, "OSCO");
        if (place is null || overtime is null || shootout is null || goals is null || against is null)
        {
            why = "the report does not hold the opponent, the user's scores and the overtime and shootout flags";
            return null;
        }

        if (goals is < 0 or > MostGoals || against is < 0 or > MostGoals || goals == against)
        {
            why = $"{goals} to {against} is no final score";
            return null;
        }

        why = "";
        return new MatchResult(
            Convert.ToHexString(SHA256.HashData(bytes)),
            place.Value,
            new MatchScore((int)goals.Value, (int)against.Value, overtime != 0, shootout != 0));
    }

    /// <summary>The report's own number, RPRT.GRID; 0 if it holds none.</summary>
    public static long ReportNumber(TdfStruct body) => Number(Field(body, "RPRT"), "GRID") ?? 0;

    // What a variable value holds; null when it is none or empty.
    private static TdfValue? Held(TdfValue? value) => value is TdfVariable variable ? variable.Value : null;

    private static TdfValue? Field(TdfValue? message, string tag) =>
        (message as TdfStruct)?.Fields.FirstOrDefault(f => f.Tag == tag)?.Value;

    private static long? Number(TdfValue? message, string tag) => (Field(message, tag) as TdfInteger)?.Value;
}
