using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server.Tests;

/// <summary>
/// The stock reply and the starter pack cards of T-090 (R-029 sections 2 to 4). Every
/// player here is made up.
/// </summary>
public sealed class StarterPackTests
{
    private const ushort CreatePack = 401;

    [Fact]
    public void The_player_type_stock_list_holds_an_empty_entry_numbered_0()
    {
        var body = Success(Dispatch("{}", null, CardHouseHandlers.GetStockInfo, StockType(3)));

        Assert.Equal(["INTY", "STIF"], Tags(body));
        Assert.Equal(3, Number(body, "INTY"));
        var map = Assert.IsType<TdfMap>(Value(body, "STIF"));
        Assert.Equal((TdfType.Integer, TdfType.List), (map.KeyType, map.ValueType));
        var (key, value) = Assert.Single(map.Entries);
        Assert.Equal(0, Assert.IsType<TdfInteger>(key).Value);
        var list = Assert.IsType<TdfList>(value);
        Assert.Equal(TdfType.Message, list.ElementType);
        Assert.Empty(list.Items);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(7)]
    public void The_other_stock_lists_stay_empty_successes(int type)
    {
        var result = Dispatch("{}", null, CardHouseHandlers.GetStockInfo, StockType(type));

        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal((FrameKind.Reply, 0), (reply.Kind, reply.Body.Length));
    }

    [Fact]
    public void Without_a_player_list_createPack_is_refused()
    {
        var result = Dispatch("""{ "blaze": { "default_reply_error_code": 1 } }""", null, CreatePack);

        Assert.False(result.Handled);
        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(result.Reply).Kind);
    }

    [Fact]
    public void CreatePack_answers_with_the_cards_and_no_round_fields()
    {
        var body = Success(Dispatch("{}", List(), CreatePack));

        // R-029 section 4: nothing else is required, and RUND, NRND, CRRD and NSEL stay out.
        Assert.Equal(["CDAT"], Tags(body));
        var cards = Assert.IsType<TdfList>(Value(body, "CDAT"));
        Assert.Equal(TdfType.Message, cards.ElementType);
        Assert.Equal(10, cards.Items.Count);
    }

    [Fact]
    public void The_cards_are_the_marked_players_numbered_by_their_place_in_the_list()
    {
        var cards = Cards(Dispatch("{}", List(), CreatePack));

        // Every second player of the 20 is marked.
        Assert.Equal(Enumerable.Range(0, 10).Select(i => (long)(2 * i + 1)), cards.Select(c => Number(c, "CID")));
    }

    [Fact]
    public void A_card_holds_every_field_the_game_needs()
    {
        var card = Cards(Dispatch("{}", List(), CreatePack))[1];

        // The third player of the list: R-029 section 3.
        Assert.Equal(3, Number(card, "CID"));
        Assert.Equal(2, Number(card, "SUB"));
        Assert.Equal(2, Number(card, "POSI"));
        Assert.Equal(1003, Number(card, "DBID"));
        Assert.Equal(1003, Number(card, "GMID"));
        Assert.Equal(101003, Number(card, "CAID"));
        Assert.Equal(2003, Number(card, "ARTI"));
        Assert.Equal(33, Number(card, "TMID"));
        Assert.Equal(73, Number(card, "RTNG"));
        var names = Assert.IsType<TdfList>(Value(card, "STRD"));
        Assert.Equal(TdfType.Text, names.ElementType);
        // The last name stands first.
        Assert.Equal(["Madeup3", "Testy3"], names.Items.Select(i => Assert.IsType<TdfText>(i).Value));
        Assert.Equal([13, 23, 33, 43, 53], Numbers(card, "ATTR"));
        Assert.Equal([0, 0, 0, 0, 0], Numbers(card, "TRNG"));
        Assert.Equal(
            ["ARTI", "ATTR", "CAID", "CID", "DBID", "GMID", "GRAD", "POSI", "RTNG", "STRD", "SUB", "TMID", "TRNG"],
            Tags(card).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_card_has_an_id_a_definition_number_and_five_ratings()
    {
        var cards = Cards(Dispatch("{}", List(), CreatePack));

        Assert.All(cards, card =>
        {
            Assert.True(Number(card, "CID") > 0);
            Assert.True(Number(card, "DBID") > 0);
            Assert.InRange(Number(card, "SUB"), 0, 5);
            Assert.Equal(5, Numbers(card, "ATTR").Count);
            Assert.Equal(5, Numbers(card, "TRNG").Count);
        });
    }

    [Theory]
    [InlineData("{}", 1)]
    [InlineData("""{ "blaze": { "card_house": { "card_grade": 3 } } }""", 3)]
    public void The_card_grade_comes_from_the_settings(string settings, int grade) =>
        Assert.All(
            Cards(Dispatch(settings, List(), CreatePack)),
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

    // 20 made-up players; every second one is in the pack. Positions repeat 0 to 5.
    private static PlayerList List() => new(Enumerable.Range(1, 20).Select(i => new PlayerEntry(
        FirstName: $"Testy{i}",
        LastName: $"Madeup{i}",
        Position: (i - 1) % 6,
        GameId: 1000 + i,
        ArtId: 2000 + i,
        TeamId: 30 + i,
        Overall: 70 + i,
        Ratings: [10 + i, 20 + i, 30 + i, 40 + i, 50 + i],
        InPack: i % 2 == 1)).ToList());

    private static TdfStruct StockType(int type) => new([new TdfField("INTY", new TdfInteger(type))]);

    private static Dispatched Dispatch(string settings, PlayerList? players, ushort command, TdfStruct? body = null)
    {
        var config = HutConfig.Parse(settings, Path.GetTempPath()).Blaze;
        var request = new Frame(CardHouseHandlers.Component, command, 9, FrameKind.Request)
        {
            Body = body is null ? ReadOnlyMemory<byte>.Empty : TdfEncoder.Encode(body),
        };
        return new Dispatcher(config, CardHouseHandlers.Create(config, players)).Dispatch(request);
    }

    // Decoded from the reply's bytes, as the game would read them.
    private static TdfStruct Success(Dispatched result)
    {
        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.Reply, reply.Kind);
        return TdfDecoder.Decode(reply.Body.Span);
    }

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
