using Hut.Extract.Archive;

namespace Hut.Extract.Database;

/// <summary>One record of a t3db table, its values keyed by the full field names of the description file.</summary>
public sealed class T3dbRow(IReadOnlyDictionary<string, object> values)
{
    public IReadOnlyDictionary<string, object> Values => values;

    /// <summary>The number in a field, or null when the table has no such field (or it is not a number).</summary>
    public long? TryInteger(string field) => values.TryGetValue(field, out var v) && v is long n ? n : null;

    /// <summary>The number in a field.</summary>
    /// <exception cref="ArchiveFormatException">The table has no such number field.</exception>
    public long Integer(string field) =>
        TryInteger(field) ?? throw new ArchiveFormatException($"The table has no number field '{field}'");

    /// <summary>The text in a field.</summary>
    /// <exception cref="ArchiveFormatException">The table has no such text field.</exception>
    public string Text(string field) =>
        values.TryGetValue(field, out var v) && v is string s ? s : throw new ArchiveFormatException($"The table has no text field '{field}'");
}
