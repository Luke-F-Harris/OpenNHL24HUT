using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server.Tests;

/// <summary>
/// The squad and team replies of T-091 (R-029 section 5): after a team was created they
/// answer 707, 301 and 104; before that they stay refused. The cards come from a made-up
/// catalog (T-100). Every player here is made up.
/// </summary>
public sealed class SquadAndTeamTests : IDisposable
{
    private const ushort SquadLoad = 707;
    private const ushort DeckInfo = 301;
    private const ushort GamerGetInfo = 104;

    // R-029 section 5: lines per type and cards per line.
    private static readonly (int Lines, int Cards)[] LineShapes =
        [(4, 3), (3, 2), (2, 5), (2, 4), (3, 4), (3, 3), (1, 5), (1, 2), (1, 2), (3, 3)];

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Theory]
    [InlineData(SquadLoad)]
    [InlineData(DeckInfo)]
    [InlineData(GamerGetInfo)]
    public void Before_a_team_was_created_the_three_requests_are_refused(ushort command)
    {
        var result = world.Start().Send(command);

        Assert.False(result.Handled);
        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(result.Reply).Kind);
    }

    [Theory]
    [InlineData(SquadLoad)]
    [InlineData(DeckInfo)]
    [InlineData(GamerGetInfo)]
    public void The_entry_login_does_not_create_a_team(ushort command)
    {
        var session = world.Start();
        session.Send(CardHouseHandlers.Login, CatalogWorld.Login(0, "Keepers", "KEP"));

        Assert.False(session.Send(command).Handled);
    }

    [Theory]
    [InlineData(SquadLoad)]
    [InlineData(DeckInfo)]
    [InlineData(GamerGetInfo)]
    public void Without_a_catalog_the_creation_fails_and_the_three_requests_stay_refused(ushort command)
    {
        using var empty = new CatalogWorld(catalog: false);
        var session = empty.Start();

        var login = session.Send(CardHouseHandlers.Login, CatalogWorld.Login(1, "Keepers", "KEP"));

        Assert.Contains("handler failed", login.ReplyNote);
        Assert.False(session.Send(command).Handled);
    }

    [Fact]
    public void With_the_saved_club_switched_off_the_entry_gets_the_configured_error_after_a_creation()
    {
        var session = world.Created("""{ "blaze": { "card_house": { "open_saved_club": false } } }""");

        var next = session.Send(CardHouseHandlers.Login, CatalogWorld.Login(0, "", ""));

        var reply = Assert.IsType<Frame>(next.Reply);
        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
    }

    [Fact]
    public void The_squad_is_active_and_holds_the_twenty_cards_of_the_pack_format()
    {
        var body = world.Created().Send(SquadLoad).Body();

        Assert.Equal(1, Number(body, "ACTV"));
        Assert.True(Number(body, "SQID") > 0);
        var players = Cards(body, "PLRS");
        Assert.Equal(Enumerable.Range(1, 20).Select(i => (long)i), players.Select(c => Number(c, "CID")));
        // The third card of the squad rules' order.
        var expected = world.Expected.Cards[2];
        var card = players[2];
        Assert.Equal(expected.Player.GameId, Number(card, "DBID"));
        Assert.Equal(expected.Player.Position, Number(card, "SUB"));
        Assert.Equal(expected.Ratings.Select(r => (long)r), Numbers(card, "ATTR"));
        Assert.Equal(5, Numbers(card, "TRNG").Count);
    }

    [Fact]
    public void The_cards_of_the_squad_are_the_cards_of_the_pack()
    {
        var session = world.Created();
        var pack = Cards(session.Send(401).Body(), "CDAT");
        var squad = Cards(session.Send(SquadLoad).Body(), "PLRS");

        Assert.Equal(10, pack.Count);
        foreach (var packed in pack)
        {
            var same = Assert.Single(squad, c => Number(c, "CID") == Number(packed, "CID"));
            Assert.Equal(TdfEncoder.Encode(packed).ToArray(), TdfEncoder.Encode(same).ToArray());
        }
    }

    [Fact]
    public void The_squad_carries_the_team_name_the_abbreviation_and_a_logo_number()
    {
        var body = world.Created().Send(SquadLoad).Body();

        Assert.Equal("Keepers", Text(body, "NAME"));
        Assert.Equal("KEP", Text(body, "TMAB"));
        // A team number of the roster (R-029: LOGO is a team number, inferred).
        Assert.InRange(Number(body, "LOGO"), 0, 31);
    }

    [Fact]
    public void The_squad_holds_no_field_beyond_those_of_R029_and_the_default_strategies_of_T134()
    {
        var body = world.Created().Send(SquadLoad).Body();

        Assert.Equal(
            ["ACTV", "JEAA", "JEHA", "JERA", "JERH", "LN", "LOGO", "NAME", "PLRS", "RTNG", "SQID", "STGY", "TMAB", "UID"],
            body.Fields.Select(f => f.Tag).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_lines_have_the_counts_of_R029_with_numbers_from_1_and_no_empty_slot()
    {
        var lines = Lines(world.Created().Send(SquadLoad).Body());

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
        var lines = Lines(world.Created().Send(SquadLoad).Body());

        Assert.All(lines, line =>
        {
            var cards = Numbers(line, "CDS");
            Assert.Equal(cards.Count, cards.Distinct().Count());
        });
    }

    [Fact]
    public void The_forward_lines_take_a_winger_a_centre_and_a_winger_by_the_players_positions()
    {
        var lines = Lines(world.Created().Send(SquadLoad).Body());

        // The rules number the cards by position: centres 1 to 4, left wingers 5 to 8, right wingers
        // 9 to 12, left defense 13 to 15, right defense 16 to 18, goalies 19 and 20.
        var first = Numbers(lines.Single(l => Number(l, "LT") == 0 && Number(l, "LI") == 1), "CDS");
        Assert.Equal([5, 1, 9], first);
        var pair = Numbers(lines.Single(l => Number(l, "LT") == 1 && Number(l, "LI") == 1), "CDS");
        Assert.Equal([13, 16], pair);
        var goalies = Numbers(lines.Single(l => Number(l, "LT") == 8), "CDS");
        Assert.Equal([19, 20], goalies);
    }

    [Fact]
    public void A_catalog_that_lost_every_goalie_still_gives_valid_numbers()
    {
        // The club exists; its goalies are no longer in the catalog: their positions are empty (0,
        // T-120), and nothing is out of range.
        var session = world.Created();
        world.Rewrite(world.Pool.Where(p => p.Position != 5));

        var lines = Lines(session.Send(SquadLoad).Body());

        Assert.Equal([0L, 0], Numbers(lines.Single(l => Number(l, "LT") == 8), "CDS"));
        Assert.All(lines, line =>
        {
            Assert.True(Number(line, "LI") >= 1);
            Assert.All(Numbers(line, "CDS"), id => Assert.InRange(id, 0, 18));
        });
    }

    [Fact]
    public void The_team_info_has_the_user_name_abbreviation_and_the_configured_coins()
    {
        var body = world.Created("""{ "blaze": { "card_house": { "starting_coins": 4321 } } }""")
            .Send(DeckInfo).Body();

        Assert.Equal("Keepers", Text(body, "HNME"));
        Assert.Equal("KEP", Text(body, "HABR"));
        Assert.Equal(7, Number(body, "UID"));
        var general = Assert.IsType<TdfStruct>(Assert.Single(body.Fields, f => f.Tag == "GEN").Value);
        Assert.Equal(4321, Number(general, "CRED"));
    }

    [Fact]
    public void The_gamer_info_has_the_credits_name_and_abbreviation()
    {
        var body = world.Created("""{ "blaze": { "card_house": { "starting_coins": 4321 } } }""")
            .Send(GamerGetInfo).Body();

        Assert.Equal(7, Number(body, "UID"));
        Assert.Equal(4321, Number(body, "CRED"));
        var info = Assert.IsType<TdfStruct>(Assert.Single(body.Fields, f => f.Tag == "INFO").Value);
        Assert.Equal("Keepers", Text(info, "NAME"));
        Assert.Equal("KEP", Text(info, "TMAB"));
    }

    [Fact]
    public void A_second_creation_replaces_the_saved_club()
    {
        var session = world.Created();
        session.Send(CardHouseHandlers.Login, CatalogWorld.Login(1, "Others", "OTH"));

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

    private static List<TdfStruct> Cards(TdfStruct body, string tag) =>
        Assert.IsType<TdfList>(Value(body, tag)).Items.Select(Assert.IsType<TdfStruct>).ToList();

    private static List<TdfStruct> Lines(TdfStruct body) => Cards(body, "LN");

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static List<long> Numbers(TdfStruct message, string tag) =>
        Assert.IsType<TdfList>(Value(message, tag)).Items.Select(i => Assert.IsType<TdfInteger>(i).Value).ToList();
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
