using System.Text;

namespace Hut.Admin.Tests;

public sealed class RosterCrcTests
{
    // Made up: nine groups of six, each a 32-bit number in the game's base 62.
    private static readonly string Crc = string.Concat(Enumerable.Repeat("1aB2cD", 9));

    [Fact]
    public void The_one_checksum_in_memory_is_printed_once()
    {
        var (code, output, error) = Run($"x\0{Crc}\0 {Crc}\0", $"\0{Crc}\0");

        Assert.Equal(0, code);
        Assert.Equal(Crc, output.Trim());
        Assert.Empty(error);
    }

    [Fact]
    public void Other_texts_of_the_same_length_are_not_taken()
    {
        var (code, output, _) = Run(
            $"{new string('g', 54)}\0" // a group over 32 bits, as in a symbol name
            + $"{new string('0', 54)}\0" // no letters
            + $"A{Crc}\0" // the end of a longer text
            + $"{Crc}A\0" // the start of a longer text
            + Crc); // no zero byte after it

        Assert.Equal(1, code);
        Assert.Empty(output);
    }

    [Fact]
    public void Two_different_checksums_are_an_error_not_a_guess()
    {
        var other = string.Concat(Enumerable.Repeat("2aB2cD", 9));

        var (code, output, error) = Run($"{Crc}\0{other}\0");

        Assert.Equal(1, code);
        Assert.Empty(output);
        Assert.Contains("2 different", error);
    }

    [Fact]
    public void The_game_is_opened_to_query_and_read_only() =>
        Assert.Equal(0x0400u | 0x0010u, OurGame.Access);

    private static (int Code, string Output, string Error) Run(params string[] blocks)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = RosterCrcCommand.Run(blocks.Select(Encoding.Latin1.GetBytes), output, error);
        return (code, output.ToString(), error.ToString());
    }
}
