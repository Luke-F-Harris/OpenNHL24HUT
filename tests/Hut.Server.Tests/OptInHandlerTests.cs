using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server.Tests;

public sealed class OptInHandlerTests
{
    [Fact]
    public void The_opt_in_status_is_answered_as_opted_out()
    {
        var result = Dispatch(OptInHandlers.GetStatus);

        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.Reply, reply.Kind);
        Assert.Equal(
            (OptInHandlers.Component, OptInHandlers.GetStatus, 9),
            (reply.Component, reply.Command, (int)reply.MessageNumber));
        // Decoded from the reply's bytes. R-025: STTS 2 is "opted out".
        var field = Assert.Single(TdfDecoder.Decode(reply.Body.Span).Fields);
        Assert.Equal("STTS", field.Tag);
        Assert.Equal(2, Assert.IsType<TdfInteger>(field.Value).Value);
    }

    [Theory]
    [InlineData(2)] // setStatus
    [InlineData(3)] // getLegalText
    public void The_other_opt_in_requests_are_not_handled(ushort command) =>
        // R-025: not asked once the status is "opted out", so no reply is made up for them.
        Assert.False(Dispatch(command).Handled);

    private static Dispatched Dispatch(ushort command) =>
        new Dispatcher(HutConfig.Parse("{}", Path.GetTempPath()).Blaze, OptInHandlers.Create())
            .Dispatch(new Frame(OptInHandlers.Component, command, 9, FrameKind.Request));
}
