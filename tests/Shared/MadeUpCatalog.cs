using Hut.Core.Starter;
using Microsoft.Data.Sqlite;

namespace Hut.Tests.Shared;

/// <summary>
/// A made-up catalog.db in the format hut-extract writes (version 1), for tests. Nothing here comes
/// from a game file: every player and team is invented. Linked into the test projects that read a
/// catalog.
/// </summary>
internal static class MadeUpCatalog
{
    private static readonly string[] SkaterAttributes =
        ["skill_skate", "skill_shoot", "skill_puck", "skill_physical", "skill_defense"];

    private static readonly string[] GoalieAttributes = ["skill_athletics", "skill_control", "skill_reflex"];

    public sealed record Player(
        int GameId,
        int ArtId,
        string FirstName,
        string LastName,
        int Position,
        int Team,
        int? Overall,
        bool HasPortrait,
        IReadOnlyDictionary<string, int> Attributes)
    {
        public CatalogPlayer ToCatalogPlayer() =>
            new(GameId, ArtId, FirstName, LastName, Position, Team, Overall, HasPortrait, Attributes);
    }

    /// <summary>
    /// Made-up players, <paramref name="perPosition"/> for each of the six positions, game numbers from
    /// 1001, teams 0 to 31 in turn, overall 70 to 79, a portrait, and every attribute the rules read.
    /// </summary>
    public static List<Player> Pool(int perPosition = 12)
    {
        var players = new List<Player>();
        for (var i = 0; i < perPosition * 6; i++)
        {
            var id = 1001 + i;
            var position = i % 6;
            var names = position == 5 ? GoalieAttributes : SkaterAttributes;
            players.Add(new Player(
                id,
                id + 5000,
                $"Testy{id}",
                $"Madeup{id}",
                position,
                i % 32,
                70 + (i % 10),
                true,
                names.Select((name, at) => (name, value: 40 + ((id * 7) + (at * 11)) % 55))
                    .ToDictionary(x => x.name, x => x.value)));
        }

        return players;
    }

    /// <summary>The teams the pool uses: 0 to 31.</summary>
    public static IEnumerable<int> Teams() => Enumerable.Range(0, 32);

    public static void Write(string path, IEnumerable<Player> players, IEnumerable<int>? teams = null, string version = "1")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.Delete(path);
        using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            connection.Open();
            using var transaction = connection.BeginTransaction();
            Run(connection, "CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL) WITHOUT ROWID");
            Run(
                connection,
                "CREATE TABLE player (game_id INTEGER PRIMARY KEY, art_id INTEGER NOT NULL, first_name TEXT NOT NULL, "
                + "last_name TEXT NOT NULL, position INTEGER NOT NULL, team INTEGER NOT NULL, overall INTEGER, has_portrait INTEGER NOT NULL)");
            Run(
                connection,
                "CREATE TABLE player_attribute (game_id INTEGER NOT NULL, name TEXT NOT NULL, value INTEGER NOT NULL, "
                + "PRIMARY KEY (game_id, name)) WITHOUT ROWID");
            Run(
                connection,
                "CREATE TABLE team (team_id INTEGER PRIMARY KEY, name TEXT NOT NULL, abbreviation TEXT NOT NULL, league INTEGER NOT NULL, team_type INTEGER NOT NULL)");
            Run(connection, "INSERT INTO meta (key, value) VALUES ('schema_version', $v)", ("$v", version));
            foreach (var p in players)
            {
                Run(
                    connection,
                    "INSERT INTO player VALUES ($id, $art, $first, $last, $pos, $team, $overall, $portrait)",
                    ("$id", p.GameId),
                    ("$art", p.ArtId),
                    ("$first", p.FirstName),
                    ("$last", p.LastName),
                    ("$pos", p.Position),
                    ("$team", p.Team),
                    ("$overall", p.Overall),
                    ("$portrait", p.HasPortrait ? 1 : 0));
                foreach (var (name, value) in p.Attributes)
                {
                    Run(
                        connection,
                        "INSERT INTO player_attribute VALUES ($id, $name, $value)",
                        ("$id", p.GameId),
                        ("$name", name),
                        ("$value", value));
                }
            }

            foreach (var team in teams ?? Teams())
            {
                Run(
                    connection,
                    "INSERT INTO team VALUES ($id, $name, $abbr, 0, 0)",
                    ("$id", team),
                    ("$name", $"Madeup Team {team}"),
                    ("$abbr", $"M{team:00}"));
            }

            transaction.Commit();
        }

        SqliteConnection.ClearAllPools();
    }

    private static void Run(SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        command.ExecuteNonQuery();
    }
}
