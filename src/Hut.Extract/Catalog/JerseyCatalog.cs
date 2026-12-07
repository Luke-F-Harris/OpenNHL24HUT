using Hut.Extract.Database;

namespace Hut.Extract.Catalog;

/// <summary>
/// A stock jersey of a team (R-043): <see cref="TeamId"/> is the team's number as in <see cref="TeamRecord"/>,
/// <see cref="JerseyIndex"/> its number within the team. The other values are the table's, unchanged.
/// </summary>
public sealed record JerseyRecord(int TeamId, int JerseyIndex, int IsDefault, int IsLight, int Style, int Variant);

/// <summary>Reads the stock jerseys of the roster database.</summary>
public static class JerseyCatalog
{
    /// <summary>The stock jersey table of the roster database.</summary>
    public const string Table = "stockteamjerseys";

    /// <summary>Every stock jersey. Empty when the database has no such table.</summary>
    public static IReadOnlyList<JerseyRecord> Read(T3dbDatabase database)
    {
        if (!database.HasTable(Table))
        {
            return [];
        }

        return
        [
            .. database.Rows(Table).Select(row => new JerseyRecord(
                (int)row.Integer("teamid"),
                (int)row.Integer("jerseyindex"),
                (int)row.Integer("isdefault"),
                (int)row.Integer("islightcolor"),
                (int)row.Integer("style"),
                (int)row.Integer("variant"))),
        ];
    }
}
