using System.Globalization;
using Hut.Core.Jerseys;
using Hut.Core.Starter;
using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>catalog.db is missing, is not a catalog of a known version, or cannot be read.</summary>
public sealed class CatalogReadException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// catalog.db: the reference data extracted from the game (design 3.9), read only. It is opened
/// with SQLite's read-only mode, so nothing here can change or create the file, and every call
/// opens its own connection. Messages never hold a player's name.
/// </summary>
public sealed class CatalogReader
{
    /// <summary>The catalog format this reader understands (the meta row schema_version).</summary>
    public const int SchemaVersion = 2;

    private readonly string path;

    private CatalogReader(string path) => this.path = path;

    /// <summary>catalog.db in the data folder of the local data folder, beside club.db.</summary>
    public static string PathIn(string localRoot) => Path.Combine(localRoot, "data", "catalog.db");

    /// <summary>Checks that the file exists and is a catalog of a known version.</summary>
    /// <exception cref="CatalogReadException">The file is missing or not usable.</exception>
    public static CatalogReader Open(string path)
    {
        var full = Path.GetFullPath(path);
        if (!File.Exists(full))
        {
            throw new CatalogReadException(
                $"The catalog {full} does not exist; run hut-extract to make it.");
        }

        var reader = new CatalogReader(full);
        reader.Guard(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT value FROM meta WHERE key = 'schema_version'";
            var version = command.ExecuteScalar() as string;
            if (version != SchemaVersion.ToString(CultureInfo.InvariantCulture))
            {
                throw new CatalogReadException(
                    $"The catalog {full} has format version {version ?? "(none)"}; this program reads version {SchemaVersion}.");
            }
        });
        return reader;
    }

    /// <summary>How many players the catalog holds.</summary>
    public int PlayerCount() => Guard(connection =>
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM player";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    });

    /// <summary>The team numbers of the roster (the team table).</summary>
    public IReadOnlySet<int> TeamIds() => Guard(connection =>
    {
        var ids = new HashSet<int>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT team_id FROM team";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            ids.Add(reader.GetInt32(0));
        }

        return ids;
    });

    /// <summary>The stock jerseys of every team, by team and jersey number.</summary>
    public IReadOnlyList<StockJersey> StockJerseys() => Guard(connection =>
    {
        var jerseys = new List<StockJersey>();
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT team_id, jersey_index, is_default, is_light FROM stock_jersey ORDER BY team_id, jersey_index";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            jerseys.Add(new StockJersey(
                reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2) != 0, reader.GetInt32(3) != 0));
        }

        return jerseys;
    });

    /// <summary>Every player with his attributes, by game number.</summary>
    public IReadOnlyList<CatalogPlayer> Players() => Guard(connection => Read(connection, null));

    /// <summary>The players with these game numbers; numbers the catalog does not hold are left out.</summary>
    public IReadOnlyList<CatalogPlayer> Players(IEnumerable<int> gameIds) => Guard(connection =>
    {
        var found = new List<CatalogPlayer>();
        foreach (var id in gameIds.Distinct())
        {
            found.AddRange(Read(connection, id));
        }

        return found;
    });

    private static List<CatalogPlayer> Read(SqliteConnection connection, int? gameId)
    {
        var attributes = new Dictionary<int, Dictionary<string, int>>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT game_id, name, value FROM player_attribute"
                + (gameId is null ? "" : " WHERE game_id = $id");
            if (gameId is { } id)
            {
                command.Parameters.AddWithValue("$id", id);
            }

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var key = reader.GetInt32(0);
                if (!attributes.TryGetValue(key, out var own))
                {
                    attributes[key] = own = new Dictionary<string, int>(StringComparer.Ordinal);
                }

                own[reader.GetString(1)] = reader.GetInt32(2);
            }
        }

        var players = new List<CatalogPlayer>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT game_id, art_id, first_name, last_name, position, team, overall, has_portrait, jersey_number "
                + "FROM player" + (gameId is null ? "" : " WHERE game_id = $id") + " ORDER BY game_id";
            if (gameId is { } id)
            {
                command.Parameters.AddWithValue("$id", id);
            }

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var own = attributes.GetValueOrDefault(reader.GetInt32(0)) ?? [];
                players.Add(new CatalogPlayer(
                    reader.GetInt32(0),
                    reader.GetInt32(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetInt32(4),
                    reader.GetInt32(5),
                    reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    reader.GetInt32(7) != 0,
                    own,
                    reader.IsDBNull(8) ? null : reader.GetInt32(8)));
            }
        }

        return players;
    }

    private T Guard<T>(Func<SqliteConnection, T> work)
    {
        try
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
            };
            using var connection = new SqliteConnection(builder.ToString());
            connection.Open();
            return work(connection);
        }
        catch (SqliteException e)
        {
            throw new CatalogReadException($"The catalog {path} cannot be read: {e.Message}", e);
        }
    }

    private void Guard(Action<SqliteConnection> work) => Guard<object?>(connection =>
    {
        work(connection);
        return null;
    });
}
