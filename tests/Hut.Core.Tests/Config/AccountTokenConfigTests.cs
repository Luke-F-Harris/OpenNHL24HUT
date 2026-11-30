using Hut.Core.Config;

namespace Hut.Core.Tests.Config;

public sealed class AccountTokenConfigTests
{
    [Fact]
    public void The_default_lifetime_is_30_days()
    {
        var config = Parse("{}");

        Assert.Equal(2_592_000, config.AccountTokenLifetimeSeconds);
    }

    [Fact]
    public void The_lifetime_is_read()
    {
        var config = Parse("""{ "account": { "token_lifetime_seconds": 600 } }""");

        Assert.Equal(600, config.AccountTokenLifetimeSeconds);
    }

    [Theory]
    // R-021: the game warns about a token with 300 seconds or less left, and renews one
    // past half its life.
    [InlineData("""{ "account": { "token_lifetime_seconds": 599 } }""", "account.token_lifetime_seconds")]
    [InlineData("""{ "account": { "token_lifetime_seconds": "600" } }""", "account.token_lifetime_seconds")]
    public void A_value_that_would_not_work_is_refused(string settings, string named)
    {
        var error = Assert.Throws<ConfigException>(() => Parse(settings));

        Assert.Contains(named, error.Message);
    }

    private static HutConfig Parse(string settings) => HutConfig.Parse(settings, Path.GetTempPath());
}
