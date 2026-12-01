using Hut.Core.Config;

namespace Hut.Core.Tests.Config;

public sealed class ExtractConfigTests
{
    private static readonly string Base = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "hut-base"));

    [Fact]
    public void The_library_path_is_empty_by_default()
    {
        Assert.Equal("", HutConfig.Parse("{}", Base).OodleLibrary);
    }

    [Fact]
    public void An_absolute_path_is_kept_and_a_relative_one_starts_at_the_base_folder()
    {
        var absolute = Path.Combine(Path.GetTempPath(), "somewhere", "lib.dll");

        Assert.Equal(
            absolute,
            HutConfig.Parse($$"""{ "extract": { "oodle_library": {{System.Text.Json.JsonSerializer.Serialize(absolute)}} } }""", Base).OodleLibrary);
        Assert.Equal(
            Path.Combine(Base, "libs", "lib.dll"),
            HutConfig.Parse("""{ "extract": { "oodle_library": "libs/lib.dll" } }""", Base).OodleLibrary);
    }

    [Fact]
    public void A_blank_path_means_not_set()
    {
        Assert.Equal("", HutConfig.Parse("""{ "extract": { "oodle_library": "  " } }""", Base).OodleLibrary);
    }

    [Theory]
    [InlineData("""{ "extract": 1 }""")]
    [InlineData("""{ "extract": { "oodle_library": 5 } }""")]
    public void A_wrong_type_is_refused(string json)
    {
        Assert.Throws<ConfigException>(() => HutConfig.Parse(json, Base));
    }
}
