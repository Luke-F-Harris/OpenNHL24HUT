using System.Diagnostics;

namespace Hut.Data;

/// <summary>
/// Who is working on club.db (T-105, REQ-102): a held-open file beside it, <c>club.db.lock</c>.
/// The server holds it shared for as long as it runs; maintenance (hut-admin backup, restore
/// and reset) needs it alone. Windows frees it when a process ends, however it ends, so no
/// stale mark can stay behind. The file itself stays and holds nothing.
/// </summary>
public sealed class ClubLock : IDisposable
{
    // Windows may free a process's files a moment after the process has ended, so a command
    // given right after scripts\stop-server.ps1 waits this long before it refuses.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    private readonly FileStream held;

    private ClubLock(FileStream held) => this.held = held;

    /// <exception cref="ClubStoreException">A maintenance command is working on the club.</exception>
    public static ClubLock ForServer(string clubPath) => Take(
        clubPath,
        FileShare.Read,
        "The club database is being worked on by a hut-admin backup, restore or reset. Try again when it has ended.");

    /// <exception cref="ClubStoreException">The server or another maintenance command holds the club.</exception>
    internal static ClubLock ForMaintenance(string clubPath)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return Take(
                    clubPath,
                    FileShare.None,
                    "The server is running (or another hut-admin command is working on the club). "
                    + @"Stop it with scripts\stop-server.ps1 and try again. Nothing was changed.");
            }
            catch (ClubStoreException) when (waited.Elapsed < Patience)
            {
                Thread.Sleep(100);
            }
        }
    }

    public void Dispose() => held.Dispose();

    private static ClubLock Take(string clubPath, FileShare share, string refusal)
    {
        var file = Path.GetFullPath(clubPath) + ".lock";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            return new ClubLock(new FileStream(file, FileMode.OpenOrCreate, FileAccess.Read, share));
        }
        // 32: the file is held by someone else (ERROR_SHARING_VIOLATION).
        catch (IOException e) when ((e.HResult & 0xFFFF) == 32 || !OperatingSystem.IsWindows())
        {
            throw new ClubStoreException(refusal, e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ClubStoreException($"The club database cannot be locked: {e.Message}", e);
        }
    }
}
