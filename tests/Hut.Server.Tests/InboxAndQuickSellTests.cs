using Hut.Blaze;
using Hut.Core.Config;
using Hut.Data;
using Hut.Tests.Shared;

namespace Hut.Server.Tests;

/// <summary>
/// The item inbox (CardHouse 414), quick sell (403) and the quick-sell value on every card sent
/// (T-127, R-038). The requests' fields are those the game sent in the runs of R-038. Every player
/// is made up.
/// </summary>
public sealed class InboxAndQuickSellTests : IDisposable
{
    private const ushort Buy = 412;
    private const ushort Open = 401;
    private const ushort Move = 307;
    private const ushort GetCards = 414;
    private const ushort Discard = 403;
    private const ushort Search = 802;
    private const ushort SquadLoad = 707;
    private const int Collection = 7;
    private const int InboxDeck = 6;
    private const int ActiveCardError = 198756;

    private static readonly long User = HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Login.BlazeId;

    private static readonly PackConfigAlias Packs = new(HutConfig.Parse("{}", Path.GetTempPath()).Packs);

    // Overalls from 70 to 94, so that the bands of the shipped values all have players.
    private readonly CatalogWorld world = new(
        MadeUpCatalog.Pool(30).Select((p, i) => p with { Overall = 70 + (i * 7 % 25) }).ToList());

    public void Dispose() => world.Dispose();

    private SavedClub Club => world.Store.Load()!;

    [Fact]
    public void The_inbox_is_empty_before_a_pack_is_opened_and_bought_cards_are_not_in_it()
    {
        var session = world.Created();
        Assert.Empty(Items(Success(session.Send(GetCards, Inbox())), "CDAT"));

        Success(session.Send(Buy, Purchase(11)));

        var body = Success(session.Send(GetCards, Inbox()));
        Assert.Equal(["CDAT", "CPGE", "PAGE", "TOTL"], Tags(body));
        Assert.Equal((0L, 20L, 0L), (Number(body, "CPGE"), Number(body, "PAGE"), Number(body, "TOTL")));
        Assert.Empty(Items(body, "CDAT"));
    }

    [Fact]
    public void The_inbox_lists_the_revealed_cards_not_yet_sent_to_the_collection_with_their_values()
    {
        var session = world.Created();
        var cards = OpenedPack(session, 12);

        var all = Success(session.Send(GetCards, Inbox()));
        Assert.Equal(cards, Items(all, "CDAT").Select(c => Number(c, "CID")));
        Assert.Equal(5, Number(all, "TOTL"));
        Assert.All(Items(all, "CDAT"), c => Assert.Equal(Packs.Value(Number(c, "RTNG")), Number(c, "PRIC")));

        Success(session.Send(Move, Moving(Collection, cards[1], cards[3])));

        var rest = Success(session.Send(GetCards, Inbox()));
        Assert.Equal([cards[0], cards[2], cards[4]], Items(rest, "CDAT").Select(c => Number(c, "CID")));
        Assert.Equal(3, Number(rest, "TOTL"));
        Assert.Equal([cards[0], cards[2], cards[4]], Club.Inbox.Select(c => c.Id));
    }

    [Fact]
    public void A_second_page_and_another_deck_are_not_listed()
    {
        var session = world.Created();
        OpenedPack(session, 11);

        var later = Success(session.Send(GetCards, Inbox(page: 1)));
        Assert.Empty(Items(later, "CDAT"));
        Assert.Equal((1L, 3L), (Number(later, "CPGE"), Number(later, "TOTL")));

        Assert.Equal(1, Error(session.Send(GetCards, Inbox(deck: 0))));
        Assert.Equal(1, Error(session.Send(GetCards, Request(("EXFR", 0), ("PAGE", 0)))));
        Assert.Equal(1, Error(session.Send(GetCards, Inbox(user: User + 1))));
    }

    [Fact]
    public void The_inbox_stays_as_it_was_after_a_restart()
    {
        var cards = OpenedPack(world.Created(), 11);

        var restarted = world.Start(store: ClubStore.Open(world.ClubPath));

        Assert.Equal(cards, Items(Success(restarted.Send(GetCards, Inbox())), "CDAT").Select(c => Number(c, "CID")));
    }

    [Fact]
    public void A_sale_removes_the_card_credits_its_value_and_answers_with_the_new_total()
    {
        var session = world.Created();
        var cards = OpenedPack(session, 12);
        var coins = Club.Coins;
        var worth = Packs.Value(Club.Cards.Single(c => c.Id == cards[2]), world);

        var body = Success(session.Send(Discard, Selling(cards[2])));

        Assert.Equal(["CID", "CRED", "NMUA"], Tags(body));
        Assert.Equal([cards[2]], Assert.IsType<TdfList>(Value(body, "CID")).Items.Cast<TdfInteger>().Select(i => i.Value));
        Assert.Equal((coins + worth, 4L), (Number(body, "CRED"), Number(body, "NMUA")));
        Assert.Equal(coins + worth, Club.Coins);
        Assert.DoesNotContain(Club.Cards, c => c.Id == cards[2]);
        Assert.Equal(Club.LedgerSum, Club.Coins);
        Assert.Equal([cards[0], cards[1], cards[3], cards[4]], Club.Inbox.Select(c => c.Id));
    }

    [Fact]
    public void Several_cards_are_sold_together_and_a_collection_card_outside_the_lineup_too()
    {
        var session = world.Created();
        var cards = OpenedPack(session, 12);
        Success(session.Send(Move, Moving(Collection, cards[0])));
        var coins = Club.Coins;
        var worth = Club.Cards.Where(c => c.Id == cards[0] || c.Id == cards[4]).Sum(c => Packs.Value(c, world));

        var body = Success(session.Send(Discard, Selling(cards[0], cards[4])));

        Assert.Equal((coins + worth, 3L), (Number(body, "CRED"), Number(body, "NMUA")));
        Assert.Equal(coins + worth, Club.Coins);
        Assert.Equal(Club.LedgerSum, Club.Coins);
        Assert.Equal(23, Club.Cards.Count);
    }

    [Fact]
    public void A_card_of_a_lineup_gets_the_error_of_the_game_and_nothing_changes()
    {
        var session = world.Created();
        var cards = OpenedPack(session, 11);
        var inLineup = Club.ActiveLineup.Positions.First(card => card != 0);
        var before = Snapshot();

        // Also when other cards are sold with it: all or none.
        Assert.Equal(ActiveCardError, Error(session.Send(Discard, Selling(cards[0], inLineup))));
        Assert.Equal(ActiveCardError, Error(session.Send(Discard, Selling(inLineup))));

        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void An_unknown_or_unopened_card_or_a_bad_request_is_refused_and_changes_nothing()
    {
        var session = world.Created();
        var cards = OpenedPack(session, 11);
        Success(session.Send(Buy, Purchase(11)));
        var unopened = Assert.Single(Club.UnopenedPacks).Cards[0].Id;
        var before = Snapshot();

        Assert.Equal(1, Error(session.Send(Discard, Selling(cards[0], 99999))));
        Assert.Equal(1, Error(session.Send(Discard, Selling(unopened))));
        Assert.Equal(1, Error(session.Send(Discard, Selling(0))));
        Assert.Equal(1, Error(session.Send(Discard, Selling())));
        Assert.Equal(1, Error(session.Send(Discard, Request(("CRED", 0)))));
        Assert.Equal(1, Error(session.Send(Discard, SellingBy(User + 1, cards[0]))));

        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void The_game_sending_a_price_does_not_change_what_a_card_brings()
    {
        var session = world.Created();
        var cards = OpenedPack(session, 11);
        var coins = Club.Coins;
        var worth = Packs.Value(Club.Cards.Single(c => c.Id == cards[0]), world);

        Success(session.Send(Discard, new TdfStruct(
        [
            new TdfField("CID", new TdfList(TdfType.Integer, [new TdfInteger(cards[0])])),
            new TdfField("CRED", new TdfInteger(1_000_000)),
            new TdfField("UID", new TdfInteger(User)),
        ])));

        Assert.Equal(coins + worth, Club.Coins);
    }

    [Fact]
    public void A_sale_is_kept_after_a_restart()
    {
        var session = world.Created();
        var cards = OpenedPack(session, 11);
        Success(session.Send(Discard, Selling(cards[1])));
        var coins = Club.Coins;

        var restarted = world.Start(store: ClubStore.Open(world.ClubPath));

        Assert.Equal([cards[0], cards[2]], Items(Success(restarted.Send(GetCards, Inbox())), "CDAT").Select(c => Number(c, "CID")));
        Assert.Equal(coins, Club.Coins);
    }

    [Fact]
    public void Sending_to_the_trade_pile_or_anywhere_but_the_collection_changes_nothing()
    {
        var session = world.Created();
        var cards = OpenedPack(session, 11);
        var before = Snapshot();

        // The game's other destinations were not seen; none is served (REQ-025).
        foreach (var destination in new[] { 0, 1, 2, 3, 4, 5, 6, 8, 9 })
        {
            Assert.Equal(1, Error(session.Send(Move, Moving(destination, cards[0]))));
        }

        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Every_card_sent_in_the_squad_the_search_the_opening_and_the_inbox_carries_its_value()
    {
        var session = world.Created();
        var ticket = Number(Success(session.Send(Buy, Purchase(12))), "ENT");
        var opened = Items(Success(session.Send(Open, Opening(ticket, 12))), "CDAT");
        var starter = Items(Success(session.Send(Open, Request(("CLNT", 0), ("ENT", 0), ("PTYP", 1001), ("FVTM", 29)))), "CDAT");
        var squad = Items(Success(session.Send(SquadLoad, Request())), "PLRS");
        var search = Items(Success(session.Send(Search, Searching())), "SRES");
        var inbox = Items(Success(session.Send(GetCards, Inbox())), "CDAT");

        foreach (var list in new[] { opened, starter, squad, search, inbox })
        {
            Assert.NotEmpty(list);
            Assert.All(list, c => Assert.Equal(Packs.Value(Number(c, "RTNG")), Number(c, "PRIC")));
        }
    }

    [Fact]
    public void The_search_lists_the_collection_only_until_a_card_is_sent_there()
    {
        var session = world.Created();
        var cards = OpenedPack(session, 11);

        var listed = Items(Success(session.Send(Search, Searching())), "SRES").Select(c => Number(c, "CID")).ToList();
        Assert.Equal(20, listed.Count);
        Assert.Empty(listed.Intersect(cards));
        Assert.Equal(20, Number(Success(session.Send(Search, Searching())), "TOTC"));

        Success(session.Send(Move, Moving(Collection, cards[1])));

        var after = Success(session.Send(Search, Searching()));
        Assert.Equal(21, Number(after, "TOTC"));
        Assert.Contains(cards[1], Items(after, "SRES").Select(c => Number(c, "CID")));
        Assert.DoesNotContain(cards[0], Items(after, "SRES").Select(c => Number(c, "CID")));
    }

    [Fact]
    public void A_sold_card_is_no_longer_in_the_search_and_the_active_card_error_follows_the_settings()
    {
        var session = world.Created("""{ "blaze": { "card_house": { "store": { "active_card_error_code": 77 } } } }""");
        var cards = OpenedPack(session, 11);
        Success(session.Send(Move, Moving(Collection, cards[0])));
        Success(session.Send(Discard, Selling(cards[0])));

        Assert.DoesNotContain(cards[0], Items(Success(session.Send(Search, Searching())), "SRES").Select(c => Number(c, "CID")));
        Assert.Equal(77, Error(session.Send(Discard, Selling(Club.ActiveLineup.Positions.First(c => c != 0)))));
    }

    [Theory]
    [InlineData(GetCards)]
    [InlineData(Discard)]
    public void Without_a_saved_club_the_requests_are_not_answered(int command)
    {
        var answer = world.Start().Send((ushort)command, Selling(1));

        Assert.False(answer.Handled);
        Assert.Equal(FrameKind.ErrorReply, answer.Reply!.Kind);
    }

    private static List<long> OpenedPack(CatalogWorld.Session session, int pack)
    {
        var ticket = Number(Success(session.Send(Buy, Purchase(pack))), "ENT");
        return Items(Success(session.Send(Open, Opening(ticket, pack))), "CDAT").Select(c => Number(c, "CID")).ToList();
    }

    // Everything of the club a request could change.
    private string Snapshot()
    {
        var club = Club;
        return $"{club.Coins} {club.LedgerSum} | "
            + string.Join(",", club.Cards.Select(c => $"{c.Id}:{c.Pile}")) + " | "
            + string.Join(",", club.Packs.Select(p => $"{p.Ticket}:{p.OpenedAt is not null}"));
    }

    private static TdfStruct Request(params (string Tag, long Value)[] numbers)
    {
        var fields = numbers.Select(n => new TdfField(n.Tag, new TdfInteger(n.Value))).ToList();
        if (fields.All(f => f.Tag != "UID"))
        {
            fields.Add(new TdfField("UID", new TdfInteger(User)));
        }

        return new TdfStruct(fields.OrderBy(f => f.Tag, StringComparer.Ordinal).ToList());
    }

    // 802 as My Collection sent it (R-037): any card, up to 50 on the page.
    private static TdfStruct Searching() => Request(
        ("CAT", 1), ("DBID", -1), ("NUMR", 50), ("POS", -1), ("RGMN", -1), ("RGMX", -1), ("STRT", 0), ("TEAM", -1));

    private static TdfStruct Purchase(int pack)
    {
        var request = Request(("AMOU", 0), ("CURC", 1), ("DID", 0), ("PID", pack), ("TRID", 0));
        return new TdfStruct([.. request.Fields, new TdfField("SSSC", new TdfText(""))]);
    }

    private static TdfStruct Opening(long ticket, int pack) =>
        Request(("CLNT", 0), ("DCID", 0), ("ENT", ticket), ("FVTM", -1), ("PTYP", pack));

    // 414 as the game sent it for the item inbox (R-038 section 2).
    private static TdfStruct Inbox(int deck = InboxDeck, int page = 0, long? user = null) =>
        Request(("DECK", deck), ("EXFR", 0), ("PAGE", page), ("UID", user ?? User));

    // 403 as the game sent it for "Quick sell" (R-038 section 2): card numbers and a price of 0.
    private static TdfStruct Selling(params long[] cards) => SellingBy(User, cards);

    private static TdfStruct SellingBy(long user, params long[] cards) => new(
    [
        new TdfField("CID", new TdfList(TdfType.Integer, cards.Select(c => (TdfValue)new TdfInteger(c)).ToList())),
        new TdfField("CRED", new TdfInteger(0)),
        new TdfField("UID", new TdfInteger(user)),
    ]);

    private static TdfStruct Moving(int destination, params long[] cards) => new(
    [
        new TdfField("FFTP", new TdfInteger(0)),
        new TdfField("FID", new TdfInteger(0)),
        new TdfField("LIST", new TdfList(
            TdfType.Message,
            cards.Select(card => (TdfValue)new TdfStruct(
                new (string Tag, long Value)[] { ("CID", card), ("CSTT", 1), ("DPOS", 1), ("DTYP", destination), ("FID", 0), ("MKA", 0), ("SRTP", 0) }
                    .Select(f => new TdfField(f.Tag, new TdfInteger(f.Value)))
                    .ToList())).ToList())),
        new TdfField("UID", new TdfInteger(User)),
    ]);

    private static TdfStruct Success(Dispatched answer)
    {
        Assert.True(answer.Handled, answer.ReplyNote);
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

    private static List<TdfStruct> Items(TdfStruct body, string tag) =>
        Assert.IsType<TdfList>(Value(body, tag)).Items.Cast<TdfStruct>().ToList();

    // The shipped quick-sell values: by a rating, or by a card through the made-up catalog.
    private sealed class PackConfigAlias(Hut.Core.Packs.PackConfig config)
    {
        public long Value(long overall) => config.QuickSellValue((int)overall);

        public long Value(SavedCard card, CatalogWorld world) =>
            config.QuickSellValue(world.Pool.Single(p => p.GameId == card.CatalogId).Overall!.Value);
    }
}
