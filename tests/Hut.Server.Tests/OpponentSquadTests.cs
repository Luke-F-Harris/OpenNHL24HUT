using Hut.Blaze;
using Hut.Core.Lineups;
using Hut.Core.Strength;
using Hut.Tests.Shared;

namespace Hut.Server.Tests;

/// <summary>
/// The opponent squads (T-113, R-036 sections 2, 6 and 8): the teams listed in 4001 are generated
/// from the catalog, 707 with TYPE 1 returns the one asked for, and every card of a squad reply
/// carries the season numbers (STAT) whose absence crashes the game. Every player and club here is
/// made up.
/// </summary>
public sealed class OpponentSquadTests : IDisposable
{
    private const ushort UserState = 4001;
    private const ushort SquadLoad = 707;
    private const ushort CreatePack = 401;

    // TeamLine (R-029 section 5): the positions (0 C ... 5 G) of the cards of a line of each type,
    // as our server fills them.
    private static readonly Dictionary<long, long[]> LinePlaces = new()
    {
        [0] = [1, 0, 2],
        [1] = [3, 4],
        [2] = [1, 0, 2, 3, 4],
        [3] = [0, 2, 3, 4],
        [4] = [0, 1, 3, 4],
        [5] = [0, 3, 4],
        [6] = [0, 1, 2, 0, 1],
        [7] = [0, 1],
        [8] = [5, 5],
        [9] = [0, 1, 3],
    };

    private readonly CatalogWorld world = new(MadeUpCatalog.Pool(40));

    public void Dispose() => world.Dispose();

    [Fact]
    public void Every_listed_opponent_has_a_full_lineup_with_legal_positions_and_no_player_twice()
    {
        var session = world.Start();
        var listed = Listed(session);
        var players = world.Pool.ToDictionary(p => (long)p.GameId);

        Assert.Equal(4, listed.Count);
        foreach (var opponent in listed)
        {
            var squad = Squad(session, opponent);
            var cards = Messages(squad, "PLRS");

            Assert.Equal(20, cards.Count);
            Assert.Equal(20, cards.Select(c => Number(c, "DBID")).Distinct().Count());
            Assert.Equal(
                [4, 4, 4, 3, 3, 2],
                Enumerable.Range(0, 6).Select(position => cards.Count(c => Number(c, "POSI") == position)));
            Assert.All(cards, card =>
            {
                var player = players[Number(card, "DBID")];
                Assert.Equal(player.Position, Number(card, "POSI"));
                Assert.Equal(player.Position, Number(card, "SUB"));
                Assert.Equal(player.Overall!.Value, Number(card, "RTNG"));
                Assert.InRange(player.Overall.Value, 74, 86);
            });

            var byId = cards.ToDictionary(c => Number(c, "CID"));
            var lines = Messages(squad, "LN");
            // Every line of every type (R-029 section 5).
            Assert.Equal(
                [4, 3, 2, 2, 3, 3, 1, 1, 1, 3],
                Enumerable.Range(0, 10).Select(type => lines.Count(l => Number(l, "LT") == type)));
            Assert.All(lines, line =>
            {
                var ids = Integers(line, "CDS");
                Assert.Equal(ids.Count, ids.Distinct().Count());
                Assert.Equal(LinePlaces[Number(line, "LT")], ids.Select(id => Number(byId[id], "POSI")));
            });
        }
    }

    [Fact]
    public void An_opponents_cards_never_carry_the_number_of_a_card_of_the_club()
    {
        var session = world.Created();
        var own = Messages(session.Send(SquadLoad).Body(), "PLRS").Select(c => Number(c, "CID")).ToList();

        var theirs = Listed(session)
            .SelectMany(o => Messages(Squad(session, o), "PLRS").Select(c => Number(c, "CID")))
            .ToList();

        Assert.Equal(theirs.Count, theirs.Distinct().Count());
        Assert.Empty(theirs.Intersect(own));
        Assert.All(theirs, id => Assert.InRange(id, 1_000_000_000, int.MaxValue));
    }

    [Fact]
    public void The_same_seed_and_inputs_give_the_same_teams()
    {
        var first = world.Start();
        var second = world.Start();

        Assert.Equal(Bytes(first.Send(UserState).Body()), Bytes(second.Send(UserState).Body()));
        foreach (var opponent in Listed(first))
        {
            Assert.Equal(Bytes(Squad(first, opponent)), Bytes(Squad(second, opponent)));
        }
    }

    [Theory]
    [InlineData("\"opponent_seed\": 2")]
    [InlineData("\"season_id\": 2")]
    public void Another_seed_or_season_gives_other_teams(string setting)
    {
        var before = world.Start();
        var after = world.Start(SquadBattles(setting));

        Assert.NotEqual(
            Players(Squad(before, Listed(before)[0])),
            Players(Squad(after, Listed(after)[0])));
    }

    [Fact]
    public void The_opponents_differ_from_each_other_and_from_the_clubs_own_lineup()
    {
        var session = world.Created();
        var own = Players(session.Send(SquadLoad).Body());

        var teams = Listed(session).Select(o => string.Join(",", Players(Squad(session, o)))).ToList();

        Assert.Equal(teams.Count, teams.Distinct().Count());
        Assert.DoesNotContain(string.Join(",", own), teams);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "strength": { "weights": { "forward_lines": [9, 0, 0, 0], "defense_pairs": [0, 0, 0], "goalies": [0, 0] } } }""")]
    public void The_rating_listed_and_sent_is_the_strength_of_that_team(string settings)
    {
        var weights = settings == "{}" ? StrengthWeights.Default : new StrengthWeights([9, 0, 0, 0], [0, 0, 0], [0, 0]);
        var session = world.Start(settings);

        var ratings = new List<long>();
        foreach (var opponent in Listed(session))
        {
            var squad = Squad(session, opponent);
            // The cards come in lineup order: by position, the first of a position in its first line.
            var expected = TeamStrength.Overall(
                Messages(squad, "PLRS").Select(c => ((int)Number(c, "POSI"), (int)Number(c, "RTNG"))), weights);

            Assert.Equal(expected, Number(opponent, "OVRL"));
            Assert.Equal(expected, Number(squad, "RTNG"));
            Assert.InRange(expected, 74, 86);
            ratings.Add(expected);
        }

        Assert.True(ratings.Distinct().Count() > 1, "Every made-up team came out equally strong.");
    }

    [Fact]
    public void The_squad_load_returns_the_team_of_the_opponent_asked_for()
    {
        var session = world.Start();

        foreach (var opponent in Listed(session))
        {
            var squad = Squad(session, opponent);

            AssertTags(squad, "ACTV", "JEAA", "JEHA", "JERA", "JERH", "LN", "LOGO", "NAME", "PLRS", "RTNG", "SQID", "STGY", "TMAB", "UID");
            Assert.Equal(1, Number(squad, "ACTV"));
            Assert.Equal(Number(opponent, "OPPO"), Number(squad, "UID"));
            Assert.Equal(Number(opponent, "POOL"), Number(squad, "SQID"));
            Assert.Equal(Text(opponent, "NAME"), Text(squad, "NAME"));
            Assert.Equal(Text(opponent, "ABBR"), Text(squad, "TMAB"));
            Assert.Equal(Number(opponent, "LOGO"), Number(squad, "LOGO"));
        }
    }

    [Theory]
    [InlineData(2000000100, 11)]
    [InlineData(2000000105, 15)]
    [InlineData(7, 11)]
    [InlineData(7, 0)]
    public void An_unknown_opponent_is_answered_with_an_error(long user, long pool) =>
        AssertError(world.Created().Send(SquadLoad, Ask(user, pool)), 1);

    // R-039 section 5: the setup asks for the team the group's attributes put on a side, with type 0
    // or with the squad number of the opponent chosen first, so the user number alone decides (T-129).
    [Theory]
    [InlineData(1, 11)]
    [InlineData(1, 0)]
    [InlineData(0, 0)]
    [InlineData(0, 12)]
    [InlineData(5, 99)]
    public void A_listed_opponents_squad_is_returned_by_its_user_number_whatever_the_type_and_squad_number(
        long type, long squad)
    {
        var session = world.Created();
        var opponent = Listed(session)[1];

        var body = session.Send(
            SquadLoad,
            new TdfStruct([Field("SQID", squad), Field("TYPE", type), Field("UID", Number(opponent, "OPPO"))])).Body();

        Assert.Equal(
            (Text(opponent, "NAME"), Number(opponent, "OPPO"), Number(opponent, "POOL")),
            (Text(body, "NAME"), Number(body, "UID"), Number(body, "SQID")));
        Assert.Equal(Players(Squad(session, opponent)), Players(body));
    }

    // T-138 (R-045): without strategy values the opponent's faceoff spots are all its first player.
    [Fact]
    public void A_listed_opponents_squad_carries_the_default_strategy_values()
    {
        var session = world.Created();

        var body = Squad(session, Listed(session)[0]);

        var values = Assert.IsType<TdfList>(body.Fields.Single(f => f.Tag == "STGY").Value);
        Assert.Equal(
            LineupShape.PlaceholderStrategies, values.Items.Select(i => Assert.IsType<TdfInteger>(i).Value));
    }

    // REQ-054: another person's squad is never served, whatever the type.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    public void The_squad_of_a_user_that_is_neither_listed_nor_the_one_user_is_an_error(long type) => AssertError(
        world.Created().Send(SquadLoad, new TdfStruct([Field("SQID", 0), Field("TYPE", type), Field("UID", 2000000077)])),
        1);

    [Theory]
    [InlineData("""{ "blaze": { "card_house": { "squad_battles": { "unknown_opponent_error_code": 25 } } } }""", 25)]
    // The refusal is the handler's decision, whatever the default for the component says.
    [InlineData("""{ "blaze": { "component_reply_error_codes": { "2148": 0 } } }""", 1)]
    public void The_error_for_an_unknown_opponent_is_the_configured_one(string settings, int code) =>
        AssertError(world.Start(settings).Send(SquadLoad, Ask(5, 5)), code);

    [Fact]
    public void A_squad_load_without_the_opponent_type_is_still_the_clubs_own_squad()
    {
        var session = world.Created();

        var body = session.Send(SquadLoad, new TdfStruct([Field("SQID", 0), Field("TYPE", 0)])).Body();

        Assert.Equal("Keepers", Text(body, "NAME"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Every_card_of_every_squad_reply_carries_the_season_numbers(long seasonNumbersAsked)
    {
        var session = world.Created();
        var replies = new List<(TdfStruct Body, string Cards)>
        {
            (session.Send(SquadLoad, new TdfStruct([Field("SSON", seasonNumbersAsked), Field("TYPE", 0)])).Body(), "PLRS"),
            (session.Send(CreatePack).Body(), "CDAT"),
        };
        replies.AddRange(Listed(session).Select(o => (Squad(session, o, seasonNumbersAsked), "PLRS")));

        foreach (var (body, tag) in replies)
        {
            var cards = Messages(body, tag);
            Assert.NotEmpty(cards);
            // R-036 section 8: five numbers are read; without them the game crashes. Nothing is played yet.
            Assert.All(cards, card => Assert.Equal(new long[] { 0, 0, 0, 0, 0 }, Integers(card, "STAT")));
        }
    }

    [Fact]
    public void The_names_and_logos_are_drawn_from_the_configured_clubs_without_repeating_one()
    {
        var clubs = string.Join(
            ",", Enumerable.Range(1, 12).Select(n => $$"""{ "name": "Club {{n}}", "abbreviation": "C{{n}}", "logo": {{n}} }"""));
        var seen = new HashSet<string>();
        for (var seed = 1; seed <= 8; seed++)
        {
            var listed = Listed(world.Start(SquadBattles(
                $$"""
                "opponent_seed": {{seed}}, "opponent_count": 3, "opponents": [ {{clubs}} ]
                """)));

            Assert.Equal(3, listed.Count);
            Assert.Equal(3, listed.Select(o => Text(o, "NAME")).Distinct().Count());
            Assert.All(listed, o => Assert.Equal($"Club {Number(o, "LOGO")}", Text(o, "NAME")));
            Assert.All(listed, o => Assert.Equal($"C{Number(o, "LOGO")}", Text(o, "ABBR")));
            Assert.Equal([1L, 2, 3], listed.Select(o => Number(o, "OPID")));
            seen.Add(string.Join("|", listed.Select(o => Text(o, "NAME"))));
        }

        Assert.True(seen.Count > 1, "Every seed drew the same clubs.");
    }

    [Fact]
    public void The_opponents_keep_to_the_configured_ratings_and_the_starter_rules_teams()
    {
        var session = world.Start("""
            { "starter_club": { "first_team": 0, "last_team": 29 },
              "blaze": { "card_house": { "squad_battles": { "opponent_overall_min": 70, "opponent_overall_max": 73 } } } }
            """);
        var players = world.Pool.ToDictionary(p => (long)p.GameId);

        Assert.All(
            Listed(session).SelectMany(o => Players(Squad(session, o))),
            id =>
            {
                Assert.InRange(players[id].Overall!.Value, 70, 73);
                Assert.InRange(players[id].Team, 0, 29);
            });
    }

    [Fact]
    public void Without_a_catalog_no_opponent_is_listed_or_returned()
    {
        var session = new CatalogWorld.Session("{}", null, world.Store);

        Assert.False(session.Send(UserState).Handled);
        Assert.False(session.Send(SquadLoad, Ask(2000000101, 11)).Handled);
    }

    [Theory]
    [InlineData(UserState)]
    [InlineData(SquadLoad)]
    public void A_catalog_with_too_few_players_fails_the_request_and_never_gives_a_short_team(ushort command)
    {
        world.Rewrite(MadeUpCatalog.Pool(2));

        AssertError(world.Start().Send(command, Ask(2000000101, 11)), 1);
    }

    private static List<TdfStruct> Listed(CatalogWorld.Session session) =>
        Messages(session.Send(UserState).Body(), "MYBT");

    private static TdfStruct Squad(CatalogWorld.Session session, TdfStruct opponent, long seasonNumbers = 0) =>
        session.Send(
            SquadLoad, Ask(Number(opponent, "OPPO"), Number(opponent, "POOL"), seasonNumbers)).Body();

    // The request the game sends for an opponent (R-036 section 2).
    private static TdfStruct Ask(long user, long pool, long seasonNumbers = 0) =>
        new([Field("SQID", pool), Field("SSON", seasonNumbers), Field("TYPE", 1), Field("UID", user)]);

    private static List<long> Players(TdfStruct squad) => Messages(squad, "PLRS").Select(c => Number(c, "DBID")).ToList();

    private static byte[] Bytes(TdfStruct body) => TdfEncoder.Encode(body);

    private static string SquadBattles(string settings) =>
        $$"""{ "blaze": { "card_house": { "squad_battles": { {{settings}} } } } }""";

    private static void AssertError(Dispatched result, int code)
    {
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
        Assert.Equal(0, reply.Body.Length);
        Assert.Equal(code, Number(TdfDecoder.Decode(reply.Metadata.Span), "ERRC"));
    }

    private static TdfField Field(string tag, long value) => new(tag, new TdfInteger(value));

    private static void AssertTags(TdfStruct message, params string[] tags) =>
        Assert.Equal(tags.Order(StringComparer.Ordinal), message.Fields.Select(f => f.Tag).Order(StringComparer.Ordinal));

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static List<TdfStruct> Messages(TdfStruct message, string tag) =>
        Assert.IsType<TdfList>(Value(message, tag)).Items.Select(i => Assert.IsType<TdfStruct>(i)).ToList();

    private static List<long> Integers(TdfStruct message, string tag) =>
        Assert.IsType<TdfList>(Value(message, tag)).Items.Select(i => Assert.IsType<TdfInteger>(i).Value).ToList();
}
