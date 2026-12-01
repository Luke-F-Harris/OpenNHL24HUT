namespace Hut.Extract.Archive;

/// <summary>
/// Where the archive's bytes come from. The real one reads a game folder
/// (<see cref="GameFolderSource"/>); tests supply a few made-up files in memory. Later parts
/// read chunk data and unpack through this same door, so nothing else touches the disk.
/// </summary>
public interface IArchiveSource
{
    /// <summary>The whole index file, or null when this layer has no such file.</summary>
    byte[]? ReadToc(ArchiveLayer layer, string name);

    /// <summary>A stretch of a data file.</summary>
    /// <exception cref="ArchiveFormatException">The file is missing or too short.</exception>
    byte[] Read(DataLocation location, long offset, long size);
}
