namespace Hut.Data.Tests;

/// <summary>
/// The numbers of the game groups (T-128): the game destroys a group whose number it has seen
/// before (R-039 section 1), so none is given twice, also after a server restart.
/// </summary>
public sealed class GroupNumbersTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("hut-groups-").FullName;

    public void Dispose() => Directory.Delete(root, recursive: true);

    [Fact]
    public void The_numbers_start_at_the_first_one_and_rise()
    {
        var numbers = new GroupNumbers(GroupNumbers.PathIn(root), 500);

        Assert.Equal([500L, 501, 502], new[] { numbers.Next(), numbers.Next(), numbers.Next() });
    }

    [Fact]
    public void After_a_restart_the_numbers_go_on()
    {
        var before = new GroupNumbers(GroupNumbers.PathIn(root), 500);
        before.Next();
        before.Next();

        Assert.Equal(502, new GroupNumbers(GroupNumbers.PathIn(root), 500).Next());
    }

    [Theory]
    // A first number raised in the settings takes over; one lowered gives nothing out again.
    [InlineData(900L, 900L)]
    [InlineData(1L, 501L)]
    public void A_changed_first_number_never_repeats_one(long first, long expected)
    {
        new GroupNumbers(GroupNumbers.PathIn(root), 500).Next();

        Assert.Equal(expected, new GroupNumbers(GroupNumbers.PathIn(root), first).Next());
    }

    [Theory]
    [InlineData("")]
    [InlineData("many")]
    [InlineData("-3")]
    public void A_damaged_file_gives_no_number_and_is_kept(string content)
    {
        var path = GroupNumbers.PathIn(root);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);

        Assert.Throws<InvalidDataException>(() => new GroupNumbers(path, 500).Next());
        Assert.Equal(content, File.ReadAllText(path));
    }

    [Fact]
    public void The_file_is_in_the_data_folder() =>
        Assert.Equal(Path.Combine(root, "data", "group-number.txt"), GroupNumbers.PathIn(root));

    [Fact]
    public void Numbers_asked_at_once_differ()
    {
        var numbers = new GroupNumbers(GroupNumbers.PathIn(root), 1);
        var given = new long[40];

        Parallel.For(0, given.Length, i => given[i] = numbers.Next());

        Assert.Equal(given.Length, given.Distinct().Count());
    }
}
