using System.Text;
using System.Text.RegularExpressions;

namespace Hut.Admin;

/// <summary>
/// Finds the game's roster checksum, "roster_h2h_crc" of NHL_ROSTER, in blocks of its
/// memory (R-026 section 3). It prints the value and writes no file.
/// </summary>
public static partial class RosterCrcCommand
{
    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    // 54 digits and letters of their own, ended by a zero byte.
    [GeneratedRegex(@"(?<![0-9A-Za-z])[0-9A-Za-z]{54}(?=\x00)")]
    private static partial Regex Candidate();

    public static int Run(IEnumerable<byte[]> memory, TextWriter output, TextWriter error)
    {
        var found = memory
            .SelectMany(block => Candidate().Matches(Encoding.Latin1.GetString(block)).Select(m => m.Value))
            .Where(IsChecksum)
            .ToHashSet();
        if (found.Count != 1)
        {
            error.WriteLine(found.Count == 0
                ? "No roster checksum found. Wait for the game's main menu and try again."
                : $"{found.Count} different texts look like a roster checksum; none is chosen.");
            return 1;
        }

        output.WriteLine(found.Single());
        return 0;
    }

    // Binary 0x8172030: nine 32-bit numbers, each as six digits of base 62. A capital, a
    // small letter and a digit are also asked for, which leaves out runs of one kind.
    private static bool IsChecksum(string text) =>
        text.Any(char.IsAsciiDigit) && text.Any(char.IsAsciiLetterUpper) && text.Any(char.IsAsciiLetterLower)
        && text.Chunk(6).All(group =>
            group.Aggregate(0L, (value, digit) => (value * 62) + Alphabet.IndexOf(digit)) <= uint.MaxValue);
}
