using System.Text;
using Hut.Extract.Archive;
using Hut.Extract.Database;
using static Hut.Extract.Tests.MadeUpT3db;

namespace Hut.Extract.Tests;

internal static class MadeUpRoster
{
    public static Dictionary<string, object> Bio(int id, string first, string last, int art, int position, int team, int jersey = 0) => new()
    {
        ["game_id"] = (long)id,
        ["firstname"] = first,
        ["lastname"] = last,
        ["artid"] = (long)art,
        ["positionprimary"] = (long)position,
        ["team"] = (long)team,
        ["jersey"] = (long)jersey,
    };

    public static List<Table> Tables(IReadOnlyList<IReadOnlyDictionary<string, object>?>? bio = null) =>
    [
        new("exhibitionplayerbiotable", "bioT", [
            new("game_id", "gmid", Kind.Number, 16),
            new("firstname", "frst", Kind.FixedText, 8 * 12),
            new("lastname", "last", Kind.FixedText, 8 * 12),
            new("artid", "arti", Kind.Number, 16),
            new("positionprimary", "posi", Kind.Number, 3, -1),
            new("team", "team", Kind.Number, 10, -1),
            new("jersey", "jrsy", Kind.Number, 7),
        ], bio ??
        [
            Bio(100, "Anna", "Alder", 5000, 0, 3, 17),
            Bio(101, "Bo", "Birch", 5001, 5, -1, 99),
            Bio(102, "Cy", "Cedar", 5002, 3, 31, 1),
            Bio(103, "Di", "Dune", 5003, 1, 12),
        ]),
        new("exhibitionskaterai", "skat", [
            new("game_id", "gmid", Kind.Number, 16),
            new("skill_overall", "ovrl", Kind.Number, 7),
            new("skill_skate", "skte", Kind.Number, 7),
            new("c_speed", "cspd", Kind.Number, 7),
            new("trait0", "trt0", Kind.Number, 1),
            new("growthmod", "grow", Kind.Number, 5, -16),
        ],
        [
            new Dictionary<string, object> { ["game_id"] = 100L, ["skill_overall"] = 81L, ["skill_skate"] = 77L, ["c_speed"] = 90L, ["trait0"] = 1L, ["growthmod"] = -3L },
            new Dictionary<string, object> { ["game_id"] = 102L, ["skill_overall"] = 70L, ["skill_skate"] = 60L, ["c_speed"] = 65L, ["trait0"] = 0L, ["growthmod"] = 0L },
        ]),
        new("exhibitiongoalieai", "goal", [
            new("game_id", "gmid", Kind.Number, 16),
            new("skill_overall", "ovrl", Kind.Number, 7),
            new("skill_reflex", "refl", Kind.Number, 7),
            new("c_5hole", "c5ho", Kind.Number, 7),
        ],
        [
            new Dictionary<string, object> { ["game_id"] = 101L, ["skill_overall"] = 88L, ["skill_reflex"] = 91L, ["c_5hole"] = 84L },
        ]),
    ];

    public static T3dbDatabase Open(IReadOnlyList<Table> tables) => T3dbDatabase.Open(DbBytes(tables), MetaBytes(tables));
}

public class T3dbDatabaseTests
{
    [Fact]
    public void Numbers_are_read_across_byte_boundaries_with_their_smallest_value_added()
    {
        var tables = MadeUpRoster.Tables();
        var db = MadeUpRoster.Open(tables);

        var rows = db.Rows("exhibitionplayerbiotable").ToList();

        Assert.Equal(4, rows.Count);
        Assert.Equal(100, rows[0].Integer("game_id"));
        Assert.Equal(5000, rows[0].Integer("artid"));
        Assert.Equal(0, rows[0].Integer("positionprimary"));
        Assert.Equal(3, rows[0].Integer("team"));
        Assert.Equal(-1, rows[1].Integer("team")); // free agent: stored 0, smallest value -1
        Assert.Equal(31, rows[2].Integer("team"));
        Assert.Equal(12, rows[3].Integer("team"));
        Assert.Equal(3, db.TableCount);
        Assert.True(db.HasTable("exhibitiongoalieai"));
        Assert.False(db.HasTable("nothing"));
    }

    [Fact]
    public void Fixed_text_stops_at_the_first_zero_byte()
    {
        var db = MadeUpRoster.Open(MadeUpRoster.Tables([MadeUpRoster.Bio(1, "Anna", "Ängström", 1, 0, 0)]));

        var row = db.Rows("exhibitionplayerbiotable").Single();

        Assert.Equal("Anna", row.Text("firstname"));
        Assert.Equal("Ängström", row.Text("lastname"));
    }

    [Fact]
    public void A_deleted_record_and_unwritten_capacity_are_skipped()
    {
        var bio = new IReadOnlyDictionary<string, object>?[]
        {
            MadeUpRoster.Bio(1, "A", "One", 1, 0, 0),
            null,
            MadeUpRoster.Bio(3, "C", "Three", 3, 2, 2),
        };
        var db = MadeUpRoster.Open(MadeUpRoster.Tables(bio));

        var ids = db.Rows("exhibitionplayerbiotable").Select(r => r.Integer("game_id")).ToList();

        Assert.Equal([1L, 3L], ids);
    }

    [Fact]
    public void Decimals_and_both_kinds_of_Huffman_text_are_read()
    {
        var tables = new List<Table>
        {
            new("things", "thng", [
                new("weight", "wght", Kind.Decimal),
                new("short", "shrt", Kind.ShortHuffman),
                new("long", "long", Kind.LongHuffman),
                new("n", "nnnn", Kind.Number, 4),
            ],
            [
                new Dictionary<string, object> { ["weight"] = 1.5, ["short"] = "hello world", ["long"] = "Mixed Case, with: punctuation", ["n"] = 9L },
                new Dictionary<string, object> { ["weight"] = -2.25, ["short"] = string.Empty, ["long"] = "x", ["n"] = 0L },
            ]),
        };
        var db = MadeUpRoster.Open(tables);

        var rows = db.Rows("things").ToList();

        Assert.Equal(1.5, rows[0].Values["weight"]);
        Assert.Equal("hello world", rows[0].Text("short"));
        Assert.Equal("Mixed Case, with: punctuation", rows[0].Text("long"));
        Assert.Equal(9, rows[0].Integer("n"));
        Assert.Equal(-2.25, rows[1].Values["weight"]);
        Assert.Equal(string.Empty, rows[1].Text("short"));
        Assert.Equal("x", rows[1].Text("long"));
    }

    [Fact]
    public void A_field_the_description_does_not_name_is_left_out()
    {
        var tables = MadeUpRoster.Tables();
        var meta = Encoding.UTF8.GetString(MetaBytes(tables)).Replace("shortname=\"posi\"", "shortname=\"zzzz\"", StringComparison.Ordinal);
        var db = T3dbDatabase.Open(DbBytes(tables), Encoding.UTF8.GetBytes(meta));

        var row = db.Rows("exhibitionplayerbiotable").First();

        Assert.Null(row.TryInteger("positionprimary"));
        Assert.Throws<ArchiveFormatException>(() => row.Integer("positionprimary"));
        Assert.Throws<ArchiveFormatException>(() => row.Text("game_id"));
    }

    [Fact]
    public void Bytes_that_are_not_a_database_are_refused_in_plain_words()
    {
        var tables = MadeUpRoster.Tables();
        var good = DbBytes(tables);
        var meta = MetaBytes(tables);

        var wrongSignature = (byte[])good.Clone();
        wrongSignature[0] = 0x45;
        Assert.Contains("signature", Assert.Throws<ArchiveFormatException>(() => T3dbDatabase.Open(wrongSignature, meta)).Message, StringComparison.Ordinal);
        Assert.Throws<ArchiveFormatException>(() => T3dbDatabase.Open(good[..10], meta));
        Assert.Throws<ArchiveFormatException>(() => T3dbDatabase.Open(good, Encoding.UTF8.GetBytes("<database><table")));

        var cut = T3dbDatabase.Open(good[..(good.Length - 40)], meta);
        Assert.Throws<ArchiveFormatException>(() => cut.Rows("exhibitiongoalieai").ToList());
    }

    [Fact]
    public void An_unknown_table_and_a_table_missing_from_the_file_are_named()
    {
        var tables = MadeUpRoster.Tables();
        var db = MadeUpRoster.Open(tables);
        Assert.Contains("nothing", Assert.Throws<ArchiveFormatException>(() => db.Rows("nothing").ToList()).Message, StringComparison.Ordinal);

        var onlyBio = DbBytes(tables.Take(1).ToList());
        var partial = T3dbDatabase.Open(onlyBio, MetaBytes(tables));
        Assert.Contains("exhibitionskaterai", Assert.Throws<ArchiveFormatException>(() => partial.Rows("exhibitionskaterai").ToList()).Message, StringComparison.Ordinal);
    }
}

public class PlayerCatalogTests
{
    [Fact]
    public void Players_are_joined_with_their_ratings_by_game_number()
    {
        var catalog = PlayerCatalog.Read(MadeUpRoster.Open(MadeUpRoster.Tables()));

        Assert.Equal(4, catalog.Players.Count);
        Assert.Equal(1, catalog.WithoutRatings); // player 103 has no rating record

        var skater = catalog.Players[0];
        Assert.Equal(new PlayerRecord(100, 5000, "Anna", "Alder", 0, 3, 81, skater.Attributes, 17), skater);
        // Player 103 has 0, which is no number.
        Assert.Equal([17, 99, 1, null], catalog.Players.Select(p => p.JerseyNumber));
        Assert.Equal(new Dictionary<string, int> { ["skill_overall"] = 81, ["skill_skate"] = 77, ["c_speed"] = 90 }, skater.Attributes);
        Assert.False(skater.IsGoalie);

        var goalie = catalog.Players[1];
        Assert.True(goalie.IsGoalie);
        Assert.Equal(-1, goalie.Team);
        Assert.Equal(88, goalie.Overall);
        Assert.Equal(new Dictionary<string, int> { ["skill_overall"] = 88, ["skill_reflex"] = 91, ["c_5hole"] = 84 }, goalie.Attributes);

        var unrated = catalog.Players[3];
        Assert.Null(unrated.Overall);
        Assert.Empty(unrated.Attributes);
    }

    [Fact]
    public void A_roster_without_the_jersey_field_gives_no_numbers()
    {
        var tables = MadeUpRoster.Tables();
        var meta = Encoding.UTF8.GetString(MetaBytes(tables)).Replace("shortname=\"jrsy\"", "shortname=\"zzzz\"", StringComparison.Ordinal);

        var catalog = PlayerCatalog.Read(T3dbDatabase.Open(DbBytes(tables), Encoding.UTF8.GetBytes(meta)));

        Assert.All(catalog.Players, p => Assert.Null(p.JerseyNumber));
    }

    [Fact]
    public void A_missing_player_table_stops_with_the_table_name()
    {
        var tables = MadeUpRoster.Tables().Where(t => t.Name != "exhibitiongoalieai").ToList();
        var db = T3dbDatabase.Open(DbBytes(tables), MetaBytes(tables));

        var error = Assert.Throws<ArchiveFormatException>(() => PlayerCatalog.Read(db));

        Assert.Contains("exhibitiongoalieai", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_report_prints_counts_and_numbers_but_never_names()
    {
        var tables = MadeUpRoster.Tables();
        var output = new StringWriter();
        var error = new StringWriter();

        var code = ExtractCli.PlayerReport(DbBytes(tables), MetaBytes(tables), output, error);

        Assert.Equal(0, code);
        var text = output.ToString();
        Assert.Contains("Players: 4", text, StringComparison.Ordinal);
        Assert.Contains("without a rating record: 1", text, StringComparison.Ordinal);
        Assert.Contains("game_id 100", text, StringComparison.Ordinal);
        Assert.Contains("skill_overall 81", text, StringComparison.Ordinal);
        foreach (var name in new[] { "Anna", "Alder", "Birch", "Cedar", "Dune" })
        {
            Assert.DoesNotContain(name, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_report_says_so_when_the_bytes_are_no_database()
    {
        var tables = MadeUpRoster.Tables();
        var error = new StringWriter();

        var code = ExtractCli.PlayerReport([1, 2, 3], MetaBytes(tables), new StringWriter(), error);

        Assert.Equal(1, code);
        Assert.Contains("signature", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_players_verb_needs_a_game_folder_and_takes_a_config_option()
    {
        var error = new StringWriter();
        Assert.Equal(1, ExtractCli.Run(["players"], new StringWriter(), error));
        Assert.Equal(1, ExtractCli.Run(["players", Path.Combine(Path.GetTempPath(), "no-such-" + Guid.NewGuid().ToString("N"))], new StringWriter(), error));
        Assert.Contains("does not exist", error.ToString(), StringComparison.Ordinal);
    }
}
