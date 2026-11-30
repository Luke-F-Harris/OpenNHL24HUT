using Hut.Core.Config;

namespace Hut.Core.Tests.Config;

public sealed class ClientConfigTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("hut-client-config-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Sections_keep_their_names_and_values()
    {
        var config = Load("""
            // comments and trailing commas are allowed
            { "sections": { "ONE": { "a": "1", "B": "", }, "TWO": {} } }
            """);

        Assert.Equal(["ONE", "TWO"], config.Sections.Keys.Order());
        Assert.Equal("1", config.Sections["ONE"]["a"]);
        Assert.Equal("", config.Sections["ONE"]["B"]);
        Assert.Empty(config.Sections["TWO"]);
    }

    [Fact]
    public void A_file_that_does_not_exist_holds_no_sections()
    {
        Assert.Empty(ClientConfig.Load(Path.Combine(_folder, "none.jsonc")).Sections);
    }

    [Theory]
    [InlineData("{ \"sections\": ", "not valid JSON")]
    [InlineData("[]", "the file")]
    [InlineData("""{ "section": {} }""", "sections")]
    [InlineData("""{ "sections": [] }""", "sections")]
    [InlineData("""{ "sections": { "A": 1 } }""", "A")]
    [InlineData("""{ "sections": { "A": { "k": 1 } } }""", "A: k")]
    [InlineData("""{ "sections": { "A": {}, "A": {} } }""", "repeats")]
    [InlineData("""{ "sections": { "A": { "k": "1", "K": "2" } } }""", "repeats")]
    [InlineData("""{ "sections": { "A": { "": "1" } } }""", "empty name")]
    public void A_damaged_file_is_refused_with_a_message_that_names_it(string text, string why)
    {
        var path = Path.Combine(_folder, ClientConfig.FileName);

        var error = Assert.Throws<ConfigException>(() => Load(text));

        Assert.Contains(path, error.Message);
        Assert.Contains(why, error.Message);
    }

    [Fact]
    public void The_file_of_the_project_holds_the_section_R017_proposes()
    {
        var config = ClientConfig.Load(ProjectFile());

        Assert.Equal(["NHL_CTS_CONNECTION", "NHL_ROSTER"], config.Sections.Keys.Order(StringComparer.Ordinal));
        var section = Assert.Single(config.Sections, s => s.Key == "NHL_CTS_CONNECTION");
        Assert.Equal(
            ["CTS_AUTH_SERVER", "CTS_SKU", "CTS_XMSHD_APIKEY", "CTS_XMSHD_BASE_URL", "CTS_XMSHD_ENVIRONMENT"],
            section.Value.Keys.Order(StringComparer.Ordinal));
        // R-024: the sign-in address is on this PC and the product code a placeholder.
        Assert.Equal("https://127.0.0.1:42230", section.Value["CTS_AUTH_SERVER"]);
        Assert.Equal("HUTLOCAL-sku", section.Value["CTS_SKU"]);
        // The others stay empty: nothing for the game to contact.
        Assert.All(
            section.Value.Where(p => p.Key.StartsWith("CTS_XMSHD_", StringComparison.Ordinal)),
            p => Assert.Equal("", p.Value));
    }

    [Fact]
    public void The_file_of_the_project_answers_the_content_version_check_as_current()
    {
        var section = ClientConfig.Load(ProjectFile()).Sections["NHL_ROSTER"];

        Assert.Equal(["roster_h2h_crc", "tuner_h2h_crc"], section.Keys.Order(StringComparer.Ordinal));
        // R-026: the game's checksum of its roster data, and the tuner number of our profile.
        Assert.Matches("^[0-9A-Za-z]{54}$", section["roster_h2h_crc"]);
        Assert.Equal("0", section["tuner_h2h_crc"]);
    }

    [Theory]
    [InlineData("roster_h2h_crc")]
    [InlineData("tuner_h2h_crc")]
    public void A_content_version_of_the_project_file_has_a_comment_citing_R026(string name)
    {
        var lines = File.ReadAllLines(ProjectFile()).Select(l => l.Trim()).ToList();
        var at = lines.FindIndex(l => l.StartsWith($"\"{name}\"", StringComparison.Ordinal));
        Assert.True(at > 0, $"{name} is not in the file.");

        var comment = lines.Take(at).Reverse().TakeWhile(l => l.StartsWith("//", StringComparison.Ordinal));

        Assert.Contains(comment, l => l.Contains("R-026", StringComparison.Ordinal));
    }

    private static string ProjectFile()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        return Path.Combine(folder, "config", ClientConfig.FileName);
    }

    private ClientConfig Load(string text)
    {
        var path = Path.Combine(_folder, ClientConfig.FileName);
        File.WriteAllText(path, text);
        return ClientConfig.Load(path);
    }
}
