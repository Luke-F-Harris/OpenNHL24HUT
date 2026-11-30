using System.Globalization;
using Hut.Blaze;
using Hut.Core.Logging;

namespace Hut.Admin;

/// <summary>Which request to show: the n-th, from 1, of one component and command.</summary>
public sealed record ShowRequest(ushort Component, ushort Command, int Appearance)
{
    /// <summary>Reads "component.command" or "component.command:n"; null if it is neither.</summary>
    public static ShowRequest? Parse(string text)
    {
        var parts = text.Split(':');
        var numbers = parts[0].Split('.');
        var appearance = 1;
        return parts.Length <= 2 && numbers.Length == 2
            && ushort.TryParse(numbers[0], NumberStyles.None, CultureInfo.InvariantCulture, out var component)
            && ushort.TryParse(numbers[1], NumberStyles.None, CultureInfo.InvariantCulture, out var command)
            && (parts.Length == 1
                || (int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out appearance)
                    && appearance > 0))
            ? new ShowRequest(component, command, appearance)
            : null;
    }
}

/// <summary>
/// Lists the unhandled Blaze requests of protocol logs (REQ-120). They are read from the
/// logged bytes, so logs written before the server decoded packets are listed too.
/// </summary>
public static class UnhandledCommand
{
    public static int Run(string path, ShowRequest? show, TextWriter output, TextWriter error)
    {
        string[] files;
        if (Directory.Exists(path))
        {
            files = [.. Directory.GetFiles(path, "*.jsonl").Order(StringComparer.Ordinal)];
        }
        else if (File.Exists(path))
        {
            files = [path];
        }
        else
        {
            error.WriteLine($"No such file or folder: {path}");
            return 1;
        }

        var requests = new List<(ProtocolRecord Record, Frame Frame)>();
        var others = 0;
        foreach (var file in files)
        {
            var records = ProtocolLog.Read(
                file, line => error.WriteLine($"Skipped a damaged line: {Path.GetFileName(file)} line {line}."));
            foreach (var record in records)
            {
                if (record.Transport != "blaze" || record.Direction != MessageDirection.In || record.Handled)
                {
                    continue;
                }

                if (AsRequest(record.Raw) is { } frame)
                {
                    requests.Add((record, frame));
                }
                else
                {
                    others++;
                }
            }
        }

        // Oldest first; the sort keeps the order of records with the same time.
        var ordered = requests.OrderBy(r => r.Record.Time).ToList();
        if (show is not null)
        {
            return Show(ordered, show, output, error);
        }

        if (ordered.Count == 0)
        {
            output.WriteLine($"No unhandled Blaze requests in {files.Length} log file(s) under {path}.");
        }
        else
        {
            // In the order the kinds of request first appear.
            output.WriteLine($"{"Request",-12} {"Name",-40} {"Count",5}  First appearance");
            foreach (var kind in ordered.GroupBy(r => (r.Frame.Component, r.Frame.Command)))
            {
                var (record, frame) = kind.First();
                var number = $"{kind.Key.Component}.{kind.Key.Command}";
                var name = CommandNames.Of(kind.Key.Component, kind.Key.Command);
                output.WriteLine($"{number,-12} {name,-40} {kind.Count(),5}  {Where(record, frame)}");
            }
        }

        if (others > 0)
        {
            output.WriteLine(
                $"{others} other unhandled Blaze record(s) are not whole requests; read them in the log file.");
        }

        return 0;
    }

    private static int Show(
        List<(ProtocolRecord Record, Frame Frame)> requests, ShowRequest show, TextWriter output, TextWriter error)
    {
        var kind = requests
            .Where(r => r.Frame.Component == show.Component && r.Frame.Command == show.Command)
            .ToList();
        var number = $"{show.Component}.{show.Command}";
        if (show.Appearance > kind.Count)
        {
            error.WriteLine($"{number} has {kind.Count} appearance(s) as an unhandled request.");
            return 1;
        }

        var (record, frame) = kind[show.Appearance - 1];
        output.WriteLine(
            $"{number} {CommandNames.Of(show.Component, show.Command)}, appearance {show.Appearance} of {kind.Count}");
        output.WriteLine($"{Where(record, frame)}, user index {frame.UserIndex}");
        if (frame.Metadata.Length > 0)
        {
            output.WriteLine($"metadata:\n{Decoded(frame.Metadata)}");
        }

        output.WriteLine($"body:\n{Decoded(frame.Body)}");
        return 0;
    }

    // Null unless the bytes are exactly one request.
    private static Frame? AsRequest(byte[] raw)
    {
        var reader = new FrameReader(int.MaxValue);
        reader.Append(raw);
        return reader.TryRead(out var frame) == FrameStatus.Ready
            && reader.Pending.Length == 0
            && frame!.Kind == FrameKind.Request
            ? frame
            : null;
    }

    private static string Where(ProtocolRecord record, Frame frame) => string.Create(
        CultureInfo.InvariantCulture,
        $"{record.Time.UtcDateTime:yyyy-MM-dd HH:mm:ss}Z {record.Session} connection {record.Connection}, message {frame.MessageNumber}");

    private static string Decoded(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            return TdfPrinter.Print(TdfDecoder.Decode(bytes.Span));
        }
        catch (TdfException e)
        {
            return $"cannot be read: {e.Message}\nbytes: {Convert.ToHexString(bytes.Span)}";
        }
    }
}
