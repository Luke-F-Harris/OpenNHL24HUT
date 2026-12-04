using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server.Tests;

/// <summary>
/// The replies the game needs between choosing a match and creating the game group (T-114, R-036
/// sections 2 and 3, R-037): CardHouse 1022 specialAbilityCalculation and 908 trnmntEligibility, and
/// GameSetup 2072/10 getOnlineGameSetupConfig. Each reply holds the fields R-036 reports as accepted.
/// No saved club and no catalog are needed.
/// </summary>
public sealed class MatchSetupTests
{
    private const ushort CardHouse = 2148;
    private const ushort Eligibility = 908;
    private const ushort Abilities = 1022;
    private const ushort GameSetup = 2072;
    private const ushort SetupConfig = 10;

    // GameType PLAY_CPU (R-010, the binary's value list).
    private const long PlayCpu = 1;

    [Theory]
    [InlineData(7L, 0L)]
    [InlineData(2000000001L, 3L)]
    public void The_ability_calculation_answers_for_the_asked_user_and_squad(long user, long squad)
    {
        var body = Send(CardHouse, Abilities, AbilityRequest(user, squad)).Body();

        AssertTags(body, "AACD", "APLM", "CUAP", "HATA", "SQID", "UID");
        Assert.Equal((user, squad), (Number(body, "UID"), Number(body, "SQID")));
        // AUTO_ACTIVATE_NOTHING_CHANGED, nothing to activate, no points used.
        Assert.Equal((1, 0, 0, 0), (Number(body, "AACD"), Number(body, "APLM"), Number(body, "CUAP"), Number(body, "HATA")));
    }

    [Fact]
    public void The_ability_point_limit_comes_from_the_settings()
    {
        var body = Send(CardHouse, Abilities, AbilityRequest(7, 0), Setup("\"ability_point_limit\": 12")).Body();

        Assert.Equal(12, Number(body, "APLM"));
    }

    [Theory]
    // Squad Battles and Rivals (R-036 sections 2 and 3).
    [InlineData(72L, 0L)]
    [InlineData(73L, 0L)]
    [InlineData(73L, 5L)]
    public void The_eligibility_check_lets_the_asked_match_go_on(long mode, long tournament)
    {
        var body = Send(CardHouse, Eligibility, EligibilityRequest(mode, tournament)).Body();

        AssertTags(body, "CAPT", "ELBL", "MESG", "TID");
        Assert.Equal((1, 0, tournament), (Number(body, "ELBL"), Number(body, "CAPT"), Number(body, "TID")));
        Assert.Equal("", Text(body, "MESG"));
    }

    [Theory]
    [InlineData(32L)]
    [InlineData(83L)]
    [InlineData(null)]
    public void The_eligibility_of_another_mode_is_left_to_the_default_reply(long? mode)
    {
        AssertUnanswered(Send(CardHouse, Eligibility, EligibilityRequest(mode, 0)));
    }

    [Theory]
    // Squad Battles 64 and Rivals 67 (R-036 sections 2 and 3).
    [InlineData(64L)]
    [InlineData(67L)]
    public void The_setup_configuration_holds_the_fields_of_the_working_runs(long mode)
    {
        var body = Send(GameSetup, SetupConfig, SetupRequest(mode)).Body();

        AssertTags(
            body, "GSOT", "OCFG", "OCTC", "OGCM", "OGNP", "OMCO", "OMCS", "OMLC", "OMRG", "OOGS", "OPSE", "OPSV",
            "ORDR", "OSTM", "OTMD", "OTMP", "OTMR", "OUSS", "OUTC", "OUTD", "SGMM");
        // Milliseconds (R-039 section 3, T-128).
        Assert.Equal(30000, Number(body, "GSOT"));
        Assert.Equal(("HUTLOCAL", "HUTLOCAL", ""), (Text(body, "OGNP"), Text(body, "OTMP"), Text(body, "OTMD")));
        // R-042 section 2: an offline setup (OOGS), in which nobody has to be ready or required.
        Assert.Equal((1, 1, 0, 0), (Number(body, "OOGS"), Number(body, "OUTD"), Number(body, "ORDR"), Number(body, "OTMR")));
        Assert.Equal(0, Number(Message(body, "OCFG"), "OENA"));
        foreach (var tag in new[] { "OPSE", "OPSV" })
        {
            var positions = Assert.IsType<TdfList>(Value(body, tag));
            Assert.Equal(TdfType.Integer, positions.ElementType);
            Assert.Equal([0L, 1, 2, 3, 4, 5], positions.Items.Select(p => Assert.IsType<TdfInteger>(p).Value));
        }

        foreach (var tag in new[] { "OUTC", "OCTC" })
        {
            var team = Message(body, tag);
            AssertTags(team, "TEIN", "TELI", "TESL", "TEST");
            Assert.Equal((0, 1, 0, 1), (Number(team, "TEIN"), Number(team, "TELI"), Number(team, "TESL"), Number(team, "TEST")));
        }

        var timers = Assert.IsType<TdfMap>(Value(body, "OSTM"));
        Assert.Equal((TdfType.Integer, TdfType.Message), (timers.KeyType, timers.ValueType));
        Assert.Empty(timers.Entries);
    }

    // REQ-054: nothing but a match against the computer, for the one user.
    [Theory]
    [InlineData(64L, "")]
    [InlineData(67L, "")]
    [InlineData(64L, "\"operation_timeout\": 90, \"group_name\": \"Other\"")]
    public void The_setup_configuration_offers_only_play_against_the_cpu_for_one_user(long mode, string settings)
    {
        var body = Send(GameSetup, SetupConfig, SetupRequest(mode), Setup(settings)).Body();

        var types = Assert.IsType<TdfMap>(Value(body, "OGCM"));
        Assert.Equal((TdfType.Integer, TdfType.Message), (types.KeyType, types.ValueType));
        var (key, value) = Assert.Single(types.Entries);
        Assert.Equal(PlayCpu, Assert.IsType<TdfInteger>(key).Value);
        var cpu = Assert.IsType<TdfStruct>(value);
        AssertTags(cpu, "GISS", "GMCL", "GMCO", "GPME", "PGTK", "SGCL", "SGCO");
        // One client with one controller, on a single side.
        Assert.Equal((1, 1, 1), (Number(cpu, "GISS"), Number(cpu, "GMCL"), Number(cpu, "GMCO")));
        Assert.Equal((1, 1, 0), (Number(cpu, "SGCL"), Number(cpu, "SGCO"), Number(cpu, "GPME")));
        Assert.Empty(Assert.IsType<TdfList>(Value(cpu, "PGTK")).Items);
        // One controller, one needed user and one needed for the group.
        Assert.All(["OMCO", "OMCS", "OMLC", "OMRG"], tag => Assert.Equal(1, Number(body, tag)));
        // NO_SETUP_MATCHMAKING, and no side slots.
        Assert.Equal((0, 0), (Number(body, "SGMM"), Number(body, "OUSS")));
    }

    [Fact]
    public void The_setup_settings_flow_into_the_configuration()
    {
        var body = Send(
            GameSetup,
            SetupConfig,
            SetupRequest(81),
            Setup("\"setup_modes\": [81], \"group_name\": \"Made-up group\", \"template_name\": \"Made-up template\", \"operation_timeout\": 45"))
            .Body();

        Assert.Equal(("Made-up group", "Made-up template"), (Text(body, "OGNP"), Text(body, "OTMP")));
        Assert.Equal(45, Number(body, "GSOT"));
    }

    [Theory]
    [InlineData(81L)]
    [InlineData(0L)]
    [InlineData(null)]
    public void The_setup_of_another_mode_is_left_to_the_default_reply(long? mode)
    {
        AssertUnanswered(Send(GameSetup, SetupConfig, SetupRequest(mode)));
    }

    [Fact]
    public void A_game_mode_added_in_the_settings_is_answered()
    {
        var body = Send(CardHouse, Eligibility, EligibilityRequest(83, 0), Setup("\"game_modes\": [83]")).Body();

        Assert.Equal(1, Number(body, "ELBL"));
    }

    private static Dispatched Send(ushort component, ushort command, TdfStruct body, string settings = "{}")
    {
        var config = HutConfig.Parse(settings, Path.GetTempPath());
        var dispatcher = new Dispatcher(
            config.Blaze,
            CardHouseHandlers.Create(config.Blaze).Concat(GameSetupHandlers.Create(config.Blaze)).ToDictionary());
        return dispatcher.Dispatch(new Frame(component, command, 9, FrameKind.Request) { Body = TdfEncoder.Encode(body) });
    }

    private static string Setup(string settings) => $$"""{ "blaze": { "match_setup": { {{settings}} } } }""";

    // The fields of the requests the runs logged (R-036, R-037).
    private static TdfStruct AbilityRequest(long user, long squad) => new(
    [
        Field("HDCH", 0),
        new TdfField("LNS", new TdfList(TdfType.Integer, Enumerable.Range(0, 75).Select(n => (TdfValue)new TdfInteger(n % 20)).ToList())),
        Field("SQID", squad),
        Field("UID", user),
    ]);

    private static TdfStruct EligibilityRequest(long? mode, long tournament)
    {
        List<TdfField> fields = [Field("RID", -1), Field("SID", -1), Field("TID", tournament), Field("UID", 7)];
        if (mode is { } m)
        {
            fields.Insert(0, Field("GMOD", m));
        }

        return new TdfStruct(fields);
    }

    private static TdfStruct SetupRequest(long? mode) => new(mode is { } m ? [Field("GSGT", m)] : []);

    private static void AssertUnanswered(Dispatched result)
    {
        Assert.False(result.Handled);
        Assert.Equal(FrameKind.ErrorReply, Assert.IsType<Frame>(result.Reply).Kind);
    }

    private static TdfField Field(string tag, long value) => new(tag, new TdfInteger(value));

    private static void AssertTags(TdfStruct message, params string[] tags) =>
        Assert.Equal(tags.Order(StringComparer.Ordinal), message.Fields.Select(f => f.Tag).Order(StringComparer.Ordinal));

    private static TdfValue Value(TdfStruct message, string tag) =>
        Assert.Single(message.Fields, f => f.Tag == tag).Value;

    private static long Number(TdfStruct message, string tag) => Assert.IsType<TdfInteger>(Value(message, tag)).Value;

    private static string Text(TdfStruct message, string tag) => Assert.IsType<TdfText>(Value(message, tag)).Value;

    private static TdfStruct Message(TdfStruct message, string tag) => Assert.IsType<TdfStruct>(Value(message, tag));
}
