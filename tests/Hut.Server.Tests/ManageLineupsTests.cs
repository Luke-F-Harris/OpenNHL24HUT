using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Lineups;
using Hut.Core.Strength;
using Hut.Data;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Server.Tests;

/// <summary>
/// Managing lineups (T-123, R-037 sections 2 and 3): the list (CardHouse 709), a new lineup and
/// making one active (708), renaming (710), deleting (712), Ability limits (5004), and what the
/// rest of the server then answers with the active lineup. Every player and value here is made up.
/// </summary>
public sealed class ManageLineupsTests : IDisposable
{
    private const ushort SquadLoad = 707;
    private const ushort SquadSave = 708;
    private const ushort SquadList = 709;
    private const ushort SquadRename = 710;
    private const ushort SquadDelete = 712;
    private const ushort GetSuperstars = 5004;
    private const string Refusing = """{ "blaze": { "card_house": { "lineup_refusal_error_code": 9 } } }""";

    private static readonly long User = HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Login.BlazeId;

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Fact]
    public void The_list_names_every_lineup_with_its_rating_and_says_which_is_active()
    {
        var session = world.Created();
        var second = world.Store.AddLineup("Second line", Weak(), LineupValues.None, activate: false);

        var reply = session.Send(SquadList, Mine()).Body();

        Assert.Equal(["ACTV", "SQDS"], reply.Fields.Select(f => f.Tag));
        Assert.Equal(1, Number(reply, "ACTV"));
        Assert.Equal(
            [(1L, "Main", 1L, Rating(session, 1)), (second, "Second line", 0L, Rating(session, second))],
            Listed(reply));
        Assert.NotEqual(Rating(session, 1), Rating(session, second));
        Assert.All(Items(reply, "SQDS"), s => Assert.Equal(["ATV", "RTNG", "SQID", "SQNM"], s.Fields.Select(f => f.Tag)));
    }

    [Fact]
    public void A_new_lineup_copies_the_active_one_with_its_values_becomes_active_and_is_answered_with_its_squad()
    {
        var session = world.Created();
        var positions = Swapped(world.Store.Load()!.ActiveLineup.Positions);
        var horn = LineupFields.Pack(new TdfField("AUGH", new TdfInteger(5)));
        world.Store.SaveLineup(1, positions, LineupValues.None with { GoalHorn = horn });

        var reply = session.Send(SquadSave, New("Copied", copy: 1, activate: 1)).Body();

        Assert.Equal((2L, 1L, 5L), (Number(reply, "SQID"), Number(reply, "ACTV"), Number(reply, "AUGH")));
        Assert.Equal(positions, Sent(reply));
        var club = Restarted().Load()!;
        Assert.Equal([(1L, "Main", false), (2L, "Copied", true)], club.Lineups.Select(l => (l.Id, l.Name, l.IsActive)));
        Assert.Equal(positions, club.ActiveLineup.Positions);
        Assert.Equal(horn, club.ActiveLineup.Values.GoalHorn);
    }

    // Seen only with a copy and made active (R-037); the other two choices follow the field names.
    [Fact]
    public void A_new_lineup_without_a_copy_is_empty_and_one_not_made_active_leaves_the_active_one()
    {
        var session = world.Created();

        var reply = session.Send(SquadSave, New("Empty", copy: 0, activate: 0)).Body();

        Assert.Equal((2L, 0L, 0L), (Number(reply, "SQID"), Number(reply, "ACTV"), Number(reply, "RTNG")));
        Assert.All(Sent(reply), card => Assert.Equal(0, card));
        Assert.Empty(Items(reply, "PLRS"));
        var club = world.Store.Load()!;
        Assert.Equal(1, club.ActiveLineup.Id);
        Assert.Equal(LineupValues.None, club.Lineups[1].Values);
    }

    [Fact]
    public void A_new_lineup_that_brings_its_own_positions_is_checked_and_stored_with_them()
    {
        var session = world.Created();
        var positions = Weak();

        var reply = session.Send(SquadSave, New("Own", copy: 0, activate: 1, Lines(positions))).Body();

        Assert.Equal(positions, Sent(reply));
        Assert.Equal(positions, world.Store.Load()!.ActiveLineup.Positions);
    }

    // The own squad requests of the hub and of a match's setup name no lineup number (R-039,
    // T-131), with and without the season numbers flag.
    [Fact]
    public void After_another_lineup_is_made_active_the_squad_asked_without_a_number_and_its_rating_are_that_lineup_s()
    {
        var session = world.Created();
        var strong = world.Store.Load()!.ActiveLineup.Positions;
        var weak = Weak();
        var second = world.Store.AddLineup("Second", weak, LineupValues.None, activate: false);
        var before = Number(session.Send(SquadLoad).Body(), "RTNG");

        var reply = session.Send(SquadSave, Activate(second)).Body();

        Assert.Equal((second, 1L), (Number(reply, "SQID"), Number(reply, "ACTV")));
        Assert.Equal(weak, Sent(reply));
        var next = world.Start(store: Restarted());
        foreach (var season in new[] { 0, 1 })
        {
            var squad = next.Send(SquadLoad, new TdfStruct(
                [Field("SQID", 0), Field("SSON", season), Field("TYPE", 0), Field("UID", User)])).Body();
            Assert.Equal((second, 1L), (Number(squad, "SQID"), Number(squad, "ACTV")));
            Assert.Equal(weak, Sent(squad));
            Assert.Equal(
                weak.Where(c => c != 0).Distinct().Order(), Items(squad, "PLRS").Select(c => Number(c, "CID")).Order());
            Assert.Equal(Overall(weak), Number(squad, "RTNG"));
        }

        Assert.NotEqual(before, Overall(weak));
        Assert.Equal(strong, Sent(next.Send(SquadLoad, Ask(1)).Body()));
        Assert.Equal(0, Number(next.Send(SquadLoad, Ask(1)).Body(), "ACTV"));
        Assert.Equal(second, Number(next.Send(SquadList, Mine()).Body(), "ACTV"));
        Assert.Equal(
            "Keepers",
            Text(next.Send(CardHouseHandlers.Login, CatalogWorld.Login(0, "", "")).Body(), "NAME"));
    }

    [Fact]
    public void A_lineup_is_renamed()
    {
        var session = world.Created();

        var answer = session.Send(SquadRename, Rename(1, "Renamed one"));

        Assert.True(answer.Handled);
        Assert.Equal(FrameKind.Reply, answer.Reply!.Kind);
        Assert.Equal(0, answer.Reply.Body.Length);
        var lineup = Assert.Single(Restarted().Load()!.Lineups);
        Assert.Equal(("Renamed one", true), (lineup.Name, lineup.IsActive));
    }

    [Fact]
    public void A_lineup_that_is_not_active_is_deleted()
    {
        var session = world.Created();
        var positions = world.Store.Load()!.ActiveLineup.Positions;
        var second = world.Store.AddLineup("Second", Weak(), LineupValues.None, activate: false);
        var third = world.Store.AddLineup("Third", Weak(), LineupValues.None, activate: false);

        var answer = session.Send(SquadDelete, Delete(second));

        Assert.Equal(FrameKind.Reply, answer.Reply!.Kind);
        Assert.Equal(0, answer.Reply.Body.Length);
        var club = Restarted().Load()!;
        Assert.Equal([1L, third], club.Lineups.Select(l => l.Id));
        Assert.Equal(positions, club.ActiveLineup.Positions);
        Assert.Equal([1L, third], Listed(session.Send(SquadList, Mine()).Body()).Select(l => l.Id));
        // Its number is then no lineup's: a squad load of it is refused.
        Assert.False(session.Send(SquadLoad, Ask(second)).Handled);
    }

    public static TheoryData<string> Refusals => new(
        "delete the active lineup", "delete an unknown lineup", "delete for another user",
        "rename an unknown lineup", "rename to nothing", "rename to blanks", "rename without a name",
        "rename for another user", "activate an unknown lineup", "activate lineup 0", "activate with positions",
        "activate with a copy", "a copy alone", "a new lineup with a number", "a new lineup without a name",
        "a new lineup of another type", "a new lineup with a card the club does not own",
        "a new lineup with a head coach", "a new lineup for another user", "the list for another user");

    [Theory]
    [MemberData(nameof(Refusals))]
    public void A_refused_request_gets_the_error_of_the_settings_and_changes_nothing(string what)
    {
        var session = world.Created(Refusing);
        world.Store.AddLineup("Second", Weak(), LineupValues.None, activate: false);
        var before = Stored();
        var other = User + 1;
        var strange = Weak();
        strange[74] = 99;

        var (command, request) = what switch
        {
            "delete the active lineup" => (SquadDelete, Delete(1)),
            "delete an unknown lineup" => (SquadDelete, Delete(99)),
            "delete for another user" => (SquadDelete, Replace(Delete(2), Field("UID", other))),
            "rename an unknown lineup" => (SquadRename, Rename(99, "Renamed")),
            "rename to nothing" => (SquadRename, Rename(2, "")),
            "rename to blanks" => (SquadRename, Rename(2, "     ")),
            "rename without a name" => (SquadRename, new TdfStruct([Field("SQID", 2), Field("UID", User)])),
            "rename for another user" => (SquadRename, Replace(Rename(2, "Renamed"), Field("UID", other))),
            "activate an unknown lineup" => (SquadSave, Activate(99)),
            "activate lineup 0" => (SquadSave, Activate(0)),
            "activate with positions" => (SquadSave, Replace(Activate(2), Lines(Weak()))),
            "activate with a copy" => (SquadSave, Replace(Activate(2), Field("COPY", 1))),
            "a copy alone" => (SquadSave, Replace(Replace(Activate(2), Field("COPY", 1)), Field("MACT", 0))),
            "a new lineup with a number" => (SquadSave, Replace(New("Third", 1, 1), Field("SQID", 2))),
            "a new lineup without a name" => (SquadSave, New("", 1, 1)),
            "a new lineup of another type" => (SquadSave, Replace(New("Third", 1, 1), Field("TYPE", 2))),
            "a new lineup with a card the club does not own" => (SquadSave, New("Third", 0, 1, Lines(strange))),
            "a new lineup with a head coach" => (SquadSave, Replace(New("Third", 1, 1), Field("MNGR", 1))),
            "a new lineup for another user" => (SquadSave, Replace(New("Third", 1, 1), Field("UID", other))),
            "the list for another user" => (SquadList, new TdfStruct([Field("UID", other)])),
            _ => throw new ArgumentOutOfRangeException(nameof(what)),
        };

        var answer = session.Send(command, request);

        Assert.True(answer.Handled);
        Assert.Equal(9, ErrorCode(answer));
        Assert.Equal(before, Stored());
    }

    [Theory]
    [InlineData("CREATE TRIGGER half BEFORE INSERT ON lineup_slot WHEN NEW.slot = 40")]
    [InlineData("CREATE TRIGGER half BEFORE UPDATE ON lineup WHEN NEW.is_active = 1")]
    public void A_new_lineup_that_fails_while_it_is_written_changes_nothing(string trigger)
    {
        var session = world.Created();
        var before = Stored();
        Execute(trigger + " BEGIN SELECT RAISE(ABORT, 'made to fail'); END");

        var answer = session.Send(SquadSave, New("Third", copy: 1, activate: 1));

        Assert.NotEqual(0, ErrorCode(answer));
        Assert.Equal(before, Stored());
    }

    [Fact]
    public void A_delete_that_fails_halfway_changes_nothing()
    {
        var session = world.Created();
        world.Store.AddLineup("Second", Weak(), LineupValues.None, activate: false);
        var before = Stored();
        Execute("CREATE TRIGGER half BEFORE DELETE ON lineup BEGIN SELECT RAISE(ABORT, 'made to fail'); END");

        var answer = session.Send(SquadDelete, Delete(2));

        Assert.NotEqual(0, ErrorCode(answer));
        Assert.Equal(before, Stored());
    }

    [Fact]
    public void Ability_limits_get_an_empty_success_with_or_without_a_club()
    {
        var answer = world.Start().Send(GetSuperstars);

        Assert.True(answer.Handled);
        Assert.Equal(FrameKind.Reply, answer.Reply!.Kind);
        Assert.Equal(0, answer.Reply.Body.Length);
    }

    [Theory]
    [InlineData(SquadList)]
    [InlineData(SquadRename)]
    [InlineData(SquadDelete)]
    public void Without_a_club_the_requests_are_not_answered(ushort command)
    {
        var answer = world.Start().Send(command, Rename(1, "Renamed"));

        Assert.False(answer.Handled);
        Assert.Null(world.Store.Load());
    }

    // The requests as the game sends them (R-037 sections 2 and 3).
    private static TdfStruct New(string name, long copy, long activate, params TdfField[] more) => Ordered(
    [
        Field("AUCT", 0), Field("AUGH", 0), Field("AUTM", 0), Field("COPY", copy), Field("MACT", activate),
        Field("MNGR", 0), new TdfField("NAME", new TdfText(name)), Field("NEWS", 1), Field("SQID", 0),
        Field("TYPE", 0), Field("UID", User), .. more,
    ]);

    private static TdfStruct Activate(long squad) => Ordered(
    [
        Field("AUCT", 0), Field("AUGH", 0), Field("AUTM", 0), Field("COPY", 0), Field("MACT", 1), Field("MNGR", 0),
        new TdfField("NAME", new TdfText("")), Field("NEWS", 0), Field("SQID", squad), Field("TYPE", 0),
        Field("UID", User),
    ]);

    private static TdfStruct Rename(long squad, string name) => new(
        [new TdfField("NAME", new TdfText(name)), Field("SQID", squad), Field("UID", User)]);

    private static TdfStruct Mine() => new([Field("UID", User)]);

    private static TdfStruct Delete(long squad) => new([Field("SQID", squad), Field("UID", User)]);

    private static TdfStruct Ask(long squad) => new([Field("SQID", squad), Field("TYPE", 0), Field("UID", User)]);

    private static TdfField Field(string tag, long value) => new(tag, new TdfInteger(value));

    private static TdfField Lines(IReadOnlyList<long> positions) => new(
        "LNS", new TdfList(TdfType.Integer, positions.Select(p => (TdfValue)new TdfInteger(p)).ToList()));

    private static TdfStruct Ordered(IEnumerable<TdfField> fields) =>
        new(fields.OrderBy(f => f.Tag, StringComparer.Ordinal).ToList());

    private static TdfStruct Replace(TdfStruct request, TdfField field) =>
        Ordered(request.Fields.Where(f => f.Tag != field.Tag).Append(field));

    // Two cards only: a lineup whose rating differs from the starter lineup's.
    private long[] Weak()
    {
        var cards = world.Store.Load()!.Cards.Select(c => c.Id).OrderBy(OverallOf).ThenBy(id => id).ToList();
        var positions = new long[LineupShape.Positions];
        positions[0] = cards[0];
        positions[64] = cards[1];
        return positions;
    }

    private static List<long> Swapped(IReadOnlyList<long> positions)
    {
        var swapped = positions.ToList();
        (swapped[0], swapped[3]) = (swapped[3], swapped[0]);
        Assert.NotEqual(positions, swapped);
        return swapped;
    }

    private int OverallOf(long card)
    {
        var catalogId = world.Store.Load()!.Cards.Single(c => c.Id == card).CatalogId;
        return world.Pool.Single(p => p.GameId == catalogId).Overall!.Value;
    }

    private long Overall(IReadOnlyList<long> positions) => TeamStrength.OverallOfLineup(
        positions.Select(card => card == 0 ? (int?)null : OverallOf(card)).ToList(), StrengthWeights.Default);

    private static long Rating(CatalogWorld.Session session, long squad) =>
        Number(session.Send(SquadLoad, Ask(squad)).Body(), "RTNG");

    private static List<(long Id, string Name, long Active, long Rating)> Listed(TdfStruct body) => Items(body, "SQDS")
        .Select(s => (Number(s, "SQID"), Text(s, "SQNM"), Number(s, "ATV"), Number(s, "RTNG")))
        .ToList();

    // A server start of its own: only what is on disk counts.
    private ClubStore Restarted() => ClubStore.Open(world.ClubPath);

    // Every lineup with its name, positions and kept values, as one text.
    private string Stored() => string.Join("\n", world.Store.Load()!.Lineups.Select(l =>
        $"{l.Id} {l.Name} {l.IsActive} {string.Join(",", l.Positions)} {Convert.ToHexString(l.Values.GoalHorn ?? [])}"));

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={world.ClubPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static int ErrorCode(Dispatched answer)
    {
        Assert.Equal(FrameKind.ErrorReply, answer.Reply!.Kind);
        return (int)Number(TdfDecoder.Decode(answer.Reply.Metadata.Span), "ERRC");
    }

    private static List<long> Sent(TdfStruct body) => Items(body, "LN")
        .OrderBy(l => Number(l, "LT")).ThenBy(l => Number(l, "LI"))
        .SelectMany(l => Assert.IsType<TdfList>(Value(l, "CDS")).Items.Select(i => Assert.IsType<TdfInteger>(i).Value))
        .ToList();

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static List<TdfStruct> Items(TdfStruct body, string tag) =>
        Assert.IsType<TdfList>(Value(body, tag)).Items.Select(Assert.IsType<TdfStruct>).ToList();
}
