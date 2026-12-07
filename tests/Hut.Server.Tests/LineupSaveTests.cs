using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Lineups;
using Hut.Data;
using Microsoft.Data.Sqlite;

namespace Hut.Server.Tests;

/// <summary>
/// The lineup save (CardHouse 708, T-121, R-037 sections 3 to 5): the request as the game sends it
/// is checked, stored in one transaction and answered with the saved squad; a refused one changes
/// nothing. Every player and value here is made up.
/// </summary>
public sealed class LineupSaveTests : IDisposable
{
    private const ushort SquadLoad = 707;
    private const ushort SquadSave = 708;
    private const int StrategyValues = 182;

    private static readonly long User = HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Login.BlazeId;

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Fact]
    public void A_save_is_stored_and_the_next_load_after_a_restart_gives_it_back_with_its_values()
    {
        var session = world.Created();
        var positions = Swapped(world.Store.Load()!.ActiveLineup.Positions, 0, 3);
        var card = positions[0];

        var reply = session.Send(SquadSave, Save(1, positions, With(
            ("STGY", Strategies(5)),
            ("ABTY", Abilities(card)),
            ("AUCT", new TdfInteger(4)),
            ("AUGH", new TdfInteger(5)),
            ("AUTM", new TdfInteger(6))))).Body();

        // A server start of its own: only what is on disk counts.
        var next = world.Start(store: ClubStore.Open(world.ClubPath)).Send(SquadLoad).Body();
        Assert.Equal(positions, Sent(next));
        Assert.Equal((4L, 5L, 6L), (Number(next, "AUCT"), Number(next, "AUGH"), Number(next, "AUTM")));
        Assert.Equal(Bytes("STGY", Strategies(5)), Bytes("STGY", Value(next, "STGY")));
        Assert.Equal(Bytes("ABTY", Abilities(card)), Bytes("ABTY", Value(next, "ABTY")));
        // The reply to the save is read as a squad reply (R-037 section 4).
        Assert.Equal(TdfEncoder.Encode(next).ToArray(), TdfEncoder.Encode(reply).ToArray());
        Assert.Equal((1L, 1L), (Number(reply, "ACTV"), Number(reply, "SQID")));
    }

    [Fact]
    public void Empty_positions_and_repeated_cards_are_accepted()
    {
        var session = world.Created();
        var positions = new long[LineupShape.Positions];
        positions[1] = 2;
        positions[20] = 2;

        var reply = session.Send(SquadSave, Save(1, positions)).Body();

        Assert.Equal(positions, Sent(reply));
        Assert.Equal(positions, world.Store.Load()!.ActiveLineup.Positions);
    }

    // The game refuses to add a player the squad reply lists as "already an active player" of the
    // lineup (run of T-121), so a removed card must not be listed, or it could not come back.
    [Fact]
    public void The_squad_lists_the_cards_of_its_lineup_only_so_that_a_removed_one_can_be_added_again()
    {
        var session = world.Created();
        var positions = world.Store.Load()!.ActiveLineup.Positions;
        var removed = positions[12];
        var without = positions.Select(card => card == removed ? 0 : card).ToList();

        var reply = session.Send(SquadSave, Save(1, without)).Body();

        Assert.Equal(without.Where(c => c != 0).Distinct().Order(), Listed(reply));
        Assert.DoesNotContain(removed, Listed(reply));
        var logo = Number(reply, "LOGO");

        // Added again, it is listed again, and the team's logo never changed with the lineup.
        var back = session.Send(SquadSave, Save(1, positions)).Body();

        Assert.Contains(removed, Listed(back));
        Assert.Equal(logo, Number(back, "LOGO"));
    }

    private static List<long> Listed(TdfStruct body) => Assert.IsType<TdfList>(Value(body, "PLRS")).Items
        .Select(c => Number(Assert.IsType<TdfStruct>(c), "CID"))
        .ToList();

    [Fact]
    public void A_lineup_with_every_position_empty_is_accepted()
    {
        var session = world.Created();
        var positions = new long[LineupShape.Positions];

        Assert.Equal(positions, Sent(session.Send(SquadSave, Save(1, positions)).Body()));
        Assert.Equal(positions, world.Store.Load()!.ActiveLineup.Positions);
    }

    [Fact]
    public void A_value_the_next_save_does_not_send_is_no_longer_kept()
    {
        var session = world.Created();
        var positions = world.Store.Load()!.ActiveLineup.Positions;
        session.Send(SquadSave, Save(1, positions, With(("ABTY", Abilities(positions[0])))));

        var reply = session.Send(SquadSave, Save(1, positions)).Body();

        Assert.DoesNotContain(reply.Fields, f => f.Tag == "ABTY");
        Assert.Null(world.Store.Load()!.ActiveLineup.Values.Abilities);
    }

    [Fact]
    public void A_save_of_a_lineup_that_is_not_active_leaves_the_active_one_alone()
    {
        var session = world.Created();
        var first = world.Store.Load()!.ActiveLineup.Positions;
        var id = world.Store.AddLineup("Second", first, LineupValues.None, activate: false);
        var positions = Swapped(first, 0, 3);

        var reply = session.Send(SquadSave, Save(id, positions)).Body();

        Assert.Equal((id, 0L), (Number(reply, "SQID"), Number(reply, "ACTV")));
        var club = world.Store.Load()!;
        Assert.Equal(first, club.ActiveLineup.Positions);
        Assert.Equal(positions, club.Lineups.Single(l => l.Id == id).Positions);
    }

    public static TheoryData<string> RefusedSaves => new(
        "a card the club does not own", "a negative card number", "74 positions", "76 positions", "no positions",
        "positions that are not numbers", "an unknown lineup", "lineup 0", "another squad type",
        "a head coach", "abilities of a card the club does not own", "abilities that are not a map",
        "another user");

    [Theory]
    [MemberData(nameof(RefusedSaves))]
    public void A_refused_save_gets_the_error_of_the_settings_and_changes_nothing(string what)
    {
        var session = world.Created("""{ "blaze": { "card_house": { "lineup_refusal_error_code": 9 } } }""");
        var positions = world.Store.Load()!.ActiveLineup.Positions;
        session.Send(SquadSave, Save(1, positions, With(("AUGH", new TdfInteger(5)))));
        var before = Stored();
        var changed = Swapped(positions, 0, 3);

        var request = what switch
        {
            "a card the club does not own" => Save(1, Put(changed, 74, 21)),
            "a negative card number" => Save(1, Put(changed, 74, -1)),
            "74 positions" => Save(1, changed.Take(74).ToList()),
            "76 positions" => Save(1, [.. changed, 0]),
            "no positions" => Without(Save(1, changed), "LNS"),
            "positions that are not numbers" => Replace(
                Save(1, changed), "LNS", new TdfList(TdfType.Text, [new TdfText("1")])),
            "an unknown lineup" => Save(99, changed),
            "lineup 0" => Save(0, changed),
            "another squad type" => Replace(Save(1, changed), "TYPE", new TdfInteger(2)),
            "a head coach" => Replace(Save(1, changed), "MNGR", new TdfInteger(1)),
            "abilities of a card the club does not own" => Save(1, changed, With(("ABTY", Abilities(21)))),
            "abilities that are not a map" => Save(1, changed, With(("ABTY", new TdfInteger(1)))),
            "another user" => Replace(Save(1, changed), "UID", new TdfInteger(User + 1)),
            _ => throw new ArgumentOutOfRangeException(nameof(what)),
        };

        var answer = session.Send(SquadSave, request);

        Assert.True(answer.Handled);
        Assert.Equal(9, ErrorCode(answer));
        Assert.Equal(before, Stored());
    }

    [Fact]
    public void A_save_that_fails_while_it_is_written_changes_nothing()
    {
        var session = world.Created();
        var positions = world.Store.Load()!.ActiveLineup.Positions;
        var before = Stored();
        using (var connection = new SqliteConnection($"Data Source={world.ClubPath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            // The write fails halfway through the positions.
            command.CommandText = "CREATE TRIGGER half BEFORE INSERT ON lineup_slot WHEN NEW.slot = 40 "
                + "BEGIN SELECT RAISE(ABORT, 'made to fail'); END";
            command.ExecuteNonQuery();
        }

        var answer = session.Send(SquadSave, Save(1, Swapped(positions, 0, 3), With(("AUGH", new TdfInteger(5)))));

        Assert.NotEqual(0, ErrorCode(answer));
        Assert.Equal(before, Stored());
    }

    // A save with its positions and an action's flag besides is no form the game was seen to send
    // (R-037 section 3; the actions: ManageLineupsTests): it may not pass as a save.
    [Theory]
    [InlineData("NEWS")]
    [InlineData("COPY")]
    [InlineData("MACT")]
    public void A_save_that_also_asks_for_a_lineup_action_is_refused(string flag)
    {
        var session = world.Created();
        var before = Stored();
        var changed = Swapped(world.Store.Load()!.ActiveLineup.Positions, 0, 3);

        var answer = session.Send(SquadSave, Replace(Save(1, changed), flag, new TdfInteger(1)));

        Assert.Equal(1, ErrorCode(answer));
        Assert.Equal(before, Stored());
    }

    [Fact]
    public void A_save_without_a_club_is_not_answered()
    {
        var answer = world.Start().Send(SquadSave, Save(1, new long[LineupShape.Positions]));

        Assert.False(answer.Handled);
        Assert.Null(world.Store.Load());
    }

    // T-134, R-041 section 4: the game's own start is all zeros, and its Strategies screen then
    // cannot be left. A lineup that never saved strategy values is sent our own set.
    [Fact]
    public void A_lineup_that_never_saved_strategy_values_is_sent_the_placeholder_set()
    {
        var session = world.Created();

        var values = Strategy(session.Send(SquadLoad).Body());

        Assert.Equal(StrategyValues, values.Count);
        Assert.Equal(LineupShape.PlaceholderStrategies, values);
        // Distinct roles: the four Finisher places are no longer the Distributor's 0.
        Assert.Equal([1L, 1L, 2L, 2L], new[] { 127, 141, 156, 171 }.Select(n => values[n]));
        Assert.Null(world.Store.Load()!.ActiveLineup.Values.Strategies);
    }

    [Fact]
    public void The_set_sent_to_a_lineup_without_strategy_values_is_the_one_in_the_settings()
    {
        var made = string.Join(",", Enumerable.Range(0, StrategyValues).Select(n => n % 5));
        var session = world.Created($$"""{ "blaze": { "card_house": { "default_strategies": [{{made}}] } } }""");

        Assert.Equal(Enumerable.Range(0, StrategyValues).Select(n => (long)(n % 5)), Strategy(session.Send(SquadLoad).Body()));
    }

    [Fact]
    public void Saved_strategy_values_are_sent_as_received_not_replaced_by_the_set()
    {
        var session = world.Created();
        var positions = world.Store.Load()!.ActiveLineup.Positions;
        var own = new TdfList(
            TdfType.Integer, Enumerable.Range(0, StrategyValues).Select(n => (TdfValue)new TdfInteger(n % 7)).ToList());

        session.Send(SquadSave, Save(1, positions, With(("STGY", own))));

        var next = world.Start(store: ClubStore.Open(world.ClubPath)).Send(SquadLoad).Body();
        Assert.Equal(Enumerable.Range(0, StrategyValues).Select(n => (long)(n % 7)), Strategy(next));
    }

    // T-138 (R-045): a lineup saved with the old all-zero faceoff spots is sent with a player for
    // each spot; what the player chose goes back unchanged, and the stored values are not rewritten.
    [Fact]
    public void Saved_faceoff_spots_that_are_all_zero_are_repaired_when_sent()
    {
        var session = world.Created();
        var positions = world.Store.Load()!.ActiveLineup.Positions;
        var sent = new long[StrategyValues];
        sent[75] = 1;
        // The second penalty kill line has an order of the player's own.
        (sent[102], sent[104], sent[103], sent[105]) = (1, 0, 3, 2);
        var own = new TdfList(TdfType.Integer, sent.Select(v => (TdfValue)new TdfInteger(v)).ToList());
        session.Send(SquadSave, Save(1, positions, With(("STGY", own))));
        var stored = world.Store.Load()!.ActiveLineup.Values.Strategies;

        var values = Strategy(world.Start(store: ClubStore.Open(world.ClubPath)).Send(SquadLoad).Body());

        Assert.Equal([0L, 1, 2, 3], new[] { 95, 97, 96, 98 }.Select(n => values[n]));
        Assert.Equal([1L, 0, 3, 2], new[] { 102, 104, 103, 105 }.Select(n => values[n]));
        Assert.Equal(1, values[75]);
        Assert.Equal(stored, world.Store.Load()!.ActiveLineup.Values.Strategies);
    }

    // A list of the wrong length is refused with the lineup refusal error and nothing changes.
    [Theory]
    [InlineData(0)]
    [InlineData(181)]
    [InlineData(183)]
    public void A_save_with_a_strategy_list_of_another_length_is_refused_and_changes_nothing(int length)
    {
        var session = world.Created();
        var before = Stored();
        var changed = Swapped(world.Store.Load()!.ActiveLineup.Positions, 0, 3);
        var list = new TdfList(
            TdfType.Integer, Enumerable.Repeat((TdfValue)new TdfInteger(1), length).ToList());

        var answer = session.Send(SquadSave, Save(1, changed, With(("STGY", list))));

        Assert.Equal(1, ErrorCode(answer));
        Assert.Equal(before, Stored());
    }

    [Fact]
    public void A_strategy_field_that_is_no_list_of_numbers_is_refused_and_changes_nothing()
    {
        var session = world.Created();
        var before = Stored();
        var positions = world.Store.Load()!.ActiveLineup.Positions;

        Assert.Equal(1, ErrorCode(session.Send(SquadSave, Save(1, positions, With(("STGY", new TdfInteger(3)))))));
        Assert.Equal(before, Stored());
    }

    [Fact]
    public void A_new_lineup_with_a_strategy_list_of_another_length_is_refused()
    {
        var session = world.Created();
        var before = Stored();
        var positions = world.Store.Load()!.ActiveLineup.Positions;
        var request = Replace(Replace(Save(0, positions, With(("STGY", ShortStrategies()))), "NEWS", new TdfInteger(1)),
            "NAME", new TdfText("Second"));

        Assert.Equal(1, ErrorCode(session.Send(SquadSave, request)));
        Assert.Equal(before, Stored());
    }

    private static List<long> Strategy(TdfStruct body) => Assert.IsType<TdfList>(Value(body, "STGY")).Items
        .Select(i => Assert.IsType<TdfInteger>(i).Value)
        .ToList();

    // The request as the game sends it when an edited lineup is saved (R-037 section 3).
    private static TdfStruct Save(long squad, IReadOnlyList<long> positions, params TdfField[] values)
    {
        List<TdfField> fields =
        [
            new("AUCT", new TdfInteger(0)),
            new("AUGH", new TdfInteger(0)),
            new("AUTM", new TdfInteger(0)),
            new("COPY", new TdfInteger(0)),
            new("LNS", new TdfList(TdfType.Integer, positions.Select(p => (TdfValue)new TdfInteger(p)).ToList())),
            new("MACT", new TdfInteger(0)),
            new("MNGR", new TdfInteger(0)),
            new("NAME", new TdfText("")),
            new("NEWS", new TdfInteger(0)),
            new("SQID", new TdfInteger(squad)),
            new("STGY", Strategies(0)),
            new("TYPE", new TdfInteger(0)),
            new("UID", new TdfInteger(User)),
        ];
        fields.RemoveAll(f => values.Any(v => v.Tag == f.Tag));
        return new TdfStruct(fields.Concat(values).OrderBy(f => f.Tag, StringComparer.Ordinal).ToList());
    }

    private static TdfField[] With(params (string Tag, TdfValue Value)[] values) =>
        values.Select(v => new TdfField(v.Tag, v.Value)).ToArray();

    private static TdfList ShortStrategies() => new(
        TdfType.Integer, Enumerable.Repeat((TdfValue)new TdfInteger(1), 10).ToList());

    private static TdfList Strategies(int value) => new(
        TdfType.Integer, Enumerable.Repeat((TdfValue)new TdfInteger(value), StrategyValues).ToList());

    // The binary's form of the activations: a card number to a list of ABID, COST and TYPE (code).
    private static TdfMap Abilities(long card) => new(
        TdfType.Integer,
        TdfType.List,
        [(new TdfInteger(card), new TdfList(TdfType.Message,
            [new TdfStruct([new TdfField("ABID", new TdfInteger(1)), new TdfField("COST", new TdfInteger(2)),
                new TdfField("TYPE", new TdfInteger(0))])]))]);

    private static TdfStruct Without(TdfStruct request, string tag) =>
        new(request.Fields.Where(f => f.Tag != tag).ToList());

    private static TdfStruct Replace(TdfStruct request, string tag, TdfValue value) =>
        new(request.Fields.Select(f => f.Tag == tag ? new TdfField(tag, value) : f).ToList());

    private static List<long> Swapped(IReadOnlyList<long> positions, int one, int other)
    {
        var swapped = positions.ToList();
        (swapped[one], swapped[other]) = (swapped[other], swapped[one]);
        Assert.NotEqual(positions, swapped);
        return swapped;
    }

    private static List<long> Put(IReadOnlyList<long> positions, int at, long card)
    {
        var changed = positions.ToList();
        changed[at] = card;
        return changed;
    }

    // Every lineup with its positions and kept values, as one text.
    private string Stored() => string.Join("\n", world.Store.Load()!.Lineups.Select(l =>
        $"{l.Id} {l.IsActive} {string.Join(",", l.Positions)} {Hex(l.Values.Strategies)} {Hex(l.Values.Abilities)} "
        + $"{Hex(l.Values.AudioCity)} {Hex(l.Values.GoalHorn)} {Hex(l.Values.AudioTeam)}"));

    private static string Hex(byte[]? bytes) => bytes is null ? "-" : Convert.ToHexString(bytes);

    private static byte[] Bytes(string tag, TdfValue value) => LineupFields.Pack(new TdfField(tag, value));

    private static int ErrorCode(Dispatched answer)
    {
        Assert.Equal(FrameKind.ErrorReply, answer.Reply!.Kind);
        return (int)Number(TdfDecoder.Decode(answer.Reply.Metadata.Span), "ERRC");
    }

    private static List<long> Sent(TdfStruct body) => Assert.IsType<TdfList>(Value(body, "LN")).Items
        .Select(Assert.IsType<TdfStruct>)
        .OrderBy(l => Number(l, "LT")).ThenBy(l => Number(l, "LI"))
        .SelectMany(l => Assert.IsType<TdfList>(Value(l, "CDS")).Items.Select(i => Assert.IsType<TdfInteger>(i).Value))
        .ToList();

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;
}
