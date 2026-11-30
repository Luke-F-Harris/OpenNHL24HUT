using System.Text.Json;
using Hut.Core.Logging;

namespace Hut.Core.Tests.Logging;

public sealed class ProtocolLogTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("hut-log-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_session_writes_its_own_file_under_logs_protocol()
    {
        using var first = ProtocolLog.Create(_root);
        using var second = ProtocolLog.Create(_root);

        Assert.NotEqual(first.Session, second.Session);
        Assert.Equal(Path.Combine(_root, "logs", "protocol", first.Session + ".jsonl"), first.FilePath);
        Assert.True(File.Exists(first.FilePath));
        Assert.True(File.Exists(second.FilePath));
    }

    [Fact]
    public void Each_record_is_one_valid_JSON_line_with_all_fields()
    {
        using var log = ProtocolLog.Create(_root);
        var before = DateTimeOffset.UtcNow;

        log.Write(7, MessageDirection.In, "test", handled: false, [1, 2, 3], "two\r\nlines \"quoted\"");
        log.Write(7, MessageDirection.Out, "test", handled: true, []);

        var lines = ReadLines(log.FilePath);
        Assert.Equal(2, lines.Length);
        var first = JsonDocument.Parse(lines[0]).RootElement;
        Assert.InRange(first.GetProperty("time").GetDateTimeOffset(), before, DateTimeOffset.UtcNow);
        Assert.Equal(log.Session, first.GetProperty("session").GetString());
        Assert.Equal(7, first.GetProperty("connection").GetInt64());
        Assert.Equal("in", first.GetProperty("direction").GetString());
        Assert.Equal("test", first.GetProperty("transport").GetString());
        Assert.False(first.GetProperty("handled").GetBoolean());
        Assert.Equal("AQID", first.GetProperty("raw").GetString());
        Assert.Equal("two\r\nlines \"quoted\"", first.GetProperty("decoded").GetString());
        var second = JsonDocument.Parse(lines[1]).RootElement;
        Assert.Equal("out", second.GetProperty("direction").GetString());
        Assert.False(second.TryGetProperty("decoded", out _));
    }

    [Fact]
    public void A_records_message_identity_is_written_when_known()
    {
        using var log = ProtocolLog.Create(_root);

        log.Write(1, MessageDirection.In, "blaze", handled: false, [1], "x", new MessageIdentity(9, 2, 7));
        log.Write(1, MessageDirection.In, "blaze", handled: true, []);

        var lines = ReadLines(log.FilePath);
        var first = JsonDocument.Parse(lines[0]).RootElement;
        Assert.Equal(9, first.GetProperty("component").GetInt32());
        Assert.Equal(2, first.GetProperty("command").GetInt32());
        Assert.Equal(7, first.GetProperty("messageNumber").GetInt32());
        Assert.False(JsonDocument.Parse(lines[1]).RootElement.TryGetProperty("component", out _));
        var read = ProtocolLog.Read(log.FilePath).First();
        Assert.Equal((9, 2, 7), (read.Component, read.Command, read.MessageNumber));
    }

    [Fact]
    public void Reading_reports_the_number_of_each_damaged_line()
    {
        using var log = ProtocolLog.Create(_root);
        log.Write(1, MessageDirection.In, "test", handled: true, []);
        var good = ReadLines(log.FilePath)[0];
        var path = Path.Combine(_root, "damaged.jsonl");
        File.WriteAllLines(path, [good, "{", "{}", good]);
        var damaged = new List<int>();

        var records = ProtocolLog.Read(path, damaged.Add).ToList();

        Assert.Equal(2, records.Count);
        Assert.Equal([2, 3], damaged);
    }

    [Fact]
    public void Raw_bytes_round_trip_exactly()
    {
        var bytes = new byte[70_000];
        new Random(1).NextBytes(bytes);
        Enumerable.Range(0, 256).Select(i => (byte)i).ToArray().CopyTo(bytes, 0);
        using var log = ProtocolLog.Create(_root);

        log.Write(1, MessageDirection.In, "test", handled: false, bytes);

        Assert.Equal(bytes, Assert.Single(ProtocolLog.Read(log.FilePath)).Raw);
    }

    [Fact]
    public void Writers_on_different_threads_do_not_interleave_lines()
    {
        const int threads = 8;
        const int each = 200;
        using var log = ProtocolLog.Create(_root);

        var writers = Enumerable.Range(0, threads).Select(connection => new Thread(() =>
        {
            var bytes = Enumerable.Repeat((byte)connection, 3000).ToArray();
            for (var i = 0; i < each; i++)
            {
                log.Write(connection, MessageDirection.In, "test", handled: false, bytes);
            }
        })).ToList();
        writers.ForEach(t => t.Start());
        writers.ForEach(t => t.Join());

        Assert.Equal(threads * each, ReadLines(log.FilePath).Length);
        var records = ProtocolLog.Read(log.FilePath).ToList();
        Assert.Equal(threads * each, records.Count);
        Assert.All(records, r => Assert.Equal(Enumerable.Repeat((byte)r.Connection, 3000), r.Raw));
    }

    [Fact]
    public void Unhandled_records_can_be_filtered()
    {
        using var log = ProtocolLog.Create(_root);
        log.Write(1, MessageDirection.In, "test", handled: true, [1]);
        log.Write(2, MessageDirection.In, "test", handled: false, [2]);
        log.Write(3, MessageDirection.Out, "test", handled: true, [3]);

        var unhandled = ProtocolLog.Unhandled(ProtocolLog.Read(log.FilePath));

        Assert.Equal(2, Assert.Single(unhandled).Connection);
    }

    [Fact]
    public void Reading_skips_a_line_cut_short_by_a_crash()
    {
        var path = Path.Combine(_root, "cut.jsonl");
        using (var log = ProtocolLog.Create(_root))
        {
            log.Write(1, MessageDirection.In, "test", handled: false, [1]);
            log.Dispose();
            File.WriteAllText(path, File.ReadAllText(log.FilePath) + "{\"time\":\"2026-");
        }

        Assert.Equal(1, Assert.Single(ProtocolLog.Read(path)).Connection);
    }

    // Opens the file the way a second program can while the log is still writing it.
    private static string[] ReadLines(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }
}
