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
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var config = ClientConfig.Load(Path.Combine(folder, "config", ClientConfig.FileName));

        var section = Assert.Single(config.Sections);
        Assert.Equal("NHL_CTS_CONNECTION", section.Key);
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

    private ClientConfig Load(string text)
    {
        var path = Path.Combine(_folder, ClientConfig.FileName);
        File.WriteAllText(path, text);
        return ClientConfig.Load(path);
    }
}
