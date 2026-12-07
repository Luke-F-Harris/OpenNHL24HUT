using Hut.Extract.Catalog;
using Hut.Extract.Database;
using Microsoft.Data.Sqlite;
using static Hut.Extract.Tests.MadeUpT3db;

namespace Hut.Extract.Tests;

/// <summary>catalog.db from made-up players and databases (T-098); no game files, no Oodle library.</summary>
public sealed class CatalogTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-catalog-" + Guid.NewGuid().ToString("N"));

    public CatalogTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }

    private string CatalogFile => Path.Combine(folder, "data", "catalog.db");

    private static List<Table> RosterWithTeams()
    {
        var tables = MadeUpRoster.Tables();
        tables.Add(new("exhibitionteams", "team", [
            new("index", "indx", Kind.Number, 10),
            new("teamname", "tnam", Kind.FixedText, 8 * 20),
            new("abbrname", "abbr", Kind.FixedText, 8 * 4),
            new("league", "lgue", Kind.Number, 4),
            new("teamtype", "ttyp", Kind.Number, 4),
        ],
        [
            new Dictionary<string, object> { ["index"] = 3L, ["teamname"] = "Made Up Foxes", ["abbrname"] = "MUF", ["league"] = 0L, ["teamtype"] = 0L },
            new Dictionary<string, object> { ["index"] = 31L, ["teamname"] = "Made Up Owls", ["abbrname"] = "MUO", ["league"] = 1L, ["teamtype"] = 2L },
        ]));
        return tables;
    }

    private static Dictionary<string, object> Jersey(long team, long index, long isDefault, long light, long style, long variant) => new()
    {
        ["teamid"] = team,
        ["jerseyindex"] = index,
        ["isdefault"] = isDefault,
        ["islightcolor"] = light,
        ["style"] = style,
        ["variant"] = variant,
    };

    private static List<Table> RosterWithJerseys()
    {
        var tables = RosterWithTeams();
        tables.Add(new("stockteamjerseys", "jrsT", [
            new("teamid", "tmid", Kind.Number, 10),
            new("jerseyindex", "jidx", Kind.Number, 8),
            new("isdefault", "isdf", Kind.Number, 2),
            new("islightcolor", "lght", Kind.Number, 1),
            new("style", "styl", Kind.Number, 2),
            new("variant", "vart", Kind.Number, 7),
        ],
        [Jersey(31, 0, 1, 0, 2, 110), Jersey(3, 1, 1, 1, 0, 4), Jersey(3, 0, 0, 0, 1, 7)]));
        return tables;
    }

    private int Write(List<Table> tables, params int[] portraits) =>
        ExtractCli.WriteCatalog(DbBytes(tables), MetaBytes(tables), portraits.ToHashSet(), CatalogFile, new StringWriter(), new StringWriter());

    private static List<T> Query<T>(string path, string sql, Func<SqliteDataReader, T> read)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    [Fact]
    public void Has_a_version_row_and_every_player_with_all_fields()
    {
        Assert.Equal(0, Write(RosterWithTeams(), 5000, 5002));

        Assert.Equal(["2"], Query(CatalogFile, "SELECT value FROM meta WHERE key = 'schema_version'", r => r.GetString(0)));
        var players = Query(
            CatalogFile,
            "SELECT game_id, art_id, first_name, last_name, position, team, overall, has_portrait FROM player ORDER BY game_id",
            r => (r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetString(3), r.GetInt32(4), r.GetInt32(5), r.IsDBNull(6) ? (int?)null : r.GetInt32(6), r.GetInt32(7)));
        Assert.Equal(
            [
                (100, 5000, "Anna", "Alder", 0, 3, (int?)81, 1),
                (101, 5001, "Bo", "Birch", 5, -1, (int?)88, 0),
                (102, 5002, "Cy", "Cedar", 3, 31, (int?)70, 1),
                (103, 5003, "Di", "Dune", 1, 12, (int?)null, 0),
            ],
            players);
    }

    [Fact]
    public void Attributes_are_one_row_per_column_for_skaters_and_goalies()
    {
        Write(RosterWithTeams());

        var rows = Query(CatalogFile, "SELECT game_id, name, value FROM player_attribute ORDER BY game_id, name", r => (r.GetInt32(0), r.GetString(1), r.GetInt32(2)));
        Assert.Equal(
            [
                (100, "c_speed", 90), (100, "skill_overall", 81), (100, "skill_skate", 77),
                (101, "c_5hole", 84), (101, "skill_overall", 88), (101, "skill_reflex", 91),
                (102, "c_speed", 65), (102, "skill_overall", 70), (102, "skill_skate", 60),
            ],
            rows);
    }

    [Fact]
    public void Teams_are_written_and_a_roster_without_the_table_gives_none()
    {
        Write(RosterWithTeams());
        Assert.Equal(
            [(3, "Made Up Foxes", "MUF", 0, 0), (31, "Made Up Owls", "MUO", 1, 2)],
            Query(CatalogFile, "SELECT team_id, name, abbreviation, league, team_type FROM team ORDER BY team_id", r => (r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetInt32(4))));

        Write(MadeUpRoster.Tables());
        Assert.Empty(Query(CatalogFile, "SELECT team_id FROM team", r => r.GetInt32(0)));
        Assert.Equal(4, CatalogWriter.Count(CatalogFile).Players);
    }

    [Fact]
    public void Each_player_has_his_jersey_number_or_none()
    {
        Write(RosterWithJerseys());

        Assert.Equal(
            [(100, (int?)17), (101, 99), (102, 1), (103, null)],
            Query(CatalogFile, "SELECT game_id, jersey_number FROM player ORDER BY game_id", r => (r.GetInt32(0), r.IsDBNull(1) ? (int?)null : r.GetInt32(1))));
        Assert.Equal(3, CatalogWriter.Count(CatalogFile).JerseyNumbers);
    }

    [Fact]
    public void Stock_jerseys_are_written_and_a_roster_without_the_table_gives_none()
    {
        Write(RosterWithJerseys());
        Assert.Equal(
            [(3, 0, 0, 0, 1, 7), (3, 1, 1, 1, 0, 4), (31, 0, 1, 0, 2, 110)],
            Query(
                CatalogFile,
                "SELECT team_id, jersey_index, is_default, is_light, style, variant FROM stock_jersey ORDER BY team_id, jersey_index",
                r => (r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5))));
        Assert.Equal(3, CatalogWriter.Count(CatalogFile).StockJerseys);
        var withJerseys = CatalogWriter.ContentHash(CatalogFile);

        Write(RosterWithTeams());

        Assert.Equal(0, CatalogWriter.Count(CatalogFile).StockJerseys);
        Assert.NotEqual(withJerseys, CatalogWriter.ContentHash(CatalogFile));
    }

    [Fact]
    public void Check_and_extract_print_the_jersey_counts()
    {
        var tables = RosterWithJerseys();
        var written = new StringWriter();
        var checkedText = new StringWriter();

        ExtractCli.WriteCatalog(DbBytes(tables), MetaBytes(tables), new HashSet<int>(), CatalogFile, written, new StringWriter());
        Assert.Equal(0, ExtractCli.Check(CatalogFile, null, checkedText, new StringWriter()));

        foreach (var text in new[] { written.ToString(), checkedText.ToString() })
        {
            Assert.Contains("3 jersey numbers, 3 stock jerseys, format version 2", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Check_refuses_a_catalog_of_an_earlier_format_with_the_usual_message()
    {
        Write(RosterWithTeams());
        using (var connection = new SqliteConnection($"Data Source={CatalogFile};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE meta SET value = '1' WHERE key = 'schema_version'; DROP TABLE stock_jersey";
            command.ExecuteNonQuery();
        }

        var error = new StringWriter();

        Assert.Equal(1, ExtractCli.Check(CatalogFile, null, new StringWriter(), error));
        Assert.Contains("has format version 1; this program reads version 2.", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_player_is_kept_with_no_filtering()
    {
        var bios = Enumerable.Range(0, 300).Select(i => (IReadOnlyDictionary<string, object>?)MadeUpRoster.Bio(1000 + i, "F" + i, "L" + i, 9000 + i, i % 6, i % 40)).ToList();

        Write(MadeUpRoster.Tables(bios));

        Assert.Equal(300, CatalogWriter.Count(CatalogFile).Players);
    }

    [Fact]
    public void Running_again_gives_the_same_rows_and_the_same_numbers()
    {
        var tables = RosterWithTeams();
        Write(tables, 5000);
        var first = CatalogWriter.ContentHash(CatalogFile);
        var counts = CatalogWriter.Count(CatalogFile);

        Thread.Sleep(1100);
        Write(tables, 5000);

        Assert.Equal(first, CatalogWriter.ContentHash(CatalogFile));
        Assert.Equal(counts, CatalogWriter.Count(CatalogFile));
        Assert.Equal(4, counts.Players);
        Assert.Equal(1, counts.WithPortrait);
    }

    [Fact]
    public void A_different_roster_gives_a_different_hash()
    {
        Write(MadeUpRoster.Tables());
        var first = CatalogWriter.ContentHash(CatalogFile);

        Write(RosterWithTeams(), 5000);

        Assert.NotEqual(first, CatalogWriter.ContentHash(CatalogFile));
    }

    [Fact]
    public void A_complete_run_replaces_the_old_catalog_and_leaves_no_temporary_file()
    {
        Write(MadeUpRoster.Tables());
        Assert.Equal(4, CatalogWriter.Count(CatalogFile).Players);

        var bios = new List<IReadOnlyDictionary<string, object>?> { MadeUpRoster.Bio(1, "A", "B", 2, 0, 3) };
        Write(MadeUpRoster.Tables(bios));

        Assert.Equal(1, CatalogWriter.Count(CatalogFile).Players);
        Assert.False(File.Exists(CatalogFile + ".tmp"));
    }

    [Fact]
    public void A_failed_run_leaves_the_old_catalog_unchanged_and_no_temporary_file()
    {
        Write(RosterWithTeams(), 5000);
        var before = CatalogWriter.ContentHash(CatalogFile);
        var bytes = File.ReadAllBytes(CatalogFile);

        // Two players with the same game number cannot be stored: the run fails part way through.
        var twice = new PlayerRecord(7, 1, "A", "B", 0, 1, 50, new Dictionary<string, int>());
        var error = Assert.Throws<CatalogException>(() => CatalogWriter.Write(CatalogFile, [twice, twice], new HashSet<int>(), [], []));

        Assert.Contains("could not be written", error.Message, StringComparison.Ordinal);
        Assert.Equal(before, CatalogWriter.ContentHash(CatalogFile));
        Assert.Equal(bytes, File.ReadAllBytes(CatalogFile));
        Assert.False(File.Exists(CatalogFile + ".tmp"));
    }

    [Fact]
    public void A_damaged_roster_stops_the_command_and_keeps_the_old_catalog()
    {
        var tables = RosterWithTeams();
        Write(tables);
        var before = CatalogWriter.ContentHash(CatalogFile);
        var error = new StringWriter();

        var code = ExtractCli.WriteCatalog(DbBytes(tables)[..30], MetaBytes(tables), new HashSet<int>(), CatalogFile, new StringWriter(), error);

        Assert.Equal(1, code);
        Assert.Contains("could not be built", error.ToString(), StringComparison.Ordinal);
        Assert.Equal(before, CatalogWriter.ContentHash(CatalogFile));
    }

    [Fact]
    public void The_command_prints_counts_and_no_names()
    {
        var tables = RosterWithTeams();
        var output = new StringWriter();

        var code = ExtractCli.WriteCatalog(DbBytes(tables), MetaBytes(tables), new HashSet<int> { 5000 }, CatalogFile, output, new StringWriter());

        Assert.Equal(0, code);
        var text = output.ToString();
        Assert.Contains("4 players (1 with a portrait asset)", text, StringComparison.Ordinal);
        Assert.Contains("2 teams", text, StringComparison.Ordinal);
        Assert.Contains("Content hash: " + CatalogWriter.ContentHash(CatalogFile), text, StringComparison.Ordinal);
        foreach (var name in new[] { "Anna", "Alder", "Birch", "Cedar", "Foxes", "MUF" })
        {
            Assert.DoesNotContain(name, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Check_prints_the_counts_and_hash_of_a_catalog_and_fails_on_a_missing_file()
    {
        Write(RosterWithTeams());
        var output = new StringWriter();
        var error = new StringWriter();

        Assert.Equal(0, ExtractCli.Check(CatalogFile, null, output, error));
        Assert.Contains(CatalogWriter.ContentHash(CatalogFile), output.ToString(), StringComparison.Ordinal);

        Assert.Equal(1, ExtractCli.Check(Path.Combine(folder, "none.db"), null, output, error));
        Assert.Contains("does not exist", error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ui/textures/common/playerportraits/p1234", 1234)]
    [InlineData("ui/textures/common/playerportraits/p0", 0)]
    [InlineData("ui/textures/common/playerportraits/p", null)]
    [InlineData("ui/textures/common/playerportraits/p12a", null)]
    [InlineData("ui/textures/common/playerportraits/q12", null)]
    [InlineData("ui/textures/common/teamlogos/p12", null)]
    public void Portrait_asset_names_give_their_picture_number(string name, int? expected) =>
        Assert.Equal(expected, PortraitScan.PictureNumber(name));

    [Fact]
    public void The_catalog_sits_in_the_data_folder_of_the_local_data_folder() =>
        Assert.Equal(Path.Combine("local", "data", "catalog.db"), ExtractCli.CatalogPath("local"));

    [Theory]
    [InlineData("extract")]
    [InlineData("check", "a", "b")]
    [InlineData("index")]
    public void Wrong_arguments_print_the_usage(params string[] args)
    {
        var error = new StringWriter();

        Assert.Equal(1, ExtractCli.Run(args, new StringWriter(), error));
        Assert.NotEmpty(error.ToString());
    }

    [Fact]
    public void A_game_folder_alone_means_extract_and_needs_the_library_setting()
    {
        var settings = Path.Combine(folder, "hut.jsonc");
        File.WriteAllText(settings, "{ }");
        var error = new StringWriter();

        var code = ExtractCli.Run([folder, "--config", settings], new StringWriter(), error);

        Assert.Equal(1, code);
        Assert.Contains("Oodle", error.ToString(), StringComparison.Ordinal);
    }
}
