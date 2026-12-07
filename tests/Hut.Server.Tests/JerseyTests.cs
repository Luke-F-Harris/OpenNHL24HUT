using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Jerseys;
using Hut.Tests.Shared;

namespace Hut.Server.Tests;

/// <summary>
/// The numbers (JERS, JERO) on every card the server sends and the jerseys (JERH, JEHA, JERA, JEAA) of
/// every squad (T-137, R-043): the club's from the team of the settings, an opponent's from the team of
/// its logo. Every player, team and jersey here is made up.
/// </summary>
public sealed class JerseyTests : IDisposable
{
    private const ushort SquadLoad = 707;
    private const ushort Search = 802;
    private const ushort Pack = 401;
    private const ushort Buy = 412;
    private const ushort Inbox = 414;
    private const ushort UserState = 4001;

    private static readonly long User = HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Login.BlazeId;

    // Every team from 0 to 31 has a default dark jersey 10+team and a default light one 50+team, but
    // team 5 (the logo of one shipped opponent club) lacks the light one.
    private static readonly StockJersey[] Stock = Enumerable.Range(0, 32)
        .SelectMany(team => new StockJersey[]
        {
            new(team, 0, false, false), new(team, 10 + team, true, false), new(team, 50 + team, team != 5, true),
        })
        .ToArray();

    // Every third player has no jersey number.
    private readonly CatalogWorld world = new(
        MadeUpCatalog.Pool(40)
            .Select((p, i) => p with { Overall = 70 + (i * 7 % 25), JerseyNumber = i % 3 == 0 ? null : 1 + (i % 99) })
            .ToList(),
        jerseys: Stock);

    public void Dispose() => world.Dispose();

    [Fact]
    public void Every_reply_with_cards_sends_the_catalogs_numbers()
    {
        var session = world.Created();

        AssertNumbers(Items(session.Send(Pack).Body(), "CDAT"));
        AssertNumbers(Items(session.Send(SquadLoad).Body(), "PLRS"));
        AssertNumbers(Items(session.Send(Search, new TdfStruct([Field("NUMR", 100), Field("UID", User)])).Body(), "SRES"));

        var bought = session.Send(Buy, new TdfStruct(
        [
            Field("AMOU", 0), Field("CURC", 1), Field("DID", 0), Field("PID", 12), Field("TRID", 0), Field("UID", User),
            new TdfField("SSSC", new TdfText("")),
        ]));
        var ticket = Number(bought.Body(), "ENT");
        AssertNumbers(Items(
            session.Send(
                Pack,
                new TdfStruct(
                [
                    Field("CLNT", 0), Field("DCID", 0), Field("ENT", ticket), Field("FVTM", -1), Field("PTYP", 12),
                    Field("UID", User),
                ])).Body(),
            "CDAT"));
        AssertNumbers(Items(
            session.Send(
                Inbox,
                new TdfStruct([Field("DECK", 6), Field("EXFR", 0), Field("PAGE", 0), Field("UID", User)])).Body(),
            "CDAT"));

        foreach (var opponent in Opponents(session))
        {
            AssertNumbers(Items(OpponentSquad(session, opponent), "PLRS"));
        }
    }

    [Fact]
    public void The_clubs_squad_wears_the_jerseys_of_the_team_in_the_settings()
    {
        var session = world.Created("""{ "blaze": { "card_house": { "jerseys": { "club_team": 7 } } } }""");

        Assert.Equal(new SquadJerseys(7, 17, 7, 57), Jerseys(session.Send(SquadLoad).Body()));
    }

    [Fact]
    public void An_opponent_wears_the_jerseys_of_its_logos_team_or_the_fallback_teams()
    {
        var session = world.Start(
            """{ "blaze": { "card_house": { "jerseys": { "fallback_team": 9 }, "squad_battles": { "opponent_count": 8 } } } }""");

        var logos = new List<int>();
        foreach (var opponent in Opponents(session))
        {
            var squad = OpponentSquad(session, opponent);
            var logo = (int)Number(squad, "LOGO");
            var team = logo == 5 ? 9 : logo;
            logos.Add(logo);
            Assert.Equal(new SquadJerseys(team, 10 + team, team, 50 + team), Jerseys(squad));
        }

        Assert.Contains(5, logos);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(5)]
    public void The_two_sides_never_share_a_jersey_also_of_the_same_team(int clubTeam)
    {
        var session = world.Created(
            $$"""{ "blaze": { "card_house": { "jerseys": { "club_team": {{clubTeam}} }, "squad_battles": { "opponent_count": 8 } } } }""");
        var ours = Jerseys(session.Send(SquadLoad).Body());

        foreach (var opponent in Opponents(session))
        {
            var theirs = Jerseys(OpponentSquad(session, opponent));
            Assert.NotEqual((ours.HomeTeam, ours.HomeJersey), (theirs.AwayTeam, theirs.AwayJersey));
            Assert.NotEqual((theirs.HomeTeam, theirs.HomeJersey), (ours.AwayTeam, ours.AwayJersey));
        }
    }

    private void AssertNumbers(IReadOnlyList<TdfStruct> cards)
    {
        var players = world.Pool.ToDictionary(p => (long)p.GameId);
        Assert.NotEmpty(cards);
        Assert.All(cards, card =>
        {
            var expected = players[Number(card, "DBID")].JerseyNumber ?? 0;
            Assert.Equal(expected, Number(card, "JERS"));
            Assert.Equal(expected, Number(card, "JERO"));
        });
    }

    private static IReadOnlyList<TdfStruct> Opponents(CatalogWorld.Session session) =>
        Items(session.Send(UserState).Body(), "MYBT");

    private static TdfStruct OpponentSquad(CatalogWorld.Session session, TdfStruct listed)
    {
        var uid = Number(listed, "OPPO");
        Assert.NotEqual(User, uid);
        return session.Send(SquadLoad, new TdfStruct([Field("TYPE", 1), Field("UID", uid)])).Body();
    }

    private static SquadJerseys Jerseys(TdfStruct squad) => new(
        (int)Number(squad, "JERH"), (int)Number(squad, "JEHA"), (int)Number(squad, "JERA"), (int)Number(squad, "JEAA"));

    private static TdfField Field(string tag, long value) => new(tag, new TdfInteger(value));

    private static long Number(TdfStruct body, string tag) =>
        Assert.IsType<TdfInteger>(body.Fields.Single(f => f.Tag == tag).Value).Value;

    private static IReadOnlyList<TdfStruct> Items(TdfStruct body, string tag) =>
        Assert.IsType<TdfList>(body.Fields.Single(f => f.Tag == tag).Value).Items.Cast<TdfStruct>().ToList();
}
