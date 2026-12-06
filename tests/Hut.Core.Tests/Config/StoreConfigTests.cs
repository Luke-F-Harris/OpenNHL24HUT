using Hut.Core.Config;

namespace Hut.Core.Tests.Config;

/// <summary>The settings of the store's replies (T-126).</summary>
public sealed class StoreConfigTests
{
    [Fact]
    public void Left_out_packs_open_and_the_errors_are_those_of_R_038() =>
        Assert.Equal(new StoreConfig(true, 329828, 1, 198756), Parse("{}"));

    [Fact]
    public void The_settings_are_read() => Assert.Equal(
        new StoreConfig(false, 7, 9, 5),
        Parse(Store(
            """{ "open_packs": false, "not_enough_coins_error_code": 7, "refusal_error_code": 9, "active_card_error_code": 5 }""")));

    [Theory]
    [InlineData("""{ "not_enough_coins_error_code": 0 }""")]
    [InlineData("""{ "refusal_error_code": 0 }""")]
    [InlineData("""{ "active_card_error_code": 0 }""")]
    [InlineData("""{ "open_packs": 1 }""")]
    public void An_error_of_0_which_means_success_or_a_wrong_kind_of_value_is_refused(string store) =>
        Assert.Throws<ConfigException>(() => Parse(Store(store)));

    [Fact]
    public void The_project_file_holds_the_settings_with_opening_on()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var path = Path.Combine(folder, "config", "hut.jsonc");

        Assert.Contains("\"open_packs\"", File.ReadAllText(path));
        Assert.Equal(StoreConfig.Default, HutConfig.Load(path).Blaze.Store);
    }

    private static StoreConfig Parse(string json) => HutConfig.Parse(json, Path.GetTempPath()).Blaze.Store;

    private static string Store(string store) => $$"""{ "blaze": { "card_house": { "store": {{store}} } } }""";
}
