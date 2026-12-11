using Hut.Blaze;
using Hut.Core.Config;
using Hut.Data;
using Hut.Tests.Shared;

namespace Hut.Server.Tests;

/// <summary>
/// The store of the game (T-126, R-038): its pack list (808) and consumables list (2067/17), buying
/// with coins (412), opening a bought pack (401), the unopened packs (413), the counts of the team
/// info (301), and the one card move that leaves the opening screen (307 to the collection). The
/// requests' fields are those the game sent in the runs of R-038. Every player is made up.
/// </summary>
public sealed class StoreTests : IDisposable
{
    private const ushort Buy = 412;
    private const ushort Open = 401;
    private const ushort Unopened = 413;
    private const ushort PackTypes = 808;
    private const ushort Move = 307;
    private const ushort DeckInfo = 301;
    private const int Collection = 7;
    private const int NotEnoughCoins = 329828;

    private static readonly long User = HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Login.BlazeId;

    private static readonly string[] EntryTags =
    [
        "ANIM", "ARTS", "AVL", "BOND", "CCST", "DCEX", "DIME", "DSCR", "END", "ENT", "FOLD", "GQTY", "ID", "LEVL",
        "NAME", "NCRD", "NHLP", "NMRR", "NMTL", "NRND", "NSEL", "ODDS", "ODTM", "PREC", "RWD", "STRT", "STTE",
        "UOPD", "USQR", "USQU",
    ];

    // Overalls from 70 to 94, so that every band of the shipped packs has players.
    private readonly CatalogWorld world = new(
        MadeUpCatalog.Pool(30).Select((p, i) => p with { Overall = 70 + (i * 7 % 25) }).ToList());

    public void Dispose() => world.Dispose();

    private SavedClub Club => world.Store.Load()!;

    [Fact]
    public void The_store_lists_the_configured_packs_with_coin_prices_only()
    {
        var body = Success(world.Created().Send(PackTypes, Request(("GPID", 0), ("LANG", 0), ("ST", 0))));

        Assert.Equal(["CRED", "PREC", "PTPS", "SVTM", "TOTL"], Tags(body));
        Assert.Equal((Club.Coins, 0L, 0L), (Number(body, "CRED"), Number(body, "PREC"), Number(body, "TOTL")));
        var entries = Items(body, "PTPS");
        Assert.Equal([11L, 12, 13, 21, 22, 23, 24], entries.Select(e => Number(e, "ID")));
        Assert.Equal([750L, 2000, 7500, 4000, 3500, 2500, 9000], entries.Select(e => Number(e, "CCST")));
        Assert.Equal([3L, 5, 5, 5, 4, 2, 1], entries.Select(e => Number(e, "NMTL")));
        Assert.Equal([1L, 1, 2, 2, 2, 2, 2], entries.Select(e => Number(e, "FOLD")));
        Assert.Equal("Basic Pack", Words(entries[0], "NAME"));
        Assert.Equal("3 players", Words(entries[0], "DSCR"));
        Assert.Equal("card_pack_0_0", Words(entries[0], "ARTS"));
        Assert.All(entries, e =>
        {
            Assert.Equal(EntryTags, Tags(e));
            // No money (a console store product), no points, and no limit of time or number.
            Assert.Equal((0L, 0L, 0L), (Number(e, "DIME"), Number(e, "PREC"), Number(e, "ENT")));
            Assert.Equal((0L, 0L), (Number(e, "STRT"), Number(e, "END")));
            Assert.Equal((-1L, -1L, -1L), (Number(e, "GQTY"), Number(e, "USQU"), Number(e, "USQR")));
            Assert.Equal(1, Number(e, "AVL"));
            // 3 is the list of unopened packs and 4 that of the points packs (R-038 section 3).
            Assert.InRange(Number(e, "FOLD"), 1, 2);
        });
    }

    [Fact]
    public void The_consumables_list_is_empty_and_the_store_is_not_gated()
    {
        var dispatcher = new Dispatcher(HutConfig.Parse("{}", Path.GetTempPath()).Blaze, CommerceHandlers.Create());

        var answer = dispatcher.Dispatch(new Frame(2067, 17, 3, FrameKind.Request));

        var body = Success(answer);
        Assert.Equal(["CONS", "GATE"], Tags(body));
        Assert.Empty(Items(body, "CONS"));
        Assert.Equal(0, Number(body, "GATE"));
        // The other requests of that component stay unanswered (R-038 section 5).
        Assert.Equal([(2067, 17)], CommerceHandlers.Create().Keys.Select(k => ((int)k.Component, (int)k.Command)));
    }

    [Fact]
    public void A_purchase_takes_the_coins_and_answers_with_the_ticket_of_the_stored_pack()
    {
        var session = world.Created();
        var before = Club.Coins;

        var body = Success(session.Send(Buy, Purchase(11)));

        Assert.Equal(["CRED", "ENT", "NUPK", "PID", "PKQT", "PREC", "SRVT"], Tags(body));
        var pack = Assert.Single(Club.UnopenedPacks);
        Assert.Equal(
            (before - 750, pack.Ticket, 1L, 11L, -1L, 0L),
            (Number(body, "CRED"), Number(body, "ENT"), Number(body, "NUPK"), Number(body, "PID"),
                Number(body, "PKQT"), Number(body, "PREC")));
        Assert.Equal((before - 750, 3, 20), (Club.Coins, pack.Cards.Count, Club.Cards.Count));
    }

    [Theory]
    [InlineData("CURC", 0)]
    [InlineData("CURC", 2)]
    [InlineData("DID", 5)]
    [InlineData("PID", 99)]
    [InlineData("UID", 12345)]
    public void A_purchase_that_is_not_for_coins_or_names_no_pack_is_refused_and_changes_nothing(string tag, long value)
    {
        var session = world.Created();
        var before = Snapshot();

        var answer = session.Send(Buy, Purchase(11, (tag, value)));

        Assert.Equal(1, Error(answer));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void A_purchase_that_names_no_currency_is_refused()
    {
        var session = world.Created();
        var before = Snapshot();

        var answer = session.Send(Buy, new TdfStruct(Purchase(11).Fields.Where(f => f.Tag != "CURC").ToList()));

        Assert.Equal(1, Error(answer));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Too_few_coins_gives_the_insufficient_coins_error_and_changes_nothing()
    {
        var session = world.Created("""{ "blaze": { "card_house": { "starting_coins": 749 } } }""");
        var before = Snapshot();

        var answer = session.Send(Buy, Purchase(11));

        Assert.Equal(NotEnoughCoins, Error(answer));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Opening_a_bought_pack_gives_the_cards_stored_at_the_purchase_with_their_quick_sell_values()
    {
        var session = world.Created();
        var ticket = Number(Success(session.Send(Buy, Purchase(12))), "ENT");
        var stored = Assert.Single(Club.UnopenedPacks).Cards;
        var coins = Club.Coins;

        var body = Success(session.Send(Open, Opening(ticket, 12)));

        Assert.Equal(["CDAT", "CRED", "ENT", "NUM", "NUPK", "PKQT", "SRVT"], Tags(body));
        Assert.Equal(
            (coins, ticket, 5L, 0L, -1L),
            (Number(body, "CRED"), Number(body, "ENT"), Number(body, "NUM"), Number(body, "NUPK"), Number(body, "PKQT")));
        var cards = Items(body, "CDAT");
        Assert.Equal(
            stored.Select(c => (c.Id, (long)c.CatalogId)), cards.Select(c => (Number(c, "CID"), Number(c, "DBID"))));
        var config = HutConfig.Parse("{}", Path.GetTempPath()).Packs;
        Assert.All(cards, c =>
        {
            Assert.Equal(config.QuickSellValue((int)Number(c, "RTNG")), Number(c, "PRIC"));
            Assert.Equal(5, Assert.IsType<TdfList>(Value(c, "STAT")).Items.Count);
            Assert.Equal(c.Fields.Select(f => f.Tag).Order(StringComparer.Ordinal).Count(), c.Fields.Count);
        });
        Assert.Equal(stored.Select(c => c.Id), Club.Inbox.Select(c => c.Id));
        Assert.Equal(coins, Club.Coins);
    }

    [Fact]
    public void A_special_pack_gives_cards_of_its_type_that_the_game_gets_as_PCTY_and_the_club_keeps()
    {
        var session = world.Created();
        var ticket = Number(Success(session.Send(Buy, Purchase(23))), "ENT");
        Assert.All(Assert.Single(Club.UnopenedPacks).Cards, c => Assert.Equal(5, c.Type));

        var body = Success(session.Send(Open, Opening(ticket, 23)));

        var cards = Items(body, "CDAT");
        Assert.Equal(2, cards.Count);
        Assert.All(cards, c =>
        {
            Assert.Equal(5, Number(c, "PCTY"));
            Assert.InRange(Number(c, "RTNG"), 60, 84);
        });
        Assert.All(Club.Inbox, c => Assert.Equal(5, c.CardType));
        Assert.All(Club.Cards.Where(c => c.Pile == CardPile.Collection), c => Assert.Equal(0, c.CardType));
    }

    [Fact]
    public void A_pack_with_one_card_of_a_type_and_others_of_none_marks_only_that_card()
    {
        var session = world.Created();
        var ticket = Number(Success(session.Send(Buy, Purchase(22))), "ENT");

        var cards = Items(Success(session.Send(Open, Opening(ticket, 22))), "CDAT");

        Assert.Equal([0L, 0, 0, 2], cards.Select(c => Number(c, "PCTY")));
        Assert.InRange(Number(cards[3], "RTNG"), 78, 99);
    }

    [Fact]
    public void An_opened_or_unknown_ticket_is_refused_and_changes_nothing()
    {
        var session = world.Created();
        var ticket = Number(Success(session.Send(Buy, Purchase(11))), "ENT");
        Success(session.Send(Open, Opening(ticket, 11)));
        var before = Snapshot();

        Assert.Equal(1, Error(session.Send(Open, Opening(ticket, 11))));
        Assert.Equal(1, Error(session.Send(Open, Opening(ticket + 100, 11))));
        Assert.Equal(1, Error(session.Send(Open, Opening(-1, 11))));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Opening_for_another_user_is_refused()
    {
        var session = world.Created();
        var ticket = Number(Success(session.Send(Buy, Purchase(11))), "ENT");
        var before = Snapshot();

        var answer = session.Send(Open, Opening(ticket, 11, ("UID", User + 1)));

        Assert.Equal(1, Error(answer));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void With_opening_switched_off_the_pack_stays_unopened_and_opens_after_a_restart()
    {
        var off = world.Created("""{ "blaze": { "card_house": { "store": { "open_packs": false } } } }""");
        var ticket = Number(Success(off.Send(Buy, Purchase(11))), "ENT");
        var stored = Assert.Single(Club.UnopenedPacks).Cards;

        Assert.Equal(1, Error(off.Send(Open, Opening(ticket, 11))));
        Assert.Equal(20, Club.Cards.Count);

        var restarted = world.Start(store: ClubStore.Open(world.ClubPath));
        var listed = Assert.Single(Items(Success(restarted.Send(Unopened, Page(0))), "UNOP"));
        Assert.Equal(ticket, Number(listed, "ENT"));
        var cards = Items(Success(restarted.Send(Open, Opening(ticket, 11))), "CDAT");
        Assert.Equal(stored.Select(c => c.Id), cards.Select(c => Number(c, "CID")));
        Assert.Equal(1, Error(restarted.Send(Open, Opening(ticket, 11))));
    }

    [Fact]
    public void A_pack_whose_players_the_catalog_no_longer_holds_stays_unopened()
    {
        var session = world.Created();
        var ticket = Number(Success(session.Send(Buy, Purchase(11))), "ENT");
        var gone = Assert.Single(Club.UnopenedPacks).Cards[1].CatalogId;
        world.Rewrite(world.Pool.Where(p => p.GameId != gone).ToList());

        Assert.Equal(1, Error(session.Send(Open, Opening(ticket, 11))));
        Assert.Single(Club.UnopenedPacks);
    }

    [Fact]
    public void The_starter_pack_request_still_gets_the_starter_cards()
    {
        var session = world.Created();
        Success(session.Send(Buy, Purchase(11)));

        var body = Success(session.Send(Open, Request(("CLNT", 0), ("ENT", 0), ("PTYP", 1001), ("FVTM", 29))));

        Assert.Equal(["CDAT"], Tags(body));
        Assert.Equal(10, Items(body, "CDAT").Count);
        Assert.Single(Club.UnopenedPacks);
    }

    [Fact]
    public void The_unopened_packs_follow_the_club()
    {
        var session = world.Created();
        var empty = Success(session.Send(Unopened, Page(0)));
        Assert.Equal(["CPGE", "PAGE", "TOTL", "UNOP"], Tags(empty));
        Assert.Equal((0L, 0L), (Number(empty, "TOTL"), (long)Items(empty, "UNOP").Count));

        var first = Number(Success(session.Send(Buy, Purchase(11))), "ENT");
        var second = Number(Success(session.Send(Buy, Purchase(12))), "ENT");

        var body = Success(session.Send(Unopened, Page(0)));
        Assert.Equal((0L, 20L, 2L), (Number(body, "CPGE"), Number(body, "PAGE"), Number(body, "TOTL")));
        var packs = Items(body, "UNOP");
        Assert.Equal([first, second], packs.Select(p => Number(p, "ENT")));
        Assert.Equal([11L, 12], packs.Select(p => Number(p, "ID")));
        Assert.Equal([3L, 5], packs.Select(p => Number(p, "NMTL")));
        Assert.All(packs, p =>
        {
            Assert.Equal(EntryTags, Tags(p));
            Assert.Equal((3L, 0L, 0L), (Number(p, "FOLD"), Number(p, "DIME"), Number(p, "PREC")));
        });
        var later = Success(session.Send(Unopened, Page(1)));
        Assert.Equal((1L, 2L, 0L), (Number(later, "CPGE"), Number(later, "TOTL"), (long)Items(later, "UNOP").Count));

        Success(session.Send(Open, Opening(first, 11)));
        Assert.Equal(second, Number(Assert.Single(Items(Success(session.Send(Unopened, Page(0))), "UNOP")), "ENT"));
        Assert.Equal(1, Number(Success(session.Send(PackTypes, Request())), "TOTL"));
    }

    [Fact]
    public void A_bought_pack_whose_definition_is_gone_is_still_listed_and_opens()
    {
        var ticket = Number(Success(world.Created().Send(Buy, Purchase(13, ("PID", 11)))), "ENT");
        var other = world.Start(
            """
            { "packs": { "definitions": [ { "id": 50, "name": "Other", "description": "Other", "art": "card_pack_0_0",
              "section": "essentials", "price": 5, "cards": [ { "count": 1, "odds": { "bronze": 1 } } ] } ] } }
            """);

        var listed = Assert.Single(Items(Success(other.Send(Unopened, Page(0))), "UNOP"));

        Assert.Equal((ticket, 11L, 3L, 0L), (Number(listed, "ENT"), Number(listed, "ID"), Number(listed, "NMTL"), Number(listed, "CCST")));
        Assert.Equal(3, Items(Success(other.Send(Open, Opening(ticket, 11))), "CDAT").Count);
    }

    [Fact]
    public void The_team_info_counts_the_unopened_packs_and_the_inbox()
    {
        var session = world.Created();
        (long, long) Counts()
        {
            var body = Success(session.Send(DeckInfo));
            Assert.Equal(["DRTR", "GEN", "HABR", "HNME", "NMUA", "NUPK", "UID"], Tags(body));
            return (Number(body, "NUPK"), Number(body, "NMUA"));
        }

        Assert.Equal((0L, 0L), Counts());
        var ticket = Number(Success(session.Send(Buy, Purchase(11))), "ENT");
        Success(session.Send(Buy, Purchase(11)));
        Assert.Equal((2L, 0L), Counts());
        var cards = Items(Success(session.Send(Open, Opening(ticket, 11))), "CDAT").Select(c => Number(c, "CID")).ToList();
        Assert.Equal((1L, 3L), Counts());
        Assert.True(session.Send(Move, Moving(Collection, cards[0])).Handled);
        Assert.Equal((1L, 2L), Counts());
    }

    [Fact]
    public void Sending_a_card_to_the_collection_moves_it_and_gets_an_empty_success()
    {
        var session = world.Created();
        var cards = OpenedPack(session);

        var answer = session.Send(Move, Moving(Collection, cards[1]));

        Assert.True(answer.Handled);
        Assert.Equal((FrameKind.Reply, 0), (answer.Reply!.Kind, answer.Reply.Body.Length));
        Assert.Equal([cards[0], cards[2]], Club.Inbox.Select(c => c.Id));
        Assert.Contains(Club.Collection, c => c.Id == cards[1]);
    }

    // 7 is the collection, the one destination served; what the game's other ones are is not.
    [Theory]
    [InlineData(5, 0)]
    [InlineData(0, 0)]
    [InlineData(Collection, 1000)]
    public void A_move_elsewhere_or_of_an_unknown_card_is_refused_and_changes_nothing(int destination, long added)
    {
        var session = world.Created();
        var cards = OpenedPack(session);
        var before = Snapshot();

        var answer = session.Send(Move, Moving(destination, cards[0] + added));

        Assert.Equal(1, Error(answer));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void A_move_without_a_list_of_cards_or_for_another_user_is_refused()
    {
        var session = world.Created();
        var cards = OpenedPack(session);
        var before = Snapshot();

        Assert.Equal(1, Error(session.Send(Move, Request(("FID", 0)))));
        Assert.Equal(1, Error(session.Send(Move, Moving(Collection))));
        Assert.Equal(1, Error(session.Send(Move, MovingBy(User + 1, Collection, cards[0]))));
        Assert.Equal(before, Snapshot());
    }

    [Theory]
    [InlineData(Buy)]
    [InlineData(Open)]
    [InlineData(Unopened)]
    [InlineData(PackTypes)]
    [InlineData(Move)]
    public void Without_a_saved_club_the_store_requests_are_not_answered(int command)
    {
        var answer = world.Start().Send((ushort)command, Opening(1, 11));

        Assert.False(answer.Handled);
        Assert.Equal(FrameKind.ErrorReply, answer.Reply!.Kind);
    }

    private static List<long> OpenedPack(CatalogWorld.Session session)
    {
        var ticket = Number(Success(session.Send(Buy, Purchase(11))), "ENT");
        return Items(Success(session.Send(Open, Opening(ticket, 11))), "CDAT").Select(c => Number(c, "CID")).ToList();
    }

    // Everything of the club a request could change.
    private string Snapshot()
    {
        var club = Club;
        return $"{club.Coins} {club.LedgerSum} | "
            + string.Join(",", club.Cards.Select(c => $"{c.Id}:{c.Pile}")) + " | "
            + string.Join(",", club.Packs.Select(p => $"{p.Ticket}:{p.OpenedAt is not null}"));
    }

    // A request of these numbers, with the one user unless they name another.
    private static TdfStruct Request(params (string Tag, long Value)[] numbers)
    {
        var fields = numbers.Select(n => new TdfField(n.Tag, new TdfInteger(n.Value))).ToList();
        if (fields.All(f => f.Tag != "UID"))
        {
            fields.Add(new TdfField("UID", new TdfInteger(User)));
        }

        return new TdfStruct(fields.OrderBy(f => f.Tag, StringComparer.Ordinal).ToList());
    }

    // The request's numbers with some replaced.
    private static TdfStruct With(TdfStruct request, (string Tag, long Value)[] changes) => new(request.Fields
        .Select(f => changes.Where(c => c.Tag == f.Tag).Select(c => new TdfField(c.Tag, new TdfInteger(c.Value))).LastOrDefault() ?? f)
        .ToList());

    // The coin purchase as the game sent it (R-038 section 2).
    private static TdfStruct Purchase(int pack, params (string Tag, long Value)[] changes)
    {
        var request = Request(("AMOU", 0), ("CURC", 1), ("DID", 0), ("PID", pack), ("TRID", 0));
        return With(new TdfStruct([.. request.Fields, new TdfField("SSSC", new TdfText(""))]), changes);
    }

    private static TdfStruct Opening(long ticket, int pack, params (string Tag, long Value)[] changes) =>
        With(Request(("CLNT", 0), ("DCID", 0), ("ENT", ticket), ("FVTM", -1), ("PTYP", pack)), changes);

    private static TdfStruct Page(int page) => Request(("LANG", 0), ("PAGE", page));

    // 307 as the game sent it for "Send to collection" (R-038 section 2).
    private static TdfStruct Moving(int destination, params long[] cards) => MovingBy(User, destination, cards);

    private static TdfStruct MovingBy(long user, int destination, params long[] cards) => new(
    [
        new TdfField("FFTP", new TdfInteger(0)),
        new TdfField("FID", new TdfInteger(0)),
        new TdfField("LIST", new TdfList(
            TdfType.Message,
            cards.Select(card => (TdfValue)new TdfStruct(
                new (string Tag, long Value)[] { ("CID", card), ("CSTT", 1), ("DPOS", 1), ("DTYP", destination), ("FID", 0), ("MKA", 0), ("SRTP", 0) }
                    .Select(f => new TdfField(f.Tag, new TdfInteger(f.Value)))
                    .ToList())).ToList())),
        new TdfField("UID", new TdfInteger(user)),
    ]);

    private static TdfStruct Success(Dispatched answer)
    {
        Assert.True(answer.Handled);
        var reply = Assert.IsType<Frame>(answer.Reply);
        Assert.True(reply.Kind == FrameKind.Reply, answer.ReplyNote);
        return TdfDecoder.Decode(reply.Body.Span);
    }

    private static long Error(Dispatched answer)
    {
        var reply = Assert.IsType<Frame>(answer.Reply);
        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
        Assert.True(answer.Handled, answer.ReplyNote);
        return Number(TdfDecoder.Decode(reply.Metadata.Span), "ERRC");
    }

    private static IEnumerable<string> Tags(TdfStruct body) => body.Fields.Select(f => f.Tag);

    private static TdfValue Value(TdfStruct body, string tag) => Assert.Single(body.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct body, string tag) => Assert.IsType<TdfInteger>(Value(body, tag)).Value;

    private static string Words(TdfStruct body, string tag) => Assert.IsType<TdfText>(Value(body, tag)).Value;

    private static List<TdfStruct> Items(TdfStruct body, string tag) =>
        Assert.IsType<TdfList>(Value(body, tag)).Items.Cast<TdfStruct>().ToList();
}
