using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Hut.Extract.Database;
using Microsoft.Data.Sqlite;

namespace Hut.Extract.Catalog;

/// <summary>A team of the roster database (<c>exhibitionteams</c>); <see cref="TeamId"/> is its <c>index</c> field, the number players carry in <c>team</c>.</summary>
public sealed record TeamRecord(int TeamId, string Name, string Abbreviation, int League, int TeamType);

/// <summary>The catalog could not be written.</summary>
public sealed class CatalogException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Writes <c>catalog.db</c>: reference data extracted from the game (design 3.9, 3.10), read-only to the
/// server and rebuilt by hut-extract; never committed. Format version <see cref="SchemaVersion"/>:
/// <list type="bullet">
/// <item><c>meta(key, value)</c>: <c>schema_version</c>, <c>description</c>.</item>
/// <item><c>player(game_id PK, art_id, first_name, last_name, position, team, overall NULL, has_portrait, jersey_number NULL)</c>:
/// every player of the roster database, unfiltered. Position 0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 G. <c>team</c>
/// is the raw team number (-1: none; the card number for free agents is the rule of T-099/T-100).
/// <c>has_portrait</c> is 1 when an asset <c>ui/textures/common/playerportraits/p&lt;art_id&gt;</c> exists. <c>jersey_number</c> is 1 to 99 (R-043).</item>
/// <item><c>player_attribute(game_id, name, value)</c>, primary key (game_id, name): one row per rating column
/// (the <c>skill_*</c> and <c>c_*</c> columns), so skaters and goalies differ only in their names.</item>
/// <item><c>team(team_id PK, name, abbreviation, league, team_type)</c>.</item>
/// <item><c>stock_jersey(team_id, jersey_index, is_default, is_light, style, variant)</c>, primary key
/// (team_id, jersey_index): the roster's stock jerseys (R-043).</item>
/// </list>
/// Nothing time-dependent is stored, so a second run on the same game gives the same rows.
/// </summary>
public static class CatalogWriter
{
    public const int SchemaVersion = 2;

    public const string FormatDescription =
        "player(game_id, art_id, first_name, last_name, position, team, overall, has_portrait, jersey_number); "
        + "player_attribute(game_id, name, value); team(team_id, name, abbreviation, league, team_type); "
        + "stock_jersey(team_id, jersey_index, is_default, is_light, style, variant)";

    /// <summary>
    /// Writes the catalog to a temporary file beside <paramref name="path"/> and replaces <paramref name="path"/>
    /// only when it is complete. On any failure the temporary file is removed and an old catalog stays.
    /// </summary>
    /// <exception cref="CatalogException">The catalog could not be written.</exception>
    public static void Write(
        string path,
        IEnumerable<PlayerRecord> players,
        IReadOnlySet<int> portraitIds,
        IEnumerable<TeamRecord> teams,
        IEnumerable<JerseyRecord> jerseys)
    {
        var temporary = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.Delete(temporary);
            Fill(temporary, players, portraitIds, teams, jerseys);
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            SqliteConnection.ClearAllPools();
            try
            {
                File.Delete(temporary);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                // The old catalog is untouched; a leftover .tmp is replaced by the next run.
            }

            throw new CatalogException($"The catalog could not be written: {e.Message}", e);
        }
    }

    private static void Fill(
        string file,
        IEnumerable<PlayerRecord> players,
        IReadOnlySet<int> portraitIds,
        IEnumerable<TeamRecord> teams,
        IEnumerable<JerseyRecord> jerseys)
    {
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString()))
        {
            connection.Open();
            using var transaction = connection.BeginTransaction();
            Run(connection, transaction, "CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL) WITHOUT ROWID");
            Run(
                connection,
                transaction,
                "CREATE TABLE player (game_id INTEGER PRIMARY KEY, art_id INTEGER NOT NULL, first_name TEXT NOT NULL, "
                + "last_name TEXT NOT NULL, position INTEGER NOT NULL, team INTEGER NOT NULL, overall INTEGER, has_portrait INTEGER NOT NULL, jersey_number INTEGER)");
            Run(
                connection,
                transaction,
                "CREATE TABLE player_attribute (game_id INTEGER NOT NULL, name TEXT NOT NULL, value INTEGER NOT NULL, "
                + "PRIMARY KEY (game_id, name)) WITHOUT ROWID");
            Run(
                connection,
                transaction,
                "CREATE TABLE team (team_id INTEGER PRIMARY KEY, name TEXT NOT NULL, abbreviation TEXT NOT NULL, league INTEGER NOT NULL, team_type INTEGER NOT NULL)");
            Run(
                connection,
                transaction,
                "CREATE TABLE stock_jersey (team_id INTEGER NOT NULL, jersey_index INTEGER NOT NULL, is_default INTEGER NOT NULL, "
                + "is_light INTEGER NOT NULL, style INTEGER NOT NULL, variant INTEGER NOT NULL, PRIMARY KEY (team_id, jersey_index)) WITHOUT ROWID");
            Run(connection, transaction, "INSERT INTO meta (key, value) VALUES ('schema_version', $v)", ("$v", SchemaVersion.ToString(CultureInfo.InvariantCulture)));
            Run(connection, transaction, "INSERT INTO meta (key, value) VALUES ('description', $v)", ("$v", FormatDescription));

            foreach (var p in players.OrderBy(p => p.GameId))
            {
                Run(
                    connection,
                    transaction,
                    "INSERT INTO player (game_id, art_id, first_name, last_name, position, team, overall, has_portrait, jersey_number) "
                    + "VALUES ($id, $art, $first, $last, $pos, $team, $overall, $portrait, $jersey)",
                    ("$id", p.GameId),
                    ("$art", p.ArtId),
                    ("$first", p.FirstName),
                    ("$last", p.LastName),
                    ("$pos", p.Position),
                    ("$team", p.Team),
                    ("$overall", p.Overall),
                    ("$portrait", portraitIds.Contains(p.ArtId) ? 1 : 0),
                    ("$jersey", p.JerseyNumber));
                foreach (var (name, value) in p.Attributes.OrderBy(a => a.Key, StringComparer.Ordinal))
                {
                    Run(
                        connection,
                        transaction,
                        "INSERT INTO player_attribute (game_id, name, value) VALUES ($id, $name, $value)",
                        ("$id", p.GameId),
                        ("$name", name),
                        ("$value", value));
                }
            }

            foreach (var t in teams.OrderBy(t => t.TeamId))
            {
                Run(
                    connection,
                    transaction,
                    "INSERT INTO team (team_id, name, abbreviation, league, team_type) VALUES ($id, $name, $abbr, $league, $type)",
                    ("$id", t.TeamId),
                    ("$name", t.Name),
                    ("$abbr", t.Abbreviation),
                    ("$league", t.League),
                    ("$type", t.TeamType));
            }

            foreach (var j in jerseys.OrderBy(j => j.TeamId).ThenBy(j => j.JerseyIndex))
            {
                Run(
                    connection,
                    transaction,
                    "INSERT INTO stock_jersey (team_id, jersey_index, is_default, is_light, style, variant) "
                    + "VALUES ($team, $index, $default, $light, $style, $variant)",
                    ("$team", j.TeamId),
                    ("$index", j.JerseyIndex),
                    ("$default", j.IsDefault),
                    ("$light", j.IsLight),
                    ("$style", j.Style),
                    ("$variant", j.Variant));
            }

            transaction.Commit();
        }

        SqliteConnection.ClearAllPools();
    }

    private static void Run(SqliteConnection connection, SqliteTransaction transaction, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        command.ExecuteNonQuery();
    }

    /// <summary>Row counts of a written catalog, for the command's summary.</summary>
    public sealed record Counts(int SchemaVersion, int Players, int Attributes, int Teams, int WithPortrait, int JerseyNumbers, int StockJerseys);

    /// <summary>Reads the counts of a catalog file (read-only).</summary>
    /// <exception cref="CatalogException">The file is missing, is not a catalog or is of another format version.</exception>
    public static Counts Count(string path)
    {
        try
        {
            using var connection = OpenReadOnly(path);
            var version = (int)Scalar(connection, "SELECT CAST(value AS INTEGER) FROM meta WHERE key = 'schema_version'");
            if (version != SchemaVersion)
            {
                throw new CatalogException(
                    $"The catalog {Path.GetFullPath(path)} has format version {version}; this program reads version {SchemaVersion}.");
            }

            return new Counts(
                version,
                (int)Scalar(connection, "SELECT COUNT(*) FROM player"),
                (int)Scalar(connection, "SELECT COUNT(*) FROM player_attribute"),
                (int)Scalar(connection, "SELECT COUNT(*) FROM team"),
                (int)Scalar(connection, "SELECT COUNT(*) FROM player WHERE has_portrait = 1"),
                (int)Scalar(connection, "SELECT COUNT(jersey_number) FROM player"),
                (int)Scalar(connection, "SELECT COUNT(*) FROM stock_jersey"));
        }
        catch (SqliteException e)
        {
            throw new CatalogException($"'{path}' is not a readable catalog: {e.Message}", e);
        }
    }

    /// <summary>
    /// SHA-256 of an ordered text dump of every row of every table, so two catalogs with the same rows
    /// give the same value whatever their file bytes are.
    /// </summary>
    /// <exception cref="CatalogException">The file is missing or is not a catalog.</exception>
    public static string ContentHash(string path)
    {
        try
        {
            using var connection = OpenReadOnly(path);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var (table, order) in new[]
            {
                ("meta", "key"), ("player", "game_id"), ("player_attribute", "game_id, name"), ("team", "team_id"),
                ("stock_jersey", "team_id, jersey_index"),
            })
            {
                using var command = connection.CreateCommand();
                command.CommandText = $"SELECT * FROM {table} ORDER BY {order}";
                using var reader = command.ExecuteReader();
                hash.AppendData(Encoding.UTF8.GetBytes($"#{table}\n"));
                while (reader.Read())
                {
                    var line = new StringBuilder();
                    for (var i = 0; i < reader.FieldCount; i++)
                    {
                        line.Append(reader.IsDBNull(i) ? "␀" : Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture)).Append('\t');
                    }

                    hash.AppendData(Encoding.UTF8.GetBytes(line.Append('\n').ToString()));
                }
            }

            return Convert.ToHexStringLower(hash.GetHashAndReset());
        }
        catch (SqliteException e)
        {
            throw new CatalogException($"'{path}' is not a readable catalog: {e.Message}", e);
        }
    }

    private static SqliteConnection OpenReadOnly(string path)
    {
        if (!File.Exists(path))
        {
            throw new CatalogException($"The catalog '{path}' does not exist.");
        }

        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static long Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }
}
