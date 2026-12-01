using Hut.Blaze;
using Hut.Core.Config;
using Hut.Data;
using Microsoft.Data.Sqlite;

namespace Hut.Server.Tests;

/// <summary>
/// T-093: the team creation login saves the club (one transaction) and 707, 301 and 104 are
/// answered from the saved club, also after a restart. Every player here is made up.
/// </summary>
public sealed class SavedClubTests : IDisposable
{
    private const ushort SquadLoad = 707;
    private const ushort DeckInfo = 301;
    private const ushort GamerGetInfo = 104;

    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-saved-" + Guid.NewGuid().ToString("N"));

    private string DbPath => Path.Combine(folder, "data", "club.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_creation_login_saves_the_club_with_twenty_cards_the_lineup_and_the_starting_coins()
    {
        var store = ClubStore.Open(DbPath);
        var server = new Server(store, """{ "blaze": { "card_house": { "starting_coins": 4321 } } }""");

        var login = server.Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));

        Assert.True(login.Handled);
        var club = Assert.IsType<SavedClub>(store.Load());
        Assert.Equal(("Keepers", "KEP", 4321L), (club.Name, club.Abbreviation, club.Coins));
        Assert.Equal(club.Coins, club.LedgerSum);
        Assert.Equal(Enumerable.Range(1, 20).Select(i => (long)i), club.Cards.Select(c => c.Id));
        Assert.Equal(Enumerable.Range(1, 20).Select(i => 1000 + i), club.Cards.Select(c => c.CatalogId));
        Assert.Equal(10, club.Cards.Count(c => c.Source == "starter_pack"));
        Assert.Equal(20, club.Lineup.Count);
        Assert.Equal(club.Cards.Select(c => c.Id).Order(), club.Lineup.Select(s => s.CardId).Order());
    }

    [Fact]
    public void The_entry_login_saves_nothing()
    {
        var store = ClubStore.Open(DbPath);
        var server = new Server(store);

        server.Send(CardHouseHandlers.Login, Login(0, "Keepers", "KEP"));

        Assert.Null(store.Load());
    }

    [Fact]
    public void Without_a_player_list_the_creation_saves_nothing()
    {
        var store = ClubStore.Open(DbPath);
        var server = new Server(store, withList: false);

        Assert.True(server.Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP")).Handled);

        Assert.Null(store.Load());
    }

    [Theory]
    [InlineData(SquadLoad)]
    [InlineData(DeckInfo)]
    [InlineData(GamerGetInfo)]
    public void Without_a_saved_club_the_three_requests_are_refused(ushort command)
    {
        var server = new Server(ClubStore.Open(DbPath));

        Assert.False(server.Send(command).Handled);
    }

    [Fact]
    public void The_replies_come_from_the_saved_club_even_for_a_server_that_did_not_create_it()
    {
        var store = ClubStore.Open(DbPath);
        new Server(store, """{ "blaze": { "card_house": { "starting_coins": 4321 } } }""")
            .Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));

        // A new set of handlers over a reopened file: a restart of the server.
        SqliteConnection.ClearAllPools();
        var restarted = new Server(ClubStore.Open(DbPath));

        var squad = restarted.Send(SquadLoad).Body();
        Assert.Equal("Keepers", Text(squad, "NAME"));
        Assert.Equal("KEP", Text(squad, "TMAB"));
        Assert.Equal(20, Items(squad, "PLRS").Count);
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
        var store = ClubStore.Open(DbPath);
        new Server(store, """{ "blaze": { "card_house": { "starting_coins": 4321 } } }""")
            .Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));

        var later = new Server(store, """{ "blaze": { "card_house": { "starting_coins": 99 } } }""");

        Assert.Equal(4321, Number(later.Send(GamerGetInfo).Body(), "CRED"));
    }

    [Fact]
    public void The_squad_from_the_saved_club_equals_the_squad_the_list_alone_gave_in_T091()
    {
        var server = new Server(ClubStore.Open(DbPath));
        server.Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));

        var lines = Items(server.Send(SquadLoad).Body(), "LN");

        var first = Numbers(lines.Single(l => Number(l, "LT") == 0 && Number(l, "LI") == 1), "CDS");
        Assert.Equal([2, 1, 3], first);
        Assert.Equal([6, 12], Numbers(lines.Single(l => Number(l, "LT") == 8), "CDS"));
        Assert.Equal(23, lines.Count);
    }

    [Fact]
    public void A_card_of_a_player_the_list_no_longer_has_is_left_out_of_the_squad()
    {
        var store = ClubStore.Open(DbPath);
        new Server(store).Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));
        var shorter = new PlayerList(List().Players.Take(19).ToList());

        var squad = new Server(store, list: shorter).Send(SquadLoad).Body();

        Assert.Equal(19, Items(squad, "PLRS").Count);
        Assert.All(Items(squad, "LN"), line => Assert.All(Numbers(line, "CDS"), id => Assert.InRange(id, 1, 19)));
    }

    [Fact]
    public void A_failed_save_answers_with_an_error_and_leaves_no_club()
    {
        var store = ClubStore.Open(DbPath);
        Execute("CREATE TRIGGER refuse BEFORE INSERT ON card BEGIN SELECT RAISE(ABORT, 'refused'); END");
        var server = new Server(store);

        var result = server.Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));

        // The dispatcher answers a failing handler with the configured handler error (REQ-103).
        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(result.Reply).Kind);
        Assert.Contains("handler failed", result.ReplyNote);
        Assert.Null(store.Load());
        Assert.False(server.Send(SquadLoad).Handled);
    }

    [Fact]
    public void A_second_creation_replaces_the_saved_club_and_leaves_a_backup_of_the_first()
    {
        var store = ClubStore.Open(DbPath);
        var server = new Server(store, """{ "blaze": { "card_house": { "starting_coins": 4321 } } }""");
        server.Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));

        server.Send(CardHouseHandlers.Login, Login(1, "Others", "OTH"));

        Assert.Equal("Others", Text(server.Send(DeckInfo).Body(), "HNME"));
        var club = Assert.IsType<SavedClub>(store.Load());
        Assert.Equal(("Others", 4321L, 20), (club.Name, club.Coins, club.Cards.Count));
        Assert.Equal(club.Coins, club.LedgerSum);
        var backup = Assert.Single(Directory.GetFiles(Path.Combine(folder, "data", "backups"), "club-*.db"));
        Assert.Equal("Keepers", ClubStore.Open(backup).Load()!.Name);
    }

    [Fact]
    public void The_entry_login_still_answers_no_team_after_a_club_was_saved()
    {
        var server = new Server(ClubStore.Open(DbPath));
        server.Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));

        var next = server.Send(CardHouseHandlers.Login, Login(0, "", ""));

        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(next.Reply).Kind);
    }

    // 20 made-up players; positions repeat 0 to 5; every second one is in the pack.
    private static PlayerList List() =>
        new(Enumerable.Range(1, 20).Select(i => Player(i, (i - 1) % 6)).ToList());

    private static PlayerEntry Player(int i, int position) => new(
        FirstName: $"Testy{i}",
        LastName: $"Madeup{i}",
        Position: position,
        GameId: 1000 + i,
        ArtId: 2000 + i,
        TeamId: 30 + i,
        Overall: 70 + i,
        Ratings: [10 + i, 20 + i, 30 + i, 40 + i, 50 + i],
        InPack: i % 2 == 1);

    private static TdfStruct Login(long createPlayer, string name, string abbreviation) => new(
    [
        new TdfField("CP", new TdfInteger(createPlayer)),
        new TdfField("NAME", new TdfText(name)),
        new TdfField("TMAB", new TdfText(abbreviation)),
    ]);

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
        using var connection = new SqliteConnection($"Data Source={DbPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed class Server
    {
        private readonly Dispatcher dispatcher;

        public Server(ClubStore store, string settings = "{}", bool withList = true, PlayerList? list = null)
        {
            var config = HutConfig.Parse(settings, Path.GetTempPath()).Blaze;
            var players = withList ? list ?? List() : null;
            dispatcher = new Dispatcher(config, CardHouseHandlers.Create(config, players, store));
        }

        public Dispatched Send(ushort command, TdfStruct? body = null)
        {
            var uid = new TdfField("UID", new TdfInteger(7));
            var withUser = new TdfStruct([.. (body ?? new TdfStruct([])).Fields, uid]);
            return dispatcher.Dispatch(new Frame(CardHouseHandlers.Component, command, 9, FrameKind.Request)
            {
                Body = TdfEncoder.Encode(withUser),
            });
        }
    }
}
