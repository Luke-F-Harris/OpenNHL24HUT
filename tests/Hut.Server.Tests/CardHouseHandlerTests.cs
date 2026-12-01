using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server.Tests;

public sealed class CardHouseHandlerTests
{
    // R-027: CARDHOUSE_ERR_NO_PLAYER_INFO, which the game takes as "no team yet".
    private const int NoPlayerInfo = 67684;

    [Fact]
    public void The_card_login_is_refused_as_a_player_without_a_team()
    {
        var result = Dispatch("{}", CardHouseHandlers.Login);

        Assert.True(result.Handled);
        AssertError(result, CardHouseHandlers.Login, NoPlayerInfo);
    }

    [Fact]
    public void The_card_login_is_refused_with_the_configured_number()
    {
        var result = Dispatch(
            """{ "blaze": { "card_house": { "login_error_code": 460900 } } }""", CardHouseHandlers.Login);

        AssertError(result, CardHouseHandlers.Login, 460900);
    }

    [Fact]
    public void The_team_creation_login_gets_an_empty_success() =>
        // R-028 section 3: "Open starter pack" sends the same command with createPlayer 1.
        AssertEmptySuccess(
            Dispatch("{}", CardHouseHandlers.Login, CreatePlayer(1)), CardHouseHandlers.Login);

    [Fact]
    public void The_login_without_team_creation_keeps_the_configured_number() =>
        AssertError(
            Dispatch(
                """{ "blaze": { "card_house": { "login_error_code": 460900 } } }""",
                CardHouseHandlers.Login,
                CreatePlayer(0)),
            CardHouseHandlers.Login,
            460900);

    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    public void Only_createPlayer_1_creates_a_team(long value) =>
        AssertError(
            Dispatch("{}", CardHouseHandlers.Login, CreatePlayer(value)), CardHouseHandlers.Login, NoPlayerInfo);

    [Fact]
    public void A_createPlayer_that_is_not_a_number_does_not_create_a_team() =>
        AssertError(
            Dispatch("{}", CardHouseHandlers.Login, new TdfStruct([new TdfField("CP", new TdfText("1"))])),
            CardHouseHandlers.Login,
            NoPlayerInfo);

    [Fact]
    public void Creating_a_team_saves_nothing_and_the_next_entry_finds_none()
    {
        var config = HutConfig.Parse("{}", Path.GetTempPath()).Blaze;
        var dispatcher = new Dispatcher(config, CardHouseHandlers.Create(config));

        dispatcher.Dispatch(Request(CardHouseHandlers.Login, CreatePlayer(1)));
        var next = dispatcher.Dispatch(Request(CardHouseHandlers.Login, CreatePlayer(0)));

        AssertError(next, CardHouseHandlers.Login, NoPlayerInfo);
    }

    [Theory]
    [InlineData(CardHouseHandlers.GetStockInfo)]
    [InlineData(CardHouseHandlers.GetCardEnhancementInfo)]
    public void The_stock_and_enhancement_requests_get_an_empty_success(ushort command) =>
        AssertEmptySuccess(Dispatch("{}", command), command);

    [Theory]
    [InlineData(104)] // gamerGetInfo
    [InlineData(301)] // deckInfo
    [InlineData(401)] // createPack
    [InlineData(707)] // SquadLoad
    public void Other_card_requests_are_not_handled(ushort command) =>
        // R-027: their replies were not studied, so none is made up.
        Assert.False(Dispatch("{}", command).Handled);

    [Fact]
    public void The_project_file_holds_the_card_login_number_with_a_comment_citing_R027()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");
        var lines = File.ReadAllLines(path).Select(l => l.Trim()).ToList();
        var at = lines.FindIndex(l => l.StartsWith("\"login_error_code\"", StringComparison.Ordinal));
        Assert.True(at > 0, "login_error_code is not in the file.");
        var comment = lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal));

        Assert.Contains(comment, l => l.Contains("R-027", StringComparison.Ordinal));
        Assert.Equal(NoPlayerInfo, HutConfig.Load(path).Blaze.CardHouseLoginErrorCode);
    }

    private static void AssertError(Dispatched result, ushort command, int code)
    {
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
        Assert.Equal((CardHouseHandlers.Component, command, 9), (reply.Component, reply.Command, (int)reply.MessageNumber));
        // Decoded from the reply's bytes: the number stands in the metadata (R-012).
        var field = Assert.Single(TdfDecoder.Decode(reply.Metadata.Span).Fields);
        Assert.Equal("ERRC", field.Tag);
        Assert.Equal(code, Assert.IsType<TdfInteger>(field.Value).Value);
        Assert.Equal(0, reply.Body.Length);
    }

    private static void AssertEmptySuccess(Dispatched result, ushort command)
    {
        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.Reply, reply.Kind);
        Assert.Equal((CardHouseHandlers.Component, command, 9), (reply.Component, reply.Command, (int)reply.MessageNumber));
        Assert.Equal(0, reply.Body.Length);
        Assert.Equal(0, reply.Metadata.Length);
    }

    private static TdfStruct CreatePlayer(long value) => new([new TdfField("CP", new TdfInteger(value))]);

    private static Frame Request(ushort command, TdfStruct? body = null) =>
        new(CardHouseHandlers.Component, command, 9, FrameKind.Request)
        {
            Body = body is null ? ReadOnlyMemory<byte>.Empty : TdfEncoder.Encode(body),
        };

    private static Dispatched Dispatch(string settings, ushort command, TdfStruct? body = null)
    {
        var config = HutConfig.Parse(settings, Path.GetTempPath()).Blaze;
        return new Dispatcher(config, CardHouseHandlers.Create(config)).Dispatch(Request(command, body));
    }
}
