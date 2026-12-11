using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server.Tests;

/// <summary>
/// The stock reply and the starter pack cards (T-090, R-029 sections 2 to 4), with the cards
/// chosen from a made-up catalog.db by the starter squad rules (T-100). Every player here is made up.
/// </summary>
public sealed class StarterPackTests : IDisposable
{
    private const ushort CreatePack = 401;

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Fact]
    public void The_player_type_stock_list_holds_one_entry_numbered_0_with_our_card_types()
    {
        var body = Success(world.Start().Send(CardHouseHandlers.GetStockInfo, StockType(3)));

        Assert.Equal(["INTY", "STIF"], Tags(body));
        Assert.Equal(3, Number(body, "INTY"));
        var map = Assert.IsType<TdfMap>(Value(body, "STIF"));
        Assert.Equal((TdfType.Integer, TdfType.List), (map.KeyType, map.ValueType));
        var (key, value) = Assert.Single(map.Entries);
        Assert.Equal(0, Assert.IsType<TdfInteger>(key).Value);
        var list = Assert.IsType<TdfList>(value);
        Assert.Equal(TdfType.Message, list.ElementType);
        var types = Hut.Core.Packs.PackConfig.Default.CardTypes;
        Assert.True(types.Count >= 10);
        var entries = list.Items.Cast<TdfStruct>().ToList();
        Assert.Equal(types.Select(t => (long)t.Id), entries.Select(e => Number(e, "ID")));
        Assert.Equal(types.Select(t => t.Name), entries.Select(e => Assert.IsType<TdfText>(Value(e, "NAM1")).Value));
        Assert.All(entries, e => Assert.Equal(["ID", "NAM1"], Tags(e)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(7)]
    public void The_other_stock_lists_stay_empty_successes(int type)
    {
        var result = world.Start().Send(CardHouseHandlers.GetStockInfo, StockType(type));

        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal((FrameKind.Reply, 0), (reply.Kind, reply.Body.Length));
    }

    [Fact]
    public void Without_a_saved_club_createPack_is_refused()
    {
        var result = world.Start("""{ "blaze": { "default_reply_error_code": 1 } }""").Send(CreatePack);

        Assert.False(result.Handled);
        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(result.Reply).Kind);
    }

    [Fact]
    public void CreatePack_answers_with_the_cards_and_no_round_fields()
    {
        var body = Success(world.Created().Send(CreatePack));

        // R-029 section 4: nothing else is required, and RUND, NRND, CRRD and NSEL stay out.
        Assert.Equal(["CDAT"], Tags(body));
        var cards = Assert.IsType<TdfList>(Value(body, "CDAT"));
        Assert.Equal(TdfType.Message, cards.ElementType);
        Assert.Equal(10, cards.Items.Count);
    }

    [Fact]
    public void The_cards_are_the_pack_players_of_the_rules_numbered_by_their_place_in_the_squad()
    {
        var cards = Cards(world.Created().Send(CreatePack));

        var expected = world.Expected.Cards
            .Select((card, at) => (card, id: at + 1L))
            .Where(c => c.card.InPack)
            .ToList();
        Assert.Equal(expected.Select(c => c.id), cards.Select(c => Number(c, "CID")));
        Assert.Equal(expected.Select(c => (long)c.card.Player.GameId), cards.Select(c => Number(c, "DBID")));
    }

    [Fact]
    public void A_card_holds_every_field_the_game_needs_from_the_catalog_and_the_rules()
    {
        var cards = Cards(world.Created().Send(CreatePack));
        var (expectedCard, id) = world.Expected.Cards
            .Select((card, at) => (card, id: at + 1L))
            .Where(c => c.card.InPack)
            .ElementAt(2);
        var player = expectedCard.Player;
        var card = cards[2];

        Assert.Equal(id, Number(card, "CID"));
        Assert.Equal(player.Position, Number(card, "SUB"));
        Assert.Equal(player.Position, Number(card, "POSI"));
        Assert.Equal(player.GameId, Number(card, "DBID"));
        Assert.Equal(player.GameId, Number(card, "GMID"));
        Assert.Equal(100000 + player.GameId, Number(card, "CAID"));
        Assert.Equal(player.ArtId, Number(card, "ARTI"));
        Assert.Equal(player.Team, Number(card, "TMID"));
        Assert.Equal(player.Overall!.Value, Number(card, "RTNG"));
        var names = Assert.IsType<TdfList>(Value(card, "STRD"));
        Assert.Equal(TdfType.Text, names.ElementType);
        // The first name stands first: the Strategies list reads entry 0 as the first name (T-134).
        Assert.Equal([player.FirstName, player.LastName], names.Items.Select(i => Assert.IsType<TdfText>(i).Value));
        Assert.Equal(expectedCard.Ratings.Select(r => (long)r), Numbers(card, "ATTR"));
        Assert.Equal(new long[] { 0, 0, 0, 0, 0 }, Numbers(card, "TRNG"));
        Assert.Equal(
            ["ARTI", "ATRT", "ATTR", "CAID", "CID", "DBID", "GMID", "GRAD", "JERO", "JERS", "PCTY", "POSI", "PRIC", "RTNG", "STAT", "STRD", "STYL", "SUB", "TMID", "TRNG"],
            Tags(card).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_five_ratings_are_the_rules_attributes_for_a_skater_and_a_goalie()
    {
        var cards = Cards(world.Created().Send(401));
        var byGameId = world.Pool.ToDictionary(p => p.GameId);

        // The pack holds one goalie: skating, shooting, hands, checking, defense from its own attributes.
        var goalie = Assert.Single(cards, c => Number(c, "SUB") == 5);
        var attributes = byGameId[(int)Number(goalie, "DBID")].Attributes;
        Assert.Equal(
            new[] { "skill_athletics", "skill_control", "skill_control", "skill_athletics", "skill_reflex" }
                .Select(name => (long)attributes[name]),
            Numbers(goalie, "ATTR"));
        var skater = cards.First(c => Number(c, "SUB") != 5);
        var own = byGameId[(int)Number(skater, "DBID")].Attributes;
        Assert.Equal(
            new[] { "skill_skate", "skill_shoot", "skill_puck", "skill_physical", "skill_defense" }
                .Select(name => (long)own[name]),
            Numbers(skater, "ATTR"));
    }

    [Fact]
    public void Every_card_has_an_id_a_definition_number_and_five_ratings()
    {
        var cards = Cards(world.Created().Send(CreatePack));

        Assert.All(cards, card =>
        {
            Assert.True(Number(card, "CID") > 0);
            Assert.True(Number(card, "DBID") > 0);
            Assert.InRange(Number(card, "SUB"), 0, 5);
            Assert.Equal(5, Numbers(card, "ATTR").Count);
            Assert.Equal(5, Numbers(card, "TRNG").Count);
        });
    }

    [Fact]
    public void A_team_that_is_not_in_the_catalog_s_team_table_is_sent_as_the_free_agent_number()
    {
        // Only the teams 0 to 15 exist: players of 16 to 31 have a team number the roster does not know.
        using var half = new CatalogWorld(teams: Enumerable.Range(0, 16));

        var cards = Cards(half.Created().Send(CreatePack));
        var team = half.Pool.ToDictionary(p => p.GameId, p => p.Team);

        Assert.All(cards, card =>
        {
            var own = team[(int)Number(card, "DBID")];
            Assert.Equal(own < 16 ? own : 777, Number(card, "TMID"));
        });
        Assert.Contains(cards, card => Number(card, "TMID") == 777);
    }

    [Fact]
    public void The_squad_logo_is_a_team_of_the_roster_even_when_the_first_card_has_none()
    {
        using var half = new CatalogWorld(teams: Enumerable.Range(0, 16));
        var squad = half.Created().Send(CardHouseHandlers.SquadLoad).Body();

        Assert.InRange(Number(squad, "LOGO"), 0, 15);
    }

    [Theory]
    [InlineData("{}", 1)]
    [InlineData("""{ "blaze": { "card_house": { "card_grade": 3 } } }""", 3)]
    public void The_card_grade_comes_from_the_settings(string settings, int grade) =>
        Assert.All(
            Cards(world.Created(settings).Send(CreatePack)),
            card => Assert.Equal(grade, Number(card, "GRAD")));

    [Theory]
    [InlineData(-1)]
    [InlineData(256)]
    public void A_card_grade_that_does_not_fit_the_field_is_refused(int grade) =>
        Assert.Throws<ConfigException>(() => HutConfig.Parse(
            $$"""{ "blaze": { "card_house": { "card_grade": {{grade}} } } }""", Path.GetTempPath()));

    [Fact]
    public void The_project_file_holds_the_card_grade_with_a_comment_that_calls_it_a_placeholder()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");
        var lines = File.ReadAllLines(path).Select(l => l.Trim()).ToList();
        var at = lines.FindIndex(l => l.StartsWith("\"card_grade\"", StringComparison.Ordinal));
        Assert.True(at > 0, "card_grade is not in the file.");
        var comment = lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal));

        Assert.Contains(comment, l => l.Contains("laceholder", StringComparison.Ordinal));
        Assert.Equal(1, HutConfig.Load(path).Blaze.CardHouseCardGrade);
    }

    private static TdfStruct StockType(int type) => new([new TdfField("INTY", new TdfInteger(type))]);

    // Decoded from the reply's bytes, as the game would read them.
    private static TdfStruct Success(Dispatched result) => result.Body();

    private static List<TdfStruct> Cards(Dispatched result) =>
        Assert.IsType<TdfList>(Value(Success(result), "CDAT")).Items.Select(Assert.IsType<TdfStruct>).ToList();

    private static IEnumerable<string> Tags(TdfStruct message) => message.Fields.Select(f => f.Tag);

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static List<long> Numbers(TdfStruct message, string tag)
    {
        var list = Assert.IsType<TdfList>(Value(message, tag));
        Assert.Equal(TdfType.Integer, list.ElementType);
        return list.Items.Select(i => Assert.IsType<TdfInteger>(i).Value).ToList();
    }
}
