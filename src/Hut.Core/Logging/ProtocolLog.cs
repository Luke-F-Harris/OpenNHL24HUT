using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hut.Core.Logging;

/// <summary>In: received by the server. Out: sent by it.</summary>
public enum MessageDirection
{
    In,
    Out,
}

/// <summary>Which message a record holds, where the protocol numbers its messages.</summary>
public sealed record MessageIdentity(int Component, int Command, int MessageNumber);

/// <summary>One line of the protocol log (design section 3.12). Raw is stored as base64.</summary>
public sealed record ProtocolRecord(
    DateTimeOffset Time,
    string Session,
    long Connection,
    MessageDirection Direction,
    string Transport,
    bool Handled,
    byte[] Raw,
    string? Decoded,
    int? Component = null,
    int? Command = null,
    int? MessageNumber = null);

/// <summary>
/// Append-only JSON-lines log, one file per session (REQ-120, REQ-121). Safe to write
/// from several threads; every record reaches the file before Write returns.
/// </summary>
public sealed class ProtocolLog : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly Lock _gate = new();
    private readonly StreamWriter _writer;

    private ProtocolLog(string session, string filePath)
    {
        Session = session;
        FilePath = filePath;
        // Other programs may read the file while it is being written.
        var stream = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        _writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
    }

    public string Session { get; }

    public string FilePath { get; }

    /// <summary>Starts a new session file under logs\protocol in the local data folder.</summary>
    public static ProtocolLog Create(string localRoot)
    {
        var folder = Path.Combine(localRoot, "logs", "protocol");
        Directory.CreateDirectory(folder);
        var session = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}Z-{Guid.NewGuid().ToString("N")[..6]}";
        return new ProtocolLog(session, Path.Combine(folder, session + ".jsonl"));
    }

    public void Write(
        long connection,
        MessageDirection direction,
        string transport,
        bool handled,
        byte[] raw,
        string? decoded = null,
        MessageIdentity? message = null)
    {
        lock (_gate)
        {
            var record = new ProtocolRecord(
                DateTimeOffset.UtcNow,
                Session,
                connection,
                direction,
                transport,
                handled,
                raw,
                decoded,
                message?.Component,
                message?.Command,
                message?.MessageNumber);
            _writer.WriteLine(JsonSerializer.Serialize(record, JsonOptions));
        }
    }

    /// <summary>
    /// Reads a session file, also while it is open. A line that is not a whole record is
    /// skipped, and its number, from 1, is given to <paramref name="damaged"/>.
    /// </summary>
    public static IEnumerable<ProtocolRecord> Read(string path, Action<int>? damaged = null)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        for (var number = 1; reader.ReadLine() is { } line; number++)
        {
            ProtocolRecord? record;
            try
            {
                record = JsonSerializer.Deserialize<ProtocolRecord>(line, JsonOptions);
            }
            catch (JsonException)
            {
                record = null;
            }

            // A line can be valid JSON and still lack what every record has.
            if (record is { Transport: not null, Raw: not null })
            {
                yield return record;
            }
            else
            {
                damaged?.Invoke(number);
            }
        }
    }

    /// <summary>The records marked UNHANDLED: nothing in the server answered them.</summary>
    public static IEnumerable<ProtocolRecord> Unhandled(IEnumerable<ProtocolRecord> records) =>
        records.Where(r => !r.Handled);

    public void Dispose()
    {
        lock (_gate)
        {
            _writer.Dispose();
        }
    }
}
