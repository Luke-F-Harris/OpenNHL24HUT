using Hut.Core.Lineups;
using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>
/// The rows of migration 2 (T-120). A lineup of version 1 is a list of cards in slot order, and
/// the squad reply put them into lines by the players' positions, which only the catalog knows.
/// The same rules fill the 75 positions now, so every player stays where the game showed him.
/// </summary>
internal static class LineupPositionsMigration
{
    public static void Run(SqliteConnection connection, SqliteTransaction transaction, string catalogPath)
    {
        var lineups = new Dictionary<long, List<(long Card, int CatalogId)>>();
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText =
                "SELECT l.id, c.id, c.catalog_id FROM lineup l LEFT JOIN lineup_slot_v1 s ON s.lineup_id = l.id "
                + "LEFT JOIN card c ON c.id = s.card_id ORDER BY l.id, s.slot";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (!lineups.TryGetValue(reader.GetInt64(0), out var cards))
                {
                    lineups.Add(reader.GetInt64(0), cards = []);
                }

                if (!reader.IsDBNull(1))
                {
                    cards.Add((reader.GetInt64(1), reader.GetInt32(2)));
                }
            }
        }

        // A database without a club needs no catalog.
        if (lineups.Count == 0)
        {
            return;
        }

        var positions = Positions(catalogPath, lineups.Values.SelectMany(l => l).Select(c => c.CatalogId));
        foreach (var (id, cards) in lineups)
        {
            var missing = cards.Count(c => !positions.ContainsKey(c.CatalogId));
            if (missing > 0)
            {
                throw new ClubStoreException(
                    $"The saved club cannot be moved to the new lineup storage: {catalogPath} lacks the players "
                    + $"of {missing} of the lineup's cards. The club is unchanged.");
            }

            var filled = LineupShape.Fill(cards.Select(c => (c.Card, positions[c.CatalogId])).ToList());
            ClubStore.InsertPositions(connection, transaction, id, filled);
        }
    }

    private static Dictionary<int, int> Positions(string catalogPath, IEnumerable<int> ids)
    {
        try
        {
            return CatalogReader.Open(catalogPath).Players(ids).ToDictionary(p => p.GameId, p => p.Position);
        }
        catch (CatalogReadException e)
        {
            throw new ClubStoreException(
                "The saved club cannot be moved to the new lineup storage without the players' positions "
                + $"from the catalog. The club is unchanged. {e.Message}",
                e);
        }
    }
}
