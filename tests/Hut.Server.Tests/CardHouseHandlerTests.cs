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

    [Theory]
    [InlineData(CardHouseHandlers.GetStockInfo)]
    [InlineData(CardHouseHandlers.GetCardEnhancementInfo)]
    public void The_stock_and_enhancement_requests_get_an_empty_success(ushort command)
    {
        var result = Dispatch("{}", command);

        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.Reply, reply.Kind);
        Assert.Equal((CardHouseHandlers.Component, command, 9), (reply.Component, reply.Command, (int)reply.MessageNumber));
        Assert.Equal(0, reply.Body.Length);
        Assert.Equal(0, reply.Metadata.Length);
    }

    [Theory]
    [InlineData(104)] // gamerGetInfo
    [InlineData(301)] // deckInfo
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

    private static Dispatched Dispatch(string settings, ushort command)
    {
        var config = HutConfig.Parse(settings, Path.GetTempPath()).Blaze;
        return new Dispatcher(config, CardHouseHandlers.Create(config))
            .Dispatch(new Frame(CardHouseHandlers.Component, command, 9, FrameKind.Request));
    }
}
