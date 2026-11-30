using System.Diagnostics;
using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server.Tests;

public sealed class ClientConfigHandlerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("hut-client-config-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_section_of_the_file_is_returned_with_its_keys_and_values()
    {
        var result = Ask("""{ "sections": { "ONE": { "b": "2", "A": "1" }, "TWO": { "c": "3" } } }""", "ONE");

        Assert.True(result.Handled);
        // In name order, letter case ignored, as for preAuth (R-017).
        Assert.Equal([("A", "1"), ("b", "2")], Pairs(result));
    }

    [Theory]
    [InlineData("MISSING")]
    [InlineData("one")]
    public void A_section_the_file_lacks_gets_an_empty_list_and_is_logged_as_such(string asked)
    {
        var result = Ask("""{ "sections": { "ONE": { "a": "1" } } }""", asked);

        Assert.True(result.Handled);
        Assert.Empty(Pairs(result));
        Assert.Contains($"no section '{asked}'", result.ReplyNote);
    }

    [Fact]
    public async Task A_damaged_file_stops_the_server_at_start_with_a_message_that_names_it()
    {
        var path = Path.Combine(_folder, ClientConfig.FileName);
        File.WriteAllText(path, "{ \"sections\": ");
        var settings = Path.Combine(_folder, "hut.jsonc");
        // A free port, so that a server that wrongly starts harms nothing.
        File.WriteAllText(settings, """{ "server": { "listeners": [ { "name": "test", "port": 42999 } ] } }""");
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { Path.Combine(AppContext.BaseDirectory, "Hut.Server.dll"), settings },
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };

        using var server = Process.Start(start)!;
        var error = server.StandardError.ReadToEndAsync();
        _ = server.StandardOutput.ReadToEndAsync();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await server.WaitForExitAsync(limit.Token);
        }
        finally
        {
            if (!server.HasExited)
            {
                server.Kill(entireProcessTree: true);
            }
        }

        Assert.Equal(1, server.ExitCode);
        Assert.Contains(path, await error);
    }

    private Dispatched Ask(string file, string section)
    {
        var path = Path.Combine(_folder, ClientConfig.FileName);
        File.WriteAllText(path, file);
        var config = HutConfig.Parse("{}", _folder).Blaze;
        var dispatcher = new Dispatcher(
            config, UtilHandlers.Create(config, TimeProvider.System, ClientConfig.Load(path)));
        var body = new TdfStruct([new TdfField("CFID", new TdfText(section))]);
        return dispatcher.Dispatch(new Frame(
            UtilHandlers.Component,
            UtilHandlers.FetchClientConfig,
            2,
            FrameKind.Request,
            Body: TdfEncoder.Encode(body)));
    }

    // Decoded from the reply's bytes, as the game would read them.
    private static List<(string, string)> Pairs(Dispatched result)
    {
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.Reply, reply.Kind);
        var field = Assert.Single(TdfDecoder.Decode(reply.Body.Span).Fields);
        Assert.Equal("CONF", field.Tag);
        var map = Assert.IsType<TdfMap>(field.Value);
        Assert.Equal((TdfType.Text, TdfType.Text), (map.KeyType, map.ValueType));
        return [.. map.Entries.Select(e => (((TdfText)e.Key).Value, ((TdfText)e.Value).Value))];
    }
}
