using Hut.Blaze;
using Hut.Core.Config;
using Hut.Tests.Shared;

namespace Hut.Server.Tests;

/// <summary>
/// The detailed ratings (ATRT) and the player type (STYL) on every player card the server sends, and the
/// reply to ContentReporter 2089/2 that opens the My Team tile (T-133, R-041 sections 2 and 5). Every
/// reply that carries cards is checked: the squad (707), the collection and substitute search (802), an
/// opponent's squad (707 with TYPE 1), the starter pack and an opened pack (401) and the item inbox
/// (414). Every player here is made up; the order of the places is R-041's own table, written out again
/// here so that the tests do not read it from the code they check.
/// </summary>
public sealed class DetailedCardTests : IDisposable
{
    private const ushort SquadLoad = 707;
    private const ushort Search = 802;
    private const ushort Pack = 401;
    private const ushort Buy = 412;
    private const ushort Inbox = 414;
    private const ushort UserState = 4001;

    // R-041 section 2: the 27 places of a skater and the 23 of a goalie, as catalog attribute names.
    private static readonly string[] Skater =
    [
        "acceleration", "aggression", "agility", "balance", "bodychecking",
        "defawareness", "deking", "discipline", "durability", "endurance",
        "faceoffs", "fighting", "fightingskill", "handeye", "offawareness",
        "passing", "poise", "potential", "puckcontrol", "shotblocking",
        "slapaccuracy", "slapshotpower", "speed", "stickchecking", "strength", "wristaccuracy", "wristshotpower",
    ];

    private static readonly string[] Goalie =
    [
        "5hole", "aggression", "agility", "breakaway", "consistency",
        "durability", "endurance", "fighting", "gsh", "gsl",
        "paddledown", "passing", "poise", "pokecheck", "positioning",
        "potential", "puckplayfrequency", "reboundcontrol", "shotrecover", "speed",
        "ssh", "ssl", "vision",
    ];

    private static readonly long User = HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Login.BlazeId;

    // Overalls from 70 to 94, so that every band of the shipped packs has players.
    private readonly CatalogWorld world = new(
        MadeUpCatalog.Pool(40, detailed: true).Select((p, i) => p with { Overall = 70 + (i * 7 % 25) }).ToList());

    public void Dispose() => world.Dispose();

    [Fact]
    public void The_my_team_tile_is_answered_with_one_restriction_entry_of_zeros()
    {
        var config = HutConfig.Parse("{}", Path.GetTempPath()).Blaze;

        var answer = new Dispatcher(config, ContentReporterHandlers.Create())
            .Dispatch(new Frame(2089, 2, 9, FrameKind.Request) { Body = TdfEncoder.Encode(new TdfStruct([Field("MODE", 1)])) });

        var body = answer.Body();
        Assert.Equal(["RSTR"], body.Fields.Select(f => f.Tag));
        var entries = Assert.IsType<TdfList>(Value(body, "RSTR"));
        Assert.Equal(TdfType.Message, entries.ElementType);
        var entry = Assert.IsType<TdfStruct>(Assert.Single(entries.Items));
        Assert.Equal(["LOCK", "RCNT", "REST", "TYPE"], entry.Fields.Select(f => f.Tag).Order(StringComparer.Ordinal));
        Assert.All(entry.Fields, f => Assert.Equal(0, Assert.IsType<TdfInteger>(f.Value).Value));
    }

    [Fact]
    public void Only_the_restrictions_request_of_the_content_reporter_is_handled() =>
        Assert.Equal([((ushort)2089, (ushort)2)], ContentReporterHandlers.Create().Keys);

    [Fact]
    public void The_starter_pack_cards_carry_the_ratings_and_the_type()
    {
        var session = world.Created();

        AssertDetailed(Cards(session.Send(Pack).Body(), "CDAT"), 1);
    }

    [Fact]
    public void The_squad_cards_carry_the_ratings_and_the_type()
    {
        var cards = Cards(world.Created().Send(SquadLoad).Body(), "PLRS");

        Assert.Equal(20, cards.Count);
        AssertDetailed(cards, 1);
    }

    [Fact]
    public void The_collection_and_substitute_search_cards_carry_the_ratings_and_the_type()
    {
        var session = world.Created();
        var request = new TdfStruct(
        [
            Field("CAT", 1), Field("DBID", -1), Field("NUMR", 50), Field("POS", -1),
            Field("RGMN", -1), Field("RGMX", -1), Field("STRT", 0), Field("TEAM", -1), Field("UID", User),
        ]);
        var plain = Cards(session.Send(Search, request).Body(), "SRES");
        // The substitute search of the lineup screen asks for forwards, -2 (T-121).
        var forwards = Cards(
            session.Send(
                Search,
                new TdfStruct([.. request.Fields.Where(f => f.Tag != "POS"), Field("POS", -2)])).Body(),
            "SRES");

        Assert.NotEmpty(plain);
        Assert.NotEmpty(forwards);
        AssertDetailed(plain, 1);
        AssertDetailed(forwards, 1);
    }

    [Fact]
    public void An_opponent_squad_carries_the_ratings_and_the_type()
    {
        var session = world.Created();
        var listed = Messages(session.Send(UserState, new TdfStruct([Field("REFR", 1), Field("UID", User)])).Body(), "MYBT");

        Assert.NotEmpty(listed);
        foreach (var opponent in listed)
        {
            var squad = session.Send(
                SquadLoad,
                new TdfStruct(
                [
                    Field("SQID", Number(opponent, "POOL")), Field("SSON", 0), Field("TYPE", 1),
                    Field("UID", Number(opponent, "OPPO")),
                ])).Body();
            var cards = Cards(squad, "PLRS");
            Assert.Equal(20, cards.Count);
            AssertDetailed(cards, 1);
        }
    }

    [Fact]
    public void An_opened_pack_and_the_item_inbox_carry_the_ratings_and_the_type()
    {
        var session = world.Created();
        var ticket = Number(
            session.Send(Buy, new TdfStruct(
            [
                Field("AMOU", 0), Field("CURC", 1), Field("DID", 0), Field("PID", 12), Field("TRID", 0), Field("UID", User),
                new TdfField("SSSC", new TdfText("")),
            ])).Body(),
            "ENT");

        var opened = Cards(
            session.Send(
                Pack,
                new TdfStruct(
                [
                    Field("CLNT", 0), Field("DCID", 0), Field("ENT", ticket), Field("FVTM", -1), Field("PTYP", 12),
                    Field("UID", User),
                ])).Body(),
            "CDAT");
        var inbox = Cards(
            session.Send(
                Inbox,
                new TdfStruct([Field("DECK", 6), Field("EXFR", 0), Field("PAGE", 0), Field("UID", User)])).Body(),
            "CDAT");

        Assert.Equal(5, opened.Count);
        Assert.Equal(5, inbox.Count);
        AssertDetailed(opened, 1);
        AssertDetailed(inbox, 1);
    }

    [Fact]
    public void The_player_type_is_the_same_on_every_card_and_comes_from_the_settings()
    {
        var session = world.Created("""{ "blaze": { "card_house": { "player_type": 7 } } }""");

        AssertDetailed(Cards(session.Send(SquadLoad).Body(), "PLRS"), 7);
        AssertDetailed(Cards(session.Send(Pack).Body(), "CDAT"), 7);
    }

    [Fact]
    public void A_place_the_catalog_has_no_value_for_is_sent_as_zero_and_the_list_keeps_its_length()
    {
        // Only the five rules attributes: no detailed rating at all.
        using var plain = new CatalogWorld(MadeUpCatalog.Pool(40));

        var cards = Cards(plain.Created().Send(SquadLoad).Body(), "PLRS");

        Assert.NotEmpty(cards);
        Assert.All(cards, card =>
        {
            var atrt = Numbers(card, "ATRT");
            Assert.Equal(Number(card, "SUB") == 5 ? 23 : 27, atrt.Count);
            Assert.All(atrt, n => Assert.Equal(0, n));
        });
    }

    [Fact]
    public void A_single_missing_place_is_zero_and_the_others_keep_their_places()
    {
        var pool = world.Pool.Select(p => p.Position == 5 || !p.Attributes.ContainsKey("c_balance")
            ? p
            : p with { Attributes = p.Attributes.Where(a => a.Key != "c_balance").ToDictionary() }).ToList();
        world.Rewrite(pool);

        var cards = Cards(world.Created().Send(SquadLoad).Body(), "PLRS").Where(c => Number(c, "SUB") != 5).ToList();

        Assert.NotEmpty(cards);
        Assert.All(cards, card =>
        {
            var atrt = Numbers(card, "ATRT");
            var player = pool.Single(p => p.GameId == Number(card, "GMID"));
            Assert.Equal(0, atrt[3]);
            Assert.Equal((long)player.Attributes["c_bodychecking"], atrt[4]);
        });
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(256)]
    public void A_player_type_that_does_not_fit_is_refused(int type) =>
        Assert.Throws<ConfigException>(() => HutConfig.Parse(
            $$"""{ "blaze": { "card_house": { "player_type": {{type}} } } }""", Path.GetTempPath()));

    [Fact]
    public void The_project_file_holds_the_player_type_one_with_a_comment_that_names_the_owner_s_decision()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");
        var lines = File.ReadAllLines(path).Select(l => l.Trim()).ToList();
        var at = lines.FindIndex(l => l.StartsWith("\"player_type\"", StringComparison.Ordinal));
        Assert.True(at > 0, "player_type is not in the file.");
        var comment = lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal)).ToList();

        Assert.Contains(comment, l => l.Contains("laceholder", StringComparison.Ordinal));
        Assert.Contains(comment, l => l.Contains("2026-12-05", StringComparison.Ordinal));
        Assert.Equal(1, HutConfig.Load(path).Blaze.CardHousePlayerType);
    }

    // Every card has STYL and an ATRT of the length of its kind, with the catalog's value in each place.
    private void AssertDetailed(List<TdfStruct> cards, long type)
    {
        Assert.NotEmpty(cards);
        var byGameId = world.Pool.ToDictionary(p => (long)p.GameId);
        Assert.All(cards, card =>
        {
            var player = byGameId[Number(card, "GMID")];
            var places = Number(card, "SUB") == 5 ? Goalie : Skater;
            Assert.Equal(places.Length, Numbers(card, "ATRT").Count);
            Assert.Equal(places.Select(p => (long)player.Attributes["c_" + p]), Numbers(card, "ATRT"));
            Assert.Equal(type, Number(card, "STYL"));
        });
        // A skater has 27 and a goalie 23 (R-041), and the made-up values differ from place to place.
        Assert.All(
            cards.Where(c => Number(c, "SUB") == 5), c => Assert.Equal(23, Numbers(c, "ATRT").Count));
        Assert.All(
            cards.Where(c => Number(c, "SUB") != 5), c => Assert.Equal(27, Numbers(c, "ATRT").Count));
    }

    private static List<TdfStruct> Cards(TdfStruct body, string tag) => Messages(body, tag);

    private static TdfField Field(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfValue Value(TdfStruct message, string tag) => Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static List<long> Numbers(TdfStruct message, string tag) =>
        Assert.IsType<TdfList>(Value(message, tag)).Items.Select(i => Assert.IsType<TdfInteger>(i).Value).ToList();

    private static List<TdfStruct> Messages(TdfStruct message, string tag) =>
        Assert.IsType<TdfList>(Value(message, tag)).Items.Select(i => Assert.IsType<TdfStruct>(i)).ToList();
}
