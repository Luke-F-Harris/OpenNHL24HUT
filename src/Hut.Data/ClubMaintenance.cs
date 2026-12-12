using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>What a restore did: where the replaced database went (null: there was none) and the club now saved.</summary>
public sealed record RestoreResult(string? KeptPath, SavedClub? Club);

/// <summary>
/// Backup, restore and reset of club.db (T-105, REQ-102, design 3.11). It holds
/// <see cref="ClubLock"/> alone from <see cref="Begin"/> until it is disposed, so it is refused
/// while the server runs and the server cannot start meanwhile. Whatever restore and reset
/// replace is first copied to <c>backups\</c> beside the database.
/// </summary>
public sealed class ClubMaintenance : IDisposable
{
    private readonly string path;
    private readonly TimeProvider clock;
    private readonly ClubLock held;

    private ClubMaintenance(string path, TimeProvider clock, ClubLock held)
    {
        this.path = path;
        this.clock = clock;
        this.held = held;
    }

    /// <summary>Whether there is a database file.</summary>
    public bool Exists => File.Exists(path);

    /// <exception cref="ClubStoreException">The server or another command holds the club.</exception>
    public static ClubMaintenance Begin(string clubPath, TimeProvider? clock = null)
    {
        var path = Path.GetFullPath(clubPath);
        return new ClubMaintenance(path, clock ?? TimeProvider.System, ClubLock.ForMaintenance(path));
    }

    /// <summary>The saved club, or null when there is no database or it holds none.</summary>
    /// <exception cref="ClubStoreException">The database cannot be read.</exception>
    /// <remarks>Nothing here changes a database's schema: that is the server's, at its start (T-120).</remarks>
    public SavedClub? Current() => Reading(() => Exists ? ClubStore.ReadAsIs(path) : null);

    /// <summary>Writes a dated copy of the database (SQLite's backup API) and checks it.</summary>
    /// <returns>The copy's path.</returns>
    /// <exception cref="ClubStoreException">There is no database, or it is damaged; no copy is left.</exception>
    public string Backup()
    {
        if (!Exists)
        {
            throw new ClubStoreException($"There is no club database to back up ({path}).");
        }

        var copy = ClubStore.Copy(path, clock);
        try
        {
            Check(copy);
        }
        catch (ClubStoreException e)
        {
            Delete(copy);
            throw new ClubStoreException($"The club database is damaged, so no backup was kept. {e.Message}", e);
        }

        return copy;
    }

    /// <summary>
    /// Replaces the database with a copy of <paramref name="backupFile"/>, byte for byte. The
    /// file is checked first; a damaged one is refused and nothing changes.
    /// </summary>
    /// <exception cref="ClubStoreException">The file was refused, or the replacement failed.</exception>
    public RestoreResult Restore(string backupFile)
    {
        var source = Path.GetFullPath(backupFile);
        // Beside the database, so that the last step is a rename on the same drive.
        var staging = Path.Combine(Path.GetDirectoryName(path)!, "restore-" + Guid.NewGuid().ToString("N"));
        try
        {
            var incoming = Path.Combine(staging, "club.db");
            SavedClub? club;
            try
            {
                if (!File.Exists(source))
                {
                    throw new ClubStoreException("There is no such file.");
                }

                var log = new FileInfo(source + "-wal");
                if (log.Exists && log.Length > 0)
                {
                    throw new ClubStoreException(
                        "It has a write-ahead log beside it (-wal), so it is not a complete copy; use a file made by hut-admin backup.");
                }

                Directory.CreateDirectory(staging);
                File.Copy(source, incoming);
                // Checking opens a database, so a second copy is checked and the first stays as it was.
                var trial = Path.Combine(staging, "check.db");
                File.Copy(incoming, trial);
                club = Check(trial);
            }
            catch (Exception e) when (e is ClubStoreException or IOException or UnauthorizedAccessException)
            {
                throw new ClubStoreException(
                    $"The backup {source} was refused; the current club is unchanged. {e.Message}", e);
            }

            var kept = Exists ? Keep() : null;
            Replacing(() =>
            {
                // A log left over from the old database must never be applied to the new one.
                File.Delete(path + "-wal");
                File.Delete(path + "-shm");
                File.Move(incoming, path, overwrite: true);
            });
            return new RestoreResult(kept, club);
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    /// <summary>
    /// Back to no club: the database is copied to the backups and removed; the server makes an
    /// empty one at its next start. Asking the owner first is the caller's job.
    /// </summary>
    /// <returns>The copy's path.</returns>
    /// <exception cref="ClubStoreException">There is no database, or it could not be copied or removed.</exception>
    public string Reset()
    {
        if (!Exists)
        {
            throw new ClubStoreException($"There is no club database to reset ({path}).");
        }

        var kept = Keep();
        Replacing(() => Delete(path));
        return kept;
    }

    /// <summary>
    /// Clears the progress and collected state of every milestone, and the list of counted matches,
    /// after a checked copy of the database (T-170). The club, its coins, packs and matches stay.
    /// </summary>
    /// <returns>The copy's path.</returns>
    /// <exception cref="ClubStoreException">The database is missing or damaged, or cannot be written.</exception>
    public string ResetMilestones()
    {
        var kept = Backup();
        Reading(() =>
        {
            using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = path,
                    Mode = SqliteOpenMode.ReadWrite,
                    Pooling = false,
                }.ToString());
            connection.Open();
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "DELETE FROM milestone_progress; DELETE FROM milestone_counted;";
            command.ExecuteNonQuery();
            transaction.Commit();
            return true;
        });
        return kept;
    }

    public void Dispose() => held.Dispose();

    private static void Delete(string database)
    {
        File.Delete(database + "-wal");
        File.Delete(database + "-shm");
        File.Delete(database);
    }

    // The saved club of a copy that may be opened and changed; throws when the copy is not a whole club database.
    private static SavedClub? Check(string file) => Reading(() =>
    {
        using (var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = file,
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = false,
            }.ToString()))
        {
            connection.Open();
            if (Scalar(connection, "PRAGMA integrity_check") is not "ok")
            {
                throw new ClubStoreException("SQLite's integrity check failed.");
            }

            if (Scalar(connection, "SELECT MAX(version) FROM schema_version") is not (long and >= 1))
            {
                throw new ClubStoreException("It is not a club database.");
            }

            if (Scalar(connection, "PRAGMA foreign_key_check") is not null)
            {
                throw new ClubStoreException("Some of its rows point at rows it does not have.");
            }
        }

        var club = ClubStore.ReadAsIs(file);
        return club is null || club.Coins == club.LedgerSum
            ? club
            : throw new ClubStoreException(
                $"The club's balance ({club.Coins}) differs from the ledger's sum ({club.LedgerSum}).");
    });

    private static object? Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    // Everything a damaged file can throw while it is read, as the one exception callers handle.
    private static T Reading<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException
            or FormatException or InvalidCastException or InvalidOperationException or OverflowException)
        {
            throw new ClubStoreException($"The club database cannot be read: {e.Message}", e);
        }
    }

    private static void Replacing(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ClubStoreException(
                $"The club database could not be replaced (is another program holding it open?): {e.Message}", e);
        }
    }

    // A copy of the database that is about to go. One that cannot be opened is copied as the
    // files are, so that a restore or reset can still get the owner out of a broken club.
    private string Keep()
    {
        try
        {
            return ClubStore.Copy(path, clock);
        }
        catch (ClubStoreException)
        {
            var target = ClubStore.NextBackupPath(path, clock, "-as-is");
            Replacing(() =>
            {
                File.Copy(path, target);
                if (File.Exists(path + "-wal"))
                {
                    File.Copy(path + "-wal", target + "-wal");
                }
            });
            return target;
        }
    }
}
