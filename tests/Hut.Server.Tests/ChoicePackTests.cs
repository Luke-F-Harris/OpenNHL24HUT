using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Packs;
using Hut.Core.Starter;
using Hut.Data;
using Hut.Tests.Shared;

namespace Hut.Server.Tests;

/// <summary>
/// Pick-one reward packs (T-162, R-058): the pack is not sold, it is shown with its cards when
/// opened, and only the picked card is kept when the picks are confirmed (404), once. The fields
/// of 402 and 404 are those of the game's request tables (R-038 section 2); every player is made up.
/// </summary>
public sealed class ChoicePackTests : IDisposable
{
    private const ushort Buy = 412;
    private const ushort Open = 401;
    private const ushort Choose = 402;
    private const ushort Confirm = 404;
    private const ushort StoreTypes = 808;
    private const ushort Unopened = 413;
    private const int PickPack = 31;

    private static readonly long User = HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Login.BlazeId;

    private readonly CatalogWorld world = new(
        MadeUpCatalog.Pool(30).Select((p, i) => p with { Overall = 70 + (i * 7 % 25) }).ToList());

    public void Dispose() => world.Dispose();

    private SavedClub Club => world.Store.Load()!;

    [Fact]
    public void The_pick_pack_is_not_in_the_store_and_cannot_be_bought()
    {
        var session = world.Created();

        var store = Success(session.Send(StoreTypes, Request(("GPID", 0), ("LANG", 0), ("ST", 0))));
        var listed = Items(store, "PTPS").Select(p => Number(p, "ID")).ToList();
        Assert.DoesNotContain(PickPack, listed.Select(i => (int)i));
        Assert.Contains(13L, listed);

        var coins = Club.Coins;
        Assert.Equal(1, Error(session.Send(Buy, Purchase(PickPack))));
        Assert.Equal((coins, 0), (Club.Coins, Club.UnopenedPacks.Count));
    }

    [Fact]
    public void An_unopened_pick_pack_is_listed_as_a_choice_of_one_round()
    {
        var session = world.Created();
        var ticket = GivePickPack();

        var entry = Assert.Single(Items(Success(session.Send(Unopened, Request(("LANG", 0), ("PAGE", 0)))), "UNOP"));

        Assert.Equal((ticket, (long)PickPack, 1L, 1L, 3L), (
            Number(entry, "ENT"), Number(entry, "ID"), Number(entry, "NRND"), Number(entry, "NSEL"), Number(entry, "NCRD")));
        // The game takes pack kind 8 (LEVL) for a choice pack.
        Assert.Equal(8, Number(entry, "LEVL"));
    }

    [Fact]
    public void Opening_shows_all_the_cards_but_stores_none_until_the_picks_are_confirmed()
    {
        var session = world.Created();
        var ticket = GivePickPack();

        var shown = Success(session.Send(Open, Opening(ticket)));

        var cards = Items(shown, "CDAT").Select(c => Number(c, "CID")).ToList();
        Assert.Equal(3, cards.Count);
        Assert.Equal((1L, 1L, 1L, 0L, 3L), (Number(shown, "RUND"), Number(shown, "NRND"), Number(shown, "NSEL"), Number(shown, "CRRD"), Number(shown, "NCRD")));
        Assert.Equal(ticket, Number(shown, "ENT"));
        Assert.Empty(Club.Inbox);
        Assert.Single(Club.UnopenedPacks);
        // Shown again, the same cards.
        Assert.Equal(cards, Items(Success(session.Send(Open, Opening(ticket))), "CDAT").Select(c => Number(c, "CID")));
    }

    [Fact]
    public void Confirming_one_pick_keeps_that_card_and_drops_the_others_once()
    {
        var session = world.Created();
        var ticket = GivePickPack();
        var cards = Items(Success(session.Send(Open, Opening(ticket))), "CDAT").Select(c => Number(c, "CID")).ToList();

        Success(session.Send(Choose, Picking(ticket, cards[2])));
        Assert.Empty(Club.Inbox);

        var done = Success(session.Send(Confirm, Picking(ticket, cards[2])));

        Assert.Equal([cards[2]], Items(done, "CDAT").Select(c => Number(c, "CID")));
        Assert.Equal([cards[2]], Club.Inbox.Select(c => c.Id));
        Assert.Empty(Club.UnopenedPacks);
        Assert.DoesNotContain(Club.Cards, c => c.Id == cards[0] || c.Id == cards[1]);

        // The game asks 402 after 404: the kept card is sent again, nothing changes.
        var before = Snapshot();
        var replay = Success(session.Send(Choose, Picking(ticket, cards[2])));
        Assert.Equal([cards[2]], Items(replay, "CDAT").Select(c => Number(c, "CID")));
        Assert.Equal(1, Error(session.Send(Choose, Picking(ticket, cards[0]))));
        Assert.Equal(before, Snapshot());

        Assert.Equal(1, Error(session.Send(Confirm, Picking(ticket, cards[2]))));
        Assert.Equal(1, Error(session.Send(Confirm, Picking(ticket, cards[0]))));
        Assert.Equal(1, Error(session.Send(Open, Opening(ticket))));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Picks_that_are_wrong_are_refused_and_change_nothing()
    {
        var session = world.Created();
        var ticket = GivePickPack();
        var cards = Items(Success(session.Send(Open, Opening(ticket))), "CDAT").Select(c => Number(c, "CID")).ToList();
        var before = Snapshot();

        Assert.Equal(1, Error(session.Send(Confirm, Picking(ticket, cards[0], cards[1]))));
        Assert.Equal(1, Error(session.Send(Confirm, Picking(ticket, cards[2] + 1000))));
        Assert.Equal(1, Error(session.Send(Confirm, Picking(ticket))));
        Assert.Equal(1, Error(session.Send(Confirm, Picking(ticket + 1, cards[0]))));
        Assert.Equal(1, Error(session.Send(Choose, Picking(ticket, cards[0], cards[0]))));
        Assert.Equal(1, Error(session.Send(Confirm, Picking(ticket, cards[0], user: User + 1))));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void An_ordinary_pack_has_no_picks_to_confirm()
    {
        var session = world.Created();
        var ticket = Number(Success(session.Send(Buy, Purchase(11))), "ENT");
        var cards = Items(Success(session.Send(Open, Opening(ticket))), "CDAT").Select(c => Number(c, "CID")).ToList();

        Assert.Equal(1, Error(session.Send(Confirm, Picking(ticket, cards[0]))));
    }

    // Gives the club the pick-one pack as a reward does: drawn at once, unopened.
    private long GivePickPack()
    {
        var config = HutConfig.Parse("{}", Path.GetTempPath()).Packs;
        var pack = config.Find(PickPack)!;
        var drawn = PackDraw.DrawCards(
            pack, config, StarterSquadConfig.Default, CatalogReader.Open(world.CatalogPath).Players(), 5);
        var bought = world.Store.BuyTypedPack(pack.Id, 0, () => drawn.Select(c => (c.Player.GameId, c.Type)).ToList());
        return bought.Pack!.Ticket;
    }

    private string Snapshot()
    {
        var club = Club;
        return $"{club.Coins} {club.LedgerSum} | "
            + string.Join(",", club.Cards.Select(c => $"{c.Id}:{c.Pile}")) + " | "
            + string.Join(",", club.Packs.Select(p => $"{p.Ticket}:{p.OpenedAt is not null}:{p.Cards.Count}"));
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

    private static TdfStruct Purchase(int pack)
    {
        var request = Request(("AMOU", 0), ("CURC", 1), ("DID", 0), ("PID", pack), ("TRID", 0));
        return new TdfStruct([.. request.Fields, new TdfField("SSSC", new TdfText(""))]);
    }

    private static TdfStruct Opening(long ticket) =>
        Request(("CLNT", 0), ("DCID", 0), ("ENT", ticket), ("FVTM", -1), ("PTYP", PickPack));

    // 402 and 404: the picked card numbers (CRDS), the pack's ticket (ENT) and the user.
    private static TdfStruct Picking(long ticket, params long[] cards) => Picking(ticket, cards, User);

    private static TdfStruct Picking(long ticket, long card, long user) => Picking(ticket, [card], user);

    private static TdfStruct Picking(long ticket, long[] cards, long user) => new(
    [
        new TdfField("CRDS", new TdfList(TdfType.Integer, cards.Select(c => (TdfValue)new TdfInteger(c)).ToList())),
        new TdfField("ENT", new TdfInteger(ticket)),
        new TdfField("UID", new TdfInteger(user)),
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

    private static long Number(TdfStruct body, string tag) =>
        Assert.IsType<TdfInteger>(Assert.Single(body.Fields, f => f.Tag == tag).Value).Value;

    private static List<TdfStruct> Items(TdfStruct body, string tag) =>
        Assert.IsType<TdfList>(Assert.Single(body.Fields, f => f.Tag == tag).Value).Items.Cast<TdfStruct>().ToList();
}
