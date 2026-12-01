namespace Hut.Extract.Archive;

/// <summary>Which copy of the game's files a table of contents belongs to.</summary>
public enum ArchiveLayer
{
    /// <summary>The installed game (<c>game\Data\Gen4b</c>).</summary>
    Base,

    /// <summary>The update on top of it (<c>game-UPDATE\Patch\Gen4b</c>); wins over Base.</summary>
    Update,
}

/// <summary>
/// Where a piece of data lives: the four-byte "location" of R-009. Byte 0 (the highest) is
/// unused, byte 1 says update or base, byte 2 is the install package, byte 3 the data file.
/// </summary>
public readonly record struct DataLocation(uint Raw)
{
    public ArchiveLayer Layer => ((Raw >> 16) & 0xFF) != 0 ? ArchiveLayer.Update : ArchiveLayer.Base;

    public int InstallPackage => (int)((Raw >> 8) & 0xFF);

    public int FileNumber => (int)(Raw & 0xFF);

    public override string ToString() => $"{Layer}/{InstallPackage:00}/{FileNumber:00}";
}

/// <summary>A stretch of one data file: the location, then the offset and size inside it.</summary>
public readonly record struct ArchiveEntry(DataLocation Location, long Offset, long Size);
