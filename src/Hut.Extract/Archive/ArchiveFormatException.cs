namespace Hut.Extract.Archive;

/// <summary>An archive file is not laid out the way R-009 describes (cut short, a wrong
/// marker, an offset outside the file, counts that disagree).</summary>
public sealed class ArchiveFormatException : Exception
{
    public ArchiveFormatException(string message)
        : base(message)
    {
    }

    public ArchiveFormatException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
