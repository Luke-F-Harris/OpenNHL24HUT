using Hut.Blaze;
using Hut.Core.Logging;

namespace Hut.Admin.Tests;

public sealed class UnhandledTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("hut-admin-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Requests_are_listed_by_component_and_command_with_names_count_and_first_appearance()
    {
        string first;
        using (var log = ProtocolLog.Create(_root))
        {
            first = log.Session;
            Unhandled(log, 5, Request(9, 2, 0));
            Unhandled(log, 5, Request(9, 7, 1));
            Unhandled(log, 7, Request(9, 2, 2));
            Unhandled(log, 7, Request(1234, 99, 3));
            // None of these is an unhandled Blaze request.
            Write(log, MessageDirection.In, "blaze", true, Request(9, 8, 4));
            Write(log, MessageDirection.Out, "blaze", true, Request(9, 8, 4));
            Write(log, MessageDirection.In, "redirector", false, Request(9, 8, 4));
            Unhandled(log, 7, new Frame(9, 8, 5, FrameKind.Reply));
        }

        var (code, output, error) = Run("--log", Only(first));

        Assert.Equal(0, code);
        Assert.Empty(error);
        var rows = output.Split('\n').Where(l => l.Contains(first)).ToList();
        Assert.Equal(3, rows.Count);
        Assert.Matches(@"^9\.2 +Util\.ping +2 +\S+ \S+Z " + first + " connection 5, message 0$", rows[0]);
        Assert.Matches(@"^9\.7 +Util\.preAuth +1 +\S+ \S+Z " + first + " connection 5, message 1$", rows[1]);
        Assert.Matches(@"^1234\.99 +\? +1 +\S+ \S+Z " + first + " connection 7, message 3$", rows[2]);
        Assert.DoesNotContain("9.8 ", output);
        Assert.Contains("1 other unhandled Blaze record", output);
    }

    [Fact]
    public void A_known_component_with_an_unknown_command_shows_what_is_known()
    {
        using (var log = ProtocolLog.Create(_root))
        {
            Unhandled(log, 1, Request(9, 60000, 0));
        }

        Assert.Contains("Util.?", Run("--log", Folder).Output);
    }

    [Fact]
    public void Without_a_log_option_the_configured_folder_is_read_oldest_first()
    {
        Directory.CreateDirectory(Path.Combine(_root, "config"));
        var config = Path.Combine(_root, "config", "hut.jsonc");
        File.WriteAllText(config, """{ "paths": { "local_root": "." } }""");
        Directory.CreateDirectory(Folder);
        // Named so that the later record is in the file that sorts first.
        WriteLine("a.jsonl", Line("a", "2026-01-02T00:00:00Z", Request(9, 2, 8)));
        WriteLine("b.jsonl", Line("b", "2026-01-01T00:00:00Z", Request(9, 2, 7)));

        var (code, output, _) = Run("--config", config);

        Assert.Equal(0, code);
        Assert.Matches(@"9\.2 +Util\.ping +2 +2026-01-01 00:00:00Z b connection 1, message 7", output);
    }

    [Fact]
    public void One_request_can_be_shown_as_a_readable_tree()
    {
        var body = TdfEncoder.Encode(new TdfStruct([new TdfField("NAME", new TdfText("abc"))]));
        var metadata = TdfEncoder.Encode(new TdfStruct([new TdfField("SKEY", new TdfText("key"))]));
        using (var log = ProtocolLog.Create(_root))
        {
            Unhandled(log, 1, Request(9, 7, 0));
            Unhandled(log, 2, new Frame(9, 7, 4, FrameKind.Request, 0, metadata, body));
        }

        var (code, output, _) = Run("--log", Folder, "--show", "9.7:2");

        Assert.Equal(0, code);
        Assert.Contains("9.7 Util.preAuth, appearance 2 of 2", output);
        Assert.Contains("connection 2, message 4", output);
        Assert.Contains("metadata:\nSKEY text \"key\"", output);
        Assert.Contains("body:\nNAME text \"abc\"", output);
        // Without a number, the first appearance.
        Assert.Contains("appearance 1 of 2", Run("--log", Folder, "--show", "9.7").Output);
    }

    [Fact]
    public void A_body_that_cannot_be_decoded_is_shown_as_bytes()
    {
        using (var log = ProtocolLog.Create(_root))
        {
            Unhandled(log, 1, new Frame(9, 7, 0, FrameKind.Request, Body: new byte[] { 1, 2, 0xAB }));
        }

        var output = Run("--log", Folder, "--show", "9.7").Output;

        Assert.Contains("TDF at byte", output);
        Assert.Contains("0102AB", output);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"time\":\"2026-01-01T00:00:00Z\"}")]
    [InlineData("null")]
    [InlineData("{\"raw\":\"***\",\"transport\":\"blaze\"}")]
    public void A_damaged_log_line_is_reported_and_skipped(string damaged)
    {
        Directory.CreateDirectory(Folder);
        WriteLine(
            "s.jsonl",
            Line("s", "2026-01-01T00:00:00Z", Request(9, 2, 0)),
            damaged,
            Line("s", "2026-01-01T00:00:01Z", Request(9, 2, 1)));

        var (code, output, error) = Run("--log", Folder);

        Assert.Equal(0, code);
        Assert.Matches(@"9\.2 +Util\.ping +2 ", output);
        Assert.Contains("s.jsonl line 2", error);
    }

    [Fact]
    public void An_empty_log_says_that_there_is_nothing()
    {
        using (ProtocolLog.Create(_root))
        {
        }

        var (code, output, _) = Run("--log", Folder);

        Assert.Equal(0, code);
        Assert.Contains("No unhandled Blaze requests", output);
    }

    [Theory]
    [InlineData("no such file or folder", "--log", "missing")]
    [InlineData("usage", "--log")]
    [InlineData("usage", "--nonsense", "x")]
    [InlineData("usage", "--show", "9")]
    [InlineData("usage", "--show", "9.2:0")]
    [InlineData("usage", "--show", "9.70000")]
    [InlineData("config", "--config", "missing")]
    public void A_mistake_in_the_command_is_explained(string said, params string[] options)
    {
        var (code, _, error) = Run(options);

        Assert.Equal(1, code);
        Assert.Contains(said, error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Asking_for_a_request_that_was_not_seen_fails()
    {
        using (var log = ProtocolLog.Create(_root))
        {
            Unhandled(log, 1, Request(9, 2, 0));
        }

        var (code, _, error) = Run("--log", Folder, "--show", "9.2:2");

        Assert.Equal(1, code);
        Assert.Contains("1 appearance", error);
    }

    [Theory]
    [InlineData]
    [InlineData("other")]
    public void Without_a_known_command_the_usage_is_printed(params string[] args)
    {
        var error = new StringWriter();

        Assert.Equal(1, AdminCli.Run(args, new StringWriter(), error));
        Assert.Contains("hut-admin unhandled", error.ToString());
    }

    private string Folder => Path.Combine(_root, "logs", "protocol");

    private string Only(string session) => Path.Combine(Folder, session + ".jsonl");

    private static (int Code, string Output, string Error) Run(params string[] options)
    {
        var output = new StringWriter { NewLine = "\n" };
        var error = new StringWriter { NewLine = "\n" };
        var code = AdminCli.Run(["unhandled", .. options], output, error);
        return (code, output.ToString(), error.ToString());
    }

    private static Frame Request(ushort component, ushort command, int number) =>
        new(component, command, number, FrameKind.Request);

    private static void Unhandled(ProtocolLog log, long connection, Frame frame) =>
        log.Write(connection, MessageDirection.In, "blaze", false, frame.ToBytes());

    private static void Write(ProtocolLog log, MessageDirection direction, string transport, bool handled, Frame frame) =>
        log.Write(1, direction, transport, handled, frame.ToBytes());

    private static string Line(string session, string time, Frame frame) =>
        $$"""{"time":"{{time}}","session":"{{session}}","connection":1,"direction":"in","transport":"blaze","handled":false,"raw":"{{Convert.ToBase64String(frame.ToBytes())}}"}""";

    private void WriteLine(string file, params string[] lines) =>
        File.WriteAllLines(Path.Combine(Folder, file), lines);
}
