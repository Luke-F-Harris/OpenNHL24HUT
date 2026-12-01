using Hut.Blaze;
using Hut.Core.Config;
using Hut.Data;
using Microsoft.Data.Sqlite;

namespace Hut.Server.Tests;

/// <summary>
/// The squad and team replies of T-091 (R-029 section 5): after a team was created they
/// answer 707, 301 and 104; before that they stay refused. Every player here is made up.
/// </summary>
public sealed class SquadAndTeamTests : IDisposable
{
    private const ushort SquadLoad = 707;
    private const ushort DeckInfo = 301;
    private const ushort GamerGetInfo = 104;

    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-squad-" + Guid.NewGuid().ToString("N"));
    private int stores;

    // R-029 section 5: lines per type and cards per line.
    private static readonly (int Lines, int Cards)[] LineShapes =
        [(4, 3), (3, 2), (2, 5), (2, 4), (3, 4), (3, 3), (1, 5), (1, 2), (1, 2), (3, 3)];

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(SquadLoad)]
    [InlineData(DeckInfo)]
    [InlineData(GamerGetInfo)]
    public void Before_a_team_was_created_the_three_requests_are_refused(ushort command)
    {
        var session = Open(List());

        var result = session.Send(command);

        Assert.False(result.Handled);
        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(result.Reply).Kind);
    }

    [Theory]
    [InlineData(SquadLoad)]
    [InlineData(DeckInfo)]
    [InlineData(GamerGetInfo)]
    public void The_entry_login_does_not_create_a_team(ushort command)
    {
        var session = Open(List());
        session.Send(CardHouseHandlers.Login, Login(0, "Keepers", "KEP"));

        Assert.False(session.Send(command).Handled);
    }

    [Theory]
    [InlineData(SquadLoad)]
    [InlineData(DeckInfo)]
    [InlineData(GamerGetInfo)]
    public void Without_a_player_list_the_three_requests_stay_refused_after_the_creation(ushort command)
    {
        var session = Open(null);
        session.Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));

        Assert.False(session.Send(command).Handled);
    }

    [Fact]
    public void The_entry_login_still_gets_the_configured_error_after_a_team_was_created()
    {
        var session = Open(List());
        session.Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));

        var next = session.Send(CardHouseHandlers.Login, Login(0, "", ""));

        var reply = Assert.IsType<Frame>(next.Reply);
        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
    }

    [Fact]
    public void The_squad_is_active_and_holds_the_twenty_cards_of_the_pack_format()
    {
        var body = Created().Send(SquadLoad).Body();

        Assert.Equal(1, Number(body, "ACTV"));
        Assert.True(Number(body, "SQID") > 0);
        var players = Cards(body, "PLRS");
        Assert.Equal(Enumerable.Range(1, 20).Select(i => (long)i), players.Select(c => Number(c, "CID")));
        // The same card as in the pack: the third player of the list.
        var card = players[2];
        Assert.Equal(1003, Number(card, "DBID"));
        Assert.Equal(2, Number(card, "SUB"));
        Assert.Equal(5, Numbers(card, "ATTR").Count);
        Assert.Equal(5, Numbers(card, "TRNG").Count);
    }

    [Fact]
    public void The_cards_of_the_squad_are_the_cards_of_the_pack()
    {
        var session = Created();
        var pack = Cards(session.Send(401).Body(), "CDAT");
        var squad = Cards(session.Send(SquadLoad).Body(), "PLRS");

        foreach (var packed in pack)
        {
            var same = Assert.Single(squad, c => Number(c, "CID") == Number(packed, "CID"));
            Assert.Equal(TdfEncoder.Encode(packed).ToArray(), TdfEncoder.Encode(same).ToArray());
        }
    }

    [Fact]
    public void The_squad_carries_the_team_name_the_abbreviation_and_a_logo_number()
    {
        var body = Created().Send(SquadLoad).Body();

        Assert.Equal("Keepers", Text(body, "NAME"));
        Assert.Equal("KEP", Text(body, "TMAB"));
        // A team number of the list (R-029: LOGO is a team number, inferred).
        Assert.Contains(Number(body, "LOGO"), Enumerable.Range(1, 20).Select(i => (long)(30 + i)));
    }

    [Fact]
    public void The_squad_holds_no_field_beyond_those_of_R029()
    {
        var body = Created().Send(SquadLoad).Body();

        Assert.Equal(
            ["ACTV", "LN", "LOGO", "NAME", "PLRS", "SQID", "TMAB", "UID"],
            body.Fields.Select(f => f.Tag).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_lines_have_the_counts_of_R029_with_numbers_from_1_and_no_empty_slot()
    {
        var lines = Lines(Created().Send(SquadLoad).Body());

        for (var type = 0; type < LineShapes.Length; type++)
        {
            var ofType = lines.Where(l => Number(l, "LT") == type).ToList();
            Assert.Equal(LineShapes[type].Lines, ofType.Count);
            Assert.Equal(
                Enumerable.Range(1, LineShapes[type].Lines).Select(i => (long)i), ofType.Select(l => Number(l, "LI")));
            Assert.All(ofType, line =>
            {
                var cards = Numbers(line, "CDS");
                Assert.Equal(LineShapes[type].Cards, cards.Count);
                Assert.All(cards, id => Assert.InRange(id, 1, 20));
            });
        }
    }

    [Fact]
    public void A_line_does_not_use_one_player_twice()
    {
        var lines = Lines(Created().Send(SquadLoad).Body());

        Assert.All(lines, line =>
        {
            var cards = Numbers(line, "CDS");
            Assert.Equal(cards.Count, cards.Distinct().Count());
        });
    }

    [Fact]
    public void The_forward_lines_take_a_winger_a_centre_and_a_winger_by_the_list_s_positions()
    {
        var lines = Lines(Created().Send(SquadLoad).Body());

        // The made-up list repeats positions 0 to 5 (C, LW, RW, LD, RD, G); players 1, 7, 13, 19
        // are centres, 2, 8, 14, 20 left wingers, 3, 9, 15 right wingers.
        var first = Numbers(lines.Single(l => Number(l, "LT") == 0 && Number(l, "LI") == 1), "CDS");
        Assert.Equal([2, 1, 3], first);
        var goalies = Numbers(lines.Single(l => Number(l, "LT") == 8), "CDS");
        Assert.Equal([6, 12], goalies);
    }

    [Fact]
    public void A_list_without_enough_players_of_a_position_still_gives_valid_numbers()
    {
        // Twenty skaters, no goalie at all: no goalie line is sent, nothing is 0 or out of range.
        var players = Enumerable.Range(1, 20).Select(i => Player(i, i % 5)).ToList();
        var lines = Lines(Created(new PlayerList(players)).Send(SquadLoad).Body());

        Assert.DoesNotContain(lines, l => Number(l, "LT") == 8);
        Assert.All(lines, line =>
        {
            Assert.True(Number(line, "LI") >= 1);
            Assert.All(Numbers(line, "CDS"), id => Assert.InRange(id, 1, 20));
        });
    }

    [Fact]
    public void The_team_info_has_the_user_name_abbreviation_and_the_configured_coins()
    {
        var body = Created("""{ "blaze": { "card_house": { "starting_coins": 4321 } } }""").Send(DeckInfo).Body();

        Assert.Equal("Keepers", Text(body, "HNME"));
        Assert.Equal("KEP", Text(body, "HABR"));
        Assert.Equal(7, Number(body, "UID"));
        var general = Assert.IsType<TdfStruct>(Assert.Single(body.Fields, f => f.Tag == "GEN").Value);
        Assert.Equal(4321, Number(general, "CRED"));
    }

    [Fact]
    public void The_gamer_info_has_the_credits_name_and_abbreviation()
    {
        var body = Created("""{ "blaze": { "card_house": { "starting_coins": 4321 } } }""").Send(GamerGetInfo).Body();

        Assert.Equal(7, Number(body, "UID"));
        Assert.Equal(4321, Number(body, "CRED"));
        var info = Assert.IsType<TdfStruct>(Assert.Single(body.Fields, f => f.Tag == "INFO").Value);
        Assert.Equal("Keepers", Text(info, "NAME"));
        Assert.Equal("KEP", Text(info, "TMAB"));
    }

    [Fact]
    public void A_second_creation_replaces_the_saved_club()
    {
        var session = Created();
        session.Send(CardHouseHandlers.Login, Login(1, "Others", "OTH"));

        Assert.Equal("Others", Text(session.Send(DeckInfo).Body(), "HNME"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2147483648)]
    public void Starting_coins_that_do_not_fit_are_refused(long coins) =>
        Assert.Throws<ConfigException>(() => HutConfig.Parse(
            $$"""{ "blaze": { "card_house": { "starting_coins": {{coins}} } } }""", Path.GetTempPath()));

    [Fact]
    public void The_project_file_holds_the_starting_coins_with_a_comment_citing_the_owner_s_decision()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");
        var lines = File.ReadAllLines(path).Select(l => l.Trim()).ToList();
        var at = lines.FindIndex(l => l.StartsWith("\"starting_coins\"", StringComparison.Ordinal));
        Assert.True(at > 0, "starting_coins is not in the file.");
        var comment = lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal)).ToList();

        Assert.Contains(comment, l => l.Contains("laceholder", StringComparison.Ordinal));
        Assert.Contains(comment, l => l.Contains("2026-12-01", StringComparison.Ordinal));
        Assert.Contains(comment, l => l.Contains("3.5", StringComparison.Ordinal));
        Assert.True(HutConfig.Load(path).Blaze.CardHouseStartingCoins >= 0);
    }

    // The club is saved in a file of its own for each session (T-093).
    private Session Open(PlayerList? players, string settings = "{}") => new(
        players, settings, ClubStore.Open(Path.Combine(folder, $"store{++stores}", "club.db")));

    private Session Created(PlayerList? players = null) => Created("{}", players);

    private Session Created(string settings, PlayerList? players = null)
    {
        var session = Open(players ?? List(), settings);
        session.Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));
        return session;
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

    private static List<TdfStruct> Cards(TdfStruct body, string tag) =>
        Assert.IsType<TdfList>(Value(body, tag)).Items.Select(Assert.IsType<TdfStruct>).ToList();

    private static List<TdfStruct> Lines(TdfStruct body) => Cards(body, "LN");

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static List<long> Numbers(TdfStruct message, string tag) =>
        Assert.IsType<TdfList>(Value(message, tag)).Items.Select(i => Assert.IsType<TdfInteger>(i).Value).ToList();

    // One connection's worth of requests against one set of handlers.
    private sealed class Session
    {
        private readonly Dispatcher dispatcher;

        public Session(PlayerList? players, string settings, ClubStore store)
        {
            var config = HutConfig.Parse(settings, Path.GetTempPath()).Blaze;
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

internal static class DispatchedExtensions
{
    // The reply's body decoded from its bytes, as the game would read it.
    public static TdfStruct Body(this Dispatched result)
    {
        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.Reply, reply.Kind);
        return TdfDecoder.Decode(reply.Body.Span);
    }
}
