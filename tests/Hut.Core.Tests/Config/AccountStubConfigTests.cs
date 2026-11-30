using Hut.Core.Config;

namespace Hut.Core.Tests.Config;

public sealed class AccountStubConfigTests
{
    private const string Default = "HUTLOCAL-auth-code";

    [Theory]
    [InlineData("{}", Default)]
    [InlineData("""{ "account": {} }""", Default)]
    [InlineData("""{ "account": { "auth_code": "HUTLOCAL-other" } }""", "HUTLOCAL-other")]
    public void The_code_of_the_account_reply_is_read(string settings, string expected) =>
        Assert.Equal(expected, Parse(settings).AccountAuthCode);

    [Theory]
    [InlineData("""{ "account": { "auth_code": "" } }""")]
    [InlineData("""{ "account": { "auth_code": 5 } }""")]
    [InlineData("""{ "account": 5 }""")]
    public void A_code_the_game_would_not_take_is_refused(string settings)
    {
        var error = Assert.Throws<ConfigException>(() => Parse(settings));

        Assert.Contains("account", error.Message);
    }

    [Fact]
    public void The_committed_config_file_holds_the_placeholder()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var text = File.ReadAllText(Path.Combine(folder, "config", "hut.jsonc"));

        Assert.Contains($"\"auth_code\": \"{Default}\"", text);
        Assert.Equal(Default, HutConfig.Parse(text, folder).AccountAuthCode);
    }

    private static HutConfig Parse(string settings) => HutConfig.Parse(settings, Path.GetTempPath());
}
