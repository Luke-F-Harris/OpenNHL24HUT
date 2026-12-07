using System.Security.Cryptography;
using Hut.Blaze;
using Hut.Core.Config;
using Hut.Data;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Server.Tests;

/// <summary>
/// T-093: the team creation login saves the club (one transaction) and 707, 301 and 104 are
/// answered from the saved club, also after a restart. T-100: the club's cards are chosen from
/// the catalog by the starter squad rules; a missing catalog or too small a pool fails the
/// creation and saves nothing. Every player here is made up.
/// </summary>
public sealed class SavedClubTests : IDisposable
{
    private const ushort SquadLoad = 707;
    private const ushort DeckInfo = 301;
    private const ushort GamerGetInfo = 104;

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Fact]
    public void The_creation_login_saves_the_club_with_twenty_cards_the_lineup_and_the_starting_coins()
    {
        var session = world.Start("""{ "blaze": { "card_house": { "starting_coins": 4321 } } }""");

        var login = session.Send(CardHouseHandlers.Login, CatalogWorld.Login(1, "Keepers", "KEP"));

        Assert.True(login.Handled);
        var club = Assert.IsType<SavedClub>(world.Store.Load());
        Assert.Equal(("Keepers", "KEP", 4321L), (club.Name, club.Abbreviation, club.Coins));
        Assert.Equal(club.Coins, club.LedgerSum);
        Assert.Equal(Enumerable.Range(1, 20).Select(i => (long)i), club.Cards.Select(c => c.Id));
        Assert.Equal(world.Expected.Cards.Select(c => c.Player.GameId), club.Cards.Select(c => c.CatalogId));
        Assert.Equal(
            world.Expected.Cards.Select(c => c.InPack ? "starter_pack" : "starter_squad"),
            club.Cards.Select(c => c.Source));
        Assert.Equal(10, club.Cards.Count(c => c.Source == "starter_pack"));
        var positions = Assert.Single(club.Lineups).Positions;
        Assert.Equal(75, positions.Count);
        Assert.Equal(club.Cards.Select(c => c.Id), positions.Where(card => card != 0).Distinct().Order());
    }

    [Fact]
    public void The_saved_club_holds_the_same_twenty_cards_the_squad_reply_shows()
    {
        var session = world.Created();

        var club = Assert.IsType<SavedClub>(world.Store.Load());
        var shown = Items(session.Send(SquadLoad).Body(), "PLRS");

        Assert.Equal(club.Cards.Select(c => c.Id), shown.Select(c => Number(c, "CID")));
        Assert.Equal(club.Cards.Select(c => (long)c.CatalogId), shown.Select(c => Number(c, "DBID")));
        // The pack's ten cards are the saved pack cards.
        var pack = Items(session.Send(401).Body(), "CDAT");
        Assert.Equal(
            club.Cards.Where(c => c.Source == "starter_pack").Select(c => c.Id),
            pack.Select(c => Number(c, "CID")));
    }

    [Fact]
    public void The_card_numbers_picture_numbers_and_names_are_the_catalog_s()
    {
        var shown = Items(world.Created().Send(SquadLoad).Body(), "PLRS");
        var byGameId = world.Pool.ToDictionary(p => p.GameId);

        Assert.All(shown, card =>
        {
            var player = byGameId[(int)Number(card, "DBID")];
            Assert.Equal(player.GameId, Number(card, "GMID"));
            Assert.Equal(player.ArtId, Number(card, "ARTI"));
            Assert.Equal(player.Position, Number(card, "POSI"));
            Assert.Equal(player.Team, Number(card, "TMID"));
            Assert.Equal(player.Overall!.Value, Number(card, "RTNG"));
            var names = Assert.IsType<TdfList>(Value(card, "STRD")).Items.Select(i => Assert.IsType<TdfText>(i).Value);
            Assert.Equal([player.FirstName, player.LastName], names);
        });
    }

    [Fact]
    public void The_entry_login_saves_nothing()
    {
        var session = world.Start();

        session.Send(CardHouseHandlers.Login, CatalogWorld.Login(0, "Keepers", "KEP"));

        Assert.Null(world.Store.Load());
    }

    [Fact]
    public void The_creation_does_not_change_the_catalog()
    {
        var before = SHA256.HashData(File.ReadAllBytes(world.CatalogPath));

        world.Created();
        SqliteConnection.ClearAllPools();

        Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(world.CatalogPath)));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(world.CatalogPath)!, "catalog.db-*"));
    }

    [Fact]
    public void Without_a_catalog_the_creation_fails_with_a_clear_note_and_saves_nothing()
    {
        using var empty = new CatalogWorld(catalog: false);

        var result = empty.Start().Send(CardHouseHandlers.Login, CatalogWorld.Login(1, "Keepers", "KEP"));

        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(result.Reply).Kind);
        Assert.Contains("handler failed", result.ReplyNote);
        Assert.Contains("does not exist", result.ReplyNote);
        Assert.Null(empty.Store.Load());
    }

    [Fact]
    public void A_pool_that_is_too_small_fails_the_creation_with_a_clear_note_and_saves_nothing()
    {
        // Only three players of each position: 4 are needed of most.
        using var small = new CatalogWorld(MadeUpCatalog.Pool(perPosition: 3));

        var result = small.Start().Send(CardHouseHandlers.Login, CatalogWorld.Login(1, "Keepers", "KEP"));

        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(result.Reply).Kind);
        Assert.Contains("handler failed", result.ReplyNote);
        Assert.Contains("Too few eligible players", result.ReplyNote);
        Assert.Null(small.Store.Load());
    }

    [Fact]
    public void A_catalog_of_another_format_version_fails_the_creation()
    {
        MadeUpCatalog.Write(world.CatalogPath, world.Pool, version: "1");

        var result = world.Start().Send(CardHouseHandlers.Login, CatalogWorld.Login(1, "Keepers", "KEP"));

        Assert.Contains("has format version 1; this program reads version 2.", result.ReplyNote);
        Assert.Null(world.Store.Load());
    }

    [Fact]
    public void A_failed_creation_leaves_an_old_club_and_makes_no_backup()
    {
        world.Created();
        MadeUpCatalog.Write(world.CatalogPath, MadeUpCatalog.Pool(perPosition: 3));

        var result = world.Start().Send(CardHouseHandlers.Login, CatalogWorld.Login(1, "Others", "OTH"));

        Assert.Contains("handler failed", result.ReplyNote);
        var club = Assert.IsType<SavedClub>(world.Store.Load());
        Assert.Equal(("Keepers", 20), (club.Name, club.Cards.Count));
        Assert.False(Directory.Exists(world.BackupFolder));
    }

    [Theory]
    [InlineData(SquadLoad)]
    [InlineData(DeckInfo)]
    [InlineData(GamerGetInfo)]
    [InlineData(401)]
    public void Without_a_saved_club_the_four_requests_are_refused(ushort command)
    {
        Assert.False(world.Start().Send(command).Handled);
    }

    [Fact]
    public void The_replies_come_from_the_saved_club_even_for_a_server_that_did_not_create_it()
    {
        world.Created("""{ "blaze": { "card_house": { "starting_coins": 4321 } } }""");

        // A new set of handlers over a reopened file: a restart of the server.
        SqliteConnection.ClearAllPools();
        var restarted = world.Start(store: ClubStore.Open(world.ClubPath));

        var squad = restarted.Send(SquadLoad).Body();
        Assert.Equal("Keepers", Text(squad, "NAME"));
        Assert.Equal("KEP", Text(squad, "TMAB"));
        Assert.Equal(20, Items(squad, "PLRS").Count);
        Assert.Equal(10, Items(restarted.Send(401).Body(), "CDAT").Count);
        var deck = restarted.Send(DeckInfo).Body();
        Assert.Equal("Keepers", Text(deck, "HNME"));
        Assert.Equal("KEP", Text(deck, "HABR"));
        Assert.Equal(4321, Number(Struct(deck, "GEN"), "CRED"));
        var gamer = restarted.Send(GamerGetInfo).Body();
        Assert.Equal(4321, Number(gamer, "CRED"));
        Assert.Equal("Keepers", Text(Struct(gamer, "INFO"), "NAME"));
    }

    [Fact]
    public void The_coins_answered_are_the_saved_balance_not_the_current_setting()
    {
        world.Created("""{ "blaze": { "card_house": { "starting_coins": 4321 } } }""");

        var later = world.Start("""{ "blaze": { "card_house": { "starting_coins": 99 } } }""");

        Assert.Equal(4321, Number(later.Send(GamerGetInfo).Body(), "CRED"));
    }

    [Fact]
    public void The_squad_lines_come_from_the_saved_cards_positions()
    {
        var session = world.Created();

        var lines = Items(session.Send(SquadLoad).Body(), "LN");

        var first = Numbers(lines.Single(l => Number(l, "LT") == 0 && Number(l, "LI") == 1), "CDS");
        Assert.Equal([5, 1, 9], first);
        Assert.Equal([19, 20], Numbers(lines.Single(l => Number(l, "LT") == 8), "CDS"));
        Assert.Equal(23, lines.Count);
    }

    [Fact]
    public void A_card_of_a_player_the_catalog_no_longer_has_is_left_out_of_the_squad()
    {
        var session = world.Created();
        var gone = world.Expected.Cards[19].Player.GameId;
        world.Rewrite(world.Pool.Where(p => p.GameId != gone));

        var squad = session.Send(SquadLoad).Body();

        Assert.Equal(19, Items(squad, "PLRS").Count);
        // The lost card's positions are empty (0, T-120).
        Assert.All(Items(squad, "LN"), line => Assert.All(Numbers(line, "CDS"), id => Assert.InRange(id, 0, 19)));
    }

    [Fact]
    public void A_saved_club_with_a_missing_catalog_fails_the_squad_request_with_the_handler_error()
    {
        world.Created();
        File.Delete(world.CatalogPath);

        var result = world.Start().Send(SquadLoad);

        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(result.Reply).Kind);
        Assert.Contains("handler failed", result.ReplyNote);
    }

    [Fact]
    public void A_failed_save_answers_with_an_error_and_leaves_no_club()
    {
        Execute("CREATE TRIGGER refuse BEFORE INSERT ON card BEGIN SELECT RAISE(ABORT, 'refused'); END");
        var session = world.Start();

        var result = session.Send(CardHouseHandlers.Login, CatalogWorld.Login(1, "Keepers", "KEP"));

        // The dispatcher answers a failing handler with the configured handler error (REQ-103).
        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(result.Reply).Kind);
        Assert.Contains("handler failed", result.ReplyNote);
        Assert.Null(world.Store.Load());
        Assert.False(session.Send(SquadLoad).Handled);
    }

    [Fact]
    public void A_second_creation_replaces_the_saved_club_and_leaves_a_backup_of_the_first()
    {
        var session = world.Start("""{ "blaze": { "card_house": { "starting_coins": 4321 } } }""");
        session.Send(CardHouseHandlers.Login, CatalogWorld.Login(1, "Keepers", "KEP"));

        session.Send(CardHouseHandlers.Login, CatalogWorld.Login(1, "Others", "OTH"));

        Assert.Equal("Others", Text(session.Send(DeckInfo).Body(), "HNME"));
        var club = Assert.IsType<SavedClub>(world.Store.Load());
        Assert.Equal(("Others", 4321L, 20), (club.Name, club.Coins, club.Cards.Count));
        Assert.Equal(club.Coins, club.LedgerSum);
        var backup = Assert.Single(Directory.GetFiles(world.BackupFolder, "club-*.db"));
        Assert.Equal("Keepers", ClubStore.Open(backup).Load()!.Name);
    }

    [Fact]
    public void The_entry_login_finds_the_team_after_a_club_was_saved()
    {
        var session = world.Created();

        var next = session.Send(CardHouseHandlers.Login, CatalogWorld.Login(0, "", ""));

        // T-102; the fields are checked in EntryLoginTests.
        Assert.Equal("Keepers", Text(next.Body(), "NAME"));
    }

    [Fact]
    public void The_temporary_player_list_is_gone()
    {
        // The list type, its entry type and its file name no longer exist in the program or its settings.
        var assemblies = new[] { typeof(CardHouseHandlers).Assembly, typeof(HutConfig).Assembly, typeof(ClubStore).Assembly };
        var names = assemblies.SelectMany(a => a.GetTypes()).Select(t => t.Name).ToList();
        Assert.DoesNotContain("PlayerList", names);
        Assert.DoesNotContain("PlayerEntry", names);

        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var settings = File.ReadAllText(Path.Combine(folder, "config", "hut.jsonc"));
        Assert.DoesNotContain("player-list", settings, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("player list", settings, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(Path.Combine(folder, "src", "Hut.Core", "Config", "PlayerList.cs")));
    }

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static TdfStruct Struct(TdfStruct message, string tag) => Assert.IsType<TdfStruct>(Value(message, tag));

    private static List<TdfStruct> Items(TdfStruct body, string tag) =>
        Assert.IsType<TdfList>(Value(body, tag)).Items.Select(Assert.IsType<TdfStruct>).ToList();

    private static List<long> Numbers(TdfStruct message, string tag) =>
        Assert.IsType<TdfList>(Value(message, tag)).Items.Select(i => Assert.IsType<TdfInteger>(i).Value).ToList();

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={world.ClubPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
