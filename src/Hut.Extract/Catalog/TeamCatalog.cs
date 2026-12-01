using Hut.Extract.Database;

namespace Hut.Extract.Catalog;

/// <summary>Reads the teams of the roster database and finds the player portraits in the archive index.</summary>
public static class TeamCatalog
{
    /// <summary>The team table of the roster database.</summary>
    public const string Table = "exhibitionteams";

    /// <summary>Every team; <c>index</c> is the number players carry in <c>team</c>. Empty when the database has no such table.</summary>
    public static IReadOnlyList<TeamRecord> Read(T3dbDatabase database)
    {
        if (!database.HasTable(Table))
        {
            return [];
        }

        return
        [
            .. database.Rows(Table).Select(row => new TeamRecord(
                (int)row.Integer("index"),
                row.Text("teamname"),
                row.Text("abbrname"),
                (int)row.Integer("league"),
                (int)row.Integer("teamtype"))),
        ];
    }
}
