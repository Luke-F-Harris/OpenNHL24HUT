using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server.Tests;

/// <summary>
/// The search over the club's own cards that My Collection and "Substitute" ask (CardHouse 802,
/// T-121, R-037 section 2): only cards of the club, filtered and paged as asked. And what My
/// Collection asks around it: 799 on opening and 700 on selecting a card (T-122). The requests'
/// fields are those the game sent in the runs of R-037. Every player is made up.
/// </summary>
public sealed class CollectionSearchTests : IDisposable
{
    private const ushort SquadLoad = 707;
    private const ushort Search = 802;
    private const ushort SquadSave = 708;
    private const ushort GetCollectionInfo = 799;
    private const ushort GetAhPrice = 700;

    private static readonly long User = HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Login.BlazeId;

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Fact]
    public void The_pages_of_a_search_give_every_card_of_the_club_once_as_the_squad_reply_has_it()
    {
        var session = world.Created();
        var squad = Items(session.Send(SquadLoad).Body(), "PLRS");

        var first = session.Send(Search, Request()).Body();
        var second = session.Send(Search, Request(("STRT", 12))).Body();

        Assert.Equal(["SRES", "TOTC"], first.Fields.Select(f => f.Tag));
        Assert.Equal((20L, 20L), (Number(first, "TOTC"), Number(second, "TOTC")));
        Assert.Equal((12, 8), (Items(first, "SRES").Count, Items(second, "SRES").Count));
        Assert.Equal(
            squad.Select(Encoded),
            Items(first, "SRES").Concat(Items(second, "SRES")).Select(Encoded));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    public void The_position_filter_gives_the_cards_of_that_position(long position)
    {
        var session = world.Created();
        var wanted = Cards(session).Where(c => Number(c, "POSI") == position).Select(c => Number(c, "CID")).ToList();
        Assert.NotEmpty(wanted);

        Assert.Equal(wanted, Found(session, ("POS", position)));
    }

    // The game's groups: -2 "FWD", the forwards, and -3 "DEF", the defensemen (run of T-121).
    [Theory]
    [InlineData(-2, new long[] { 0, 1, 2 })]
    [InlineData(-3, new long[] { 3, 4 })]
    public void A_position_group_gives_the_cards_of_its_positions(long group, long[] positions)
    {
        var session = world.Created();
        var wanted = Cards(session).Where(c => positions.Contains(Number(c, "POSI"))).Select(c => Number(c, "CID")).ToList();
        Assert.NotEmpty(wanted);

        Assert.Equal(wanted, Found(session, ("POS", group)));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(-4)]
    public void A_position_or_group_that_is_not_known_gives_an_empty_result(long position)
    {
        Assert.Empty(Found(world.Created(), ("POS", position)));
    }

    // CardHouse AuctionType: 1 players, -1 any; 20 jersey numbers, 2 staff: the club has none.
    [Theory]
    [InlineData(1, 20)]
    [InlineData(-1, 20)]
    [InlineData(20, 0)]
    [InlineData(2, 0)]
    [InlineData(0, 0)]
    public void Only_the_player_categories_find_cards(long category, int count)
    {
        var body = world.Created().Send(Search, Request(("CAT", category), ("NUMR", 50))).Body();

        Assert.Equal((count, (long)count), (Items(body, "SRES").Count, Number(body, "TOTC")));
    }

    [Fact]
    public void The_team_card_definition_and_rating_filters_are_applied()
    {
        var session = world.Created();
        var cards = Cards(session);
        var one = cards[3];
        long Id(TdfStruct c) => Number(c, "CID");

        Assert.Equal(
            cards.Where(c => Number(c, "TMID") == Number(one, "TMID")).Select(Id),
            Found(session, ("TEAM", Number(one, "TMID"))));
        Assert.Equal(
            cards.Where(c => Number(c, "DBID") == Number(one, "DBID")).Select(Id),
            Found(session, ("DBID", Number(one, "DBID"))));
        var rating = Number(one, "RTNG");
        Assert.Equal(
            cards.Where(c => Number(c, "RTNG") >= rating).Select(Id), Found(session, ("RGMN", rating)));
        Assert.Equal(
            cards.Where(c => Number(c, "RTNG") <= rating).Select(Id), Found(session, ("RGMX", rating)));
    }

    [Fact]
    public void Cards_the_request_says_to_leave_out_are_not_found()
    {
        var session = world.Created();
        var request = Request(("NUMR", 50));
        var ignored = new TdfField("IGCD", new TdfList(TdfType.Integer, [new TdfInteger(1), new TdfInteger(5)]));

        var body = session.Send(Search, new TdfStruct([.. request.Fields, ignored])).Body();

        Assert.Equal(18, Number(body, "TOTC"));
        Assert.DoesNotContain(Items(body, "SRES"), c => Number(c, "CID") is 1 or 5);
    }

    [Theory]
    [InlineData(20, 12)]
    [InlineData(500, 12)]
    [InlineData(-1, 12)]
    [InlineData(0, 0)]
    [InlineData(0, -1)]
    public void A_page_outside_the_result_is_empty_and_the_count_stays(long start, long count)
    {
        var body = world.Created().Send(Search, Request(("STRT", start), ("NUMR", count))).Body();

        // A start below 0 is read as 0.
        Assert.Equal(start < 0 ? 12 : 0, Items(body, "SRES").Count);
        Assert.Equal(20, Number(body, "TOTC"));
    }

    [Fact]
    public void A_search_for_another_user_is_refused()
    {
        var answer = world.Created().Send(Search, Request(("UID", User + 1)));

        Assert.True(answer.Handled);
        Assert.Equal(FrameKind.ErrorReply, answer.Reply!.Kind);
    }

    // The squad reply lists the lineup's cards only (T-121); the search is over the whole club.
    [Fact]
    public void A_card_in_no_lineup_is_found_with_the_fields_it_has_in_the_squad_reply()
    {
        var session = world.Created();
        var squad = Items(session.Send(SquadLoad).Body(), "PLRS");
        var positions = world.Store.Load()!.ActiveLineup.Positions;
        var removed = positions[12];
        var saved = session.Send(SquadSave, new TdfStruct(
        [
            new TdfField("LNS", new TdfList(
                TdfType.Integer,
                positions.Select(c => (TdfValue)new TdfInteger(c == removed ? 0 : c)).ToList())),
            new TdfField("SQID", new TdfInteger(1)),
            new TdfField("UID", new TdfInteger(User)),
        ])).Body();
        Assert.DoesNotContain(Items(saved, "PLRS"), c => Number(c, "CID") == removed);

        var found = Items(session.Send(Search, Request(("NUMR", 50))).Body(), "SRES");

        Assert.Equal(squad.Select(Encoded), found.Select(Encoded));
    }

    // Every card found is one of the club's, with the club's number: a player of the catalog the
    // club has no card of, and the cards of the generated opponents, are never found.
    [Fact]
    public void A_search_never_finds_a_card_the_club_does_not_own()
    {
        var session = world.Created();
        var owned = world.Store.Load()!.Cards.ToDictionary(c => c.Id, c => (long)c.CatalogId);

        var found = Items(session.Send(Search, Request(("NUMR", 500))).Body(), "SRES");

        Assert.Equal(owned.Count, found.Count);
        Assert.All(found, c => Assert.Equal(owned[Number(c, "CID")], Number(c, "DBID")));
        var other = world.Pool.Select(p => (long)p.ToCatalogPlayer().GameId).First(id => !owned.ContainsValue(id));
        Assert.Empty(Found(session, ("DBID", other)));
    }

    // 799 as the game sent it when My Collection opened; an empty success opens the empty screen
    // with its search (R-037, run B). Its reply fields are unknown.
    [Fact]
    public void Opening_the_collection_gets_an_empty_success()
    {
        var answer = world.Created().Send(GetCollectionInfo, new TdfStruct(
        [
            new TdfField("CAID", new TdfInteger(0)),
            new TdfField("FID", new TdfInteger(0)),
            new TdfField("FLTR", new TdfInteger(0)),
            new TdfField("PAGE", new TdfInteger(0)),
            new TdfField("STOK", new TdfInteger(0)),
            new TdfField("UID", new TdfInteger(User)),
        ]));

        AssertEmptySuccess(answer);
    }

    // 700 as the game sent it when a card of the results was selected; an empty success opens the
    // card's menu (R-038). Its reply fields are unknown.
    [Fact]
    public void Selecting_a_card_gets_an_empty_success()
    {
        var answer = world.Created().Send(GetAhPrice, new TdfStruct(
        [
            new TdfField("CARD", new TdfList(TdfType.Integer, [new TdfInteger(14058)])),
            new TdfField("UID", new TdfInteger(User)),
        ]));

        AssertEmptySuccess(answer);
    }

    [Fact]
    public void A_search_without_a_club_is_not_answered()
    {
        Assert.False(world.Start().Send(Search, Request()).Handled);
    }

    // The fields and values of a substitute search as the game sent it (R-037, run A), with
    // position -1 and 12 a page unless changed.
    private static TdfStruct Request(params (string Tag, long Value)[] changes)
    {
        var fields = new Dictionary<string, long>
        {
            ["ABTY"] = 255,
            ["AHSD"] = 1,
            ["AREN"] = 0,
            ["CAT"] = 1,
            ["CTCY"] = -1,
            ["CTYP"] = -1,
            ["DBID"] = -1,
            ["FCFP"] = 0,
            ["FID"] = 0,
            ["FOLD"] = 0,
            ["HAND"] = -1,
            ["LEAG"] = -1,
            ["LEV"] = 0,
            ["LOAN"] = 0,
            ["NAT"] = -1,
            ["NUMR"] = 12,
            ["PLRT"] = -1,
            ["POS"] = -1,
            ["RARE"] = 2,
            ["RGMN"] = -1,
            ["RGMX"] = -1,
            ["SOOP"] = -1,
            ["SOOR"] = 1,
            ["STAT"] = 0,
            ["STP"] = 0,
            ["STRT"] = 0,
            ["SYID"] = 0,
            ["TEAM"] = -1,
            ["TRPH"] = -1,
            ["UID"] = User,
            ["ZBTY"] = 255,
        };
        foreach (var (tag, value) in changes)
        {
            fields[tag] = value;
        }

        return new TdfStruct(fields.OrderBy(f => f.Key, StringComparer.Ordinal)
            .Select(f => new TdfField(f.Key, new TdfInteger(f.Value)))
            .ToList());
    }

    private static List<TdfStruct> Cards(CatalogWorld.Session session) =>
        Items(session.Send(SquadLoad).Body(), "PLRS");

    // The card numbers of every result of a search with room for all.
    private static List<long> Found(CatalogWorld.Session session, params (string Tag, long Value)[] filter)
    {
        var body = session.Send(Search, Request([.. filter, ("NUMR", 50)])).Body();
        var found = Items(body, "SRES").Select(c => Number(c, "CID")).ToList();
        Assert.Equal(found.Count, Number(body, "TOTC"));
        return found;
    }

    private static void AssertEmptySuccess(Dispatched answer)
    {
        Assert.True(answer.Handled);
        Assert.Equal(FrameKind.Reply, answer.Reply!.Kind);
        Assert.Empty(answer.Reply.Body.ToArray());
    }

    private static string Encoded(TdfStruct card) => Convert.ToHexString(TdfEncoder.Encode(card).ToArray());

    private static List<TdfStruct> Items(TdfStruct body, string tag) => Assert.IsType<TdfList>(
        Assert.Single(body.Fields, f => f.Tag == tag).Value).Items.Select(Assert.IsType<TdfStruct>).ToList();

    private static long Number(TdfStruct message, string tag) =>
        Assert.IsType<TdfInteger>(Assert.Single(message.Fields, f => f.Tag == tag).Value).Value;
}
