using System.Globalization;
using System.Text;

namespace Hut.Data;

/// <summary>
/// The numbers of the game groups (T-128). The game destroys a group whose number it has seen
/// before (R-039 section 1), and it may outlive the server, so the last number given is kept in a
/// small file. It is not part of club.db: putting an earlier club back must not give a number out
/// again. One server at a time uses it (<see cref="ClubLock"/>).
/// </summary>
public sealed class GroupNumbers(string path, long first)
{
    private readonly Lock gate = new();

    public static string PathIn(string localRoot) => Path.Combine(localRoot, "data", "group-number.txt");

    /// <summary>A number above every earlier one and not below the first; stored before it is returned.</summary>
    /// <exception cref="InvalidDataException">The file holds no number; it is left as it is.</exception>
    public long Next()
    {
        lock (gate)
        {
            var next = first;
            if (File.Exists(path))
            {
                next = long.TryParse(File.ReadAllText(path).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var last)
                    && last < long.MaxValue
                    ? Math.Max(first, last + 1)
                    : throw new InvalidDataException(
                        $"{path} does not hold the number of the last game group. Write a number above every earlier one into it.");
            }

            Store(next);
            return next;
        }
    }

    // Written beside the file and moved over it, so that a power cut leaves one of the two numbers.
    private void Store(long number)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write))
        {
            stream.Write(Encoding.ASCII.GetBytes(number.ToString(CultureInfo.InvariantCulture)));
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporary, path, overwrite: true);
    }
}
