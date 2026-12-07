using Hut.Extract.Archive;

namespace Hut.Extract.Database;

/// <summary>
/// One player of the roster database, joined from the identity table and the rating table.
/// </summary>
/// <param name="GameId">The game number (<c>game_id</c>): the key joining the tables, sent as <c>GMID</c> on cards.</param>
/// <param name="ArtId">The picture number (<c>artid</c>), sent as <c>ARTI</c> on cards.</param>
/// <param name="FirstName">First name (<c>firstname</c>).</param>
/// <param name="LastName">Last name (<c>lastname</c>).</param>
/// <param name="Position">0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 G (<c>positionprimary</c>, the numbers cards use).</param>
/// <param name="Team">The team number (<c>team</c>), as in the <c>exhibitionteams</c> table.</param>
/// <param name="Overall">The overall rating (<c>skill_overall</c>), or null when the player has no rating record.</param>
/// <param name="Attributes">Every <c>skill_*</c> and <c>c_*</c> column of the rating record, by field name (empty without a rating record).</param>
/// <param name="JerseyNumber">The jersey number (<c>jersey</c> of the identity table, R-043), 1 to 99, or null when there is none.</param>
public sealed record PlayerRecord(
    int GameId,
    int ArtId,
    string FirstName,
    string LastName,
    int Position,
    int Team,
    int? Overall,
    IReadOnlyDictionary<string, int> Attributes,
    int? JerseyNumber = null)
{
    public const int Goalie = 5;

    public bool IsGoalie => Position == Goalie;
}

/// <summary>The players of one roster database and how many had no rating record.</summary>
public sealed record PlayerCatalog(IReadOnlyList<PlayerRecord> Players, int WithoutRatings)
{
    /// <summary>The identity table (one row per player).</summary>
    public const string BioTable = "exhibitionplayerbiotable";

    /// <summary>The skater rating table, joined on <c>game_id</c>.</summary>
    public const string SkaterTable = "exhibitionskaterai";

    /// <summary>The goalie rating table, joined on <c>game_id</c>.</summary>
    public const string GoalieTable = "exhibitiongoalieai";

    /// <summary>Reads every player of the database.</summary>
    /// <exception cref="ArchiveFormatException">A table or field is missing, or the database is damaged.</exception>
    public static PlayerCatalog Read(T3dbDatabase database)
    {
        var ratings = new Dictionary<long, T3dbRow>();
        foreach (var table in new[] { SkaterTable, GoalieTable })
        {
            foreach (var row in database.Rows(table))
            {
                ratings[row.Integer("game_id")] = row;
            }
        }

        var players = new List<PlayerRecord>();
        var without = 0;
        foreach (var bio in database.Rows(BioTable))
        {
            var id = bio.Integer("game_id");
            int? overall = null;
            var attributes = new Dictionary<string, int>();
            if (ratings.TryGetValue(id, out var rating))
            {
                overall = (int)rating.Integer("skill_overall");
                foreach (var (name, value) in rating.Values)
                {
                    if (value is long n && (name.StartsWith("skill_", StringComparison.Ordinal) || name.StartsWith("c_", StringComparison.Ordinal)))
                    {
                        attributes[name] = (int)n;
                    }
                }
            }
            else
            {
                without++;
            }

            players.Add(new PlayerRecord(
                (int)id,
                (int)bio.Integer("artid"),
                bio.Text("firstname"),
                bio.Text("lastname"),
                (int)bio.Integer("positionprimary"),
                (int)bio.Integer("team"),
                overall,
                attributes,
                bio.TryInteger("jersey") is >= 1 and <= 99 and var number ? (int)number : null));
        }

        return new PlayerCatalog(players, without);
    }
}
