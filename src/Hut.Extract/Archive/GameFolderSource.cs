namespace Hut.Extract.Archive;

/// <summary>
/// Reads the archive files of an installed game folder. Read-only: every file is opened for
/// reading with sharing allowed, and nothing is ever created or changed there.
/// Layout: base <c>game\Data\Gen4b</c>, update <c>game-UPDATE\Patch\Gen4b</c>; data files
/// at <c>superbundlelayout\nhl_installpackage_NN\cas_NN.cas</c> below those.
/// </summary>
public sealed class GameFolderSource : IArchiveSource, IDisposable
{
    private readonly string baseRoot;
    private readonly string updateRoot;
    private readonly Dictionary<string, FileStream> open = new(StringComparer.OrdinalIgnoreCase);

    public GameFolderSource(string gameFolder)
    {
        baseRoot = Path.Combine(gameFolder, "game", "Data", "Gen4b");
        updateRoot = Path.Combine(gameFolder, "game-UPDATE", "Patch", "Gen4b");
    }

    /// <summary>The path of the data file a location names.</summary>
    public string DataFilePath(DataLocation location) =>
        Path.Combine(
            Root(location.Layer),
            "superbundlelayout",
            $"nhl_installpackage_{location.InstallPackage:00}",
            $"cas_{location.FileNumber:00}.cas");

    public byte[]? ReadToc(ArchiveLayer layer, string name)
    {
        var path = Path.Combine(Root(layer), name);
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    public byte[] Read(DataLocation location, long offset, long size)
    {
        var path = DataFilePath(location);
        if (!open.TryGetValue(path, out var stream))
        {
            try
            {
                stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
            catch (IOException e)
            {
                throw new ArchiveFormatException($"data file {location} cannot be opened", e);
            }

            open[path] = stream;
        }

        var buffer = new byte[size];
        stream.Seek(offset, SeekOrigin.Begin);
        try
        {
            stream.ReadExactly(buffer);
        }
        catch (EndOfStreamException e)
        {
            throw new ArchiveFormatException($"data file {location} is too short for {size} bytes at {offset}", e);
        }

        return buffer;
    }

    public void Dispose()
    {
        foreach (var stream in open.Values)
        {
            stream.Dispose();
        }

        open.Clear();
    }

    private string Root(ArchiveLayer layer) => layer == ArchiveLayer.Update ? updateRoot : baseRoot;
}
