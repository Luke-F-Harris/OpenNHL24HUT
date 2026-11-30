using Hut.Core.Config;

namespace Hut.Core.Tests.Config;

public sealed class AccountTokenConfigTests
{
    [Fact]
    public void The_defaults_are_placeholders_and_a_lifetime_of_30_days()
    {
        var config = Parse("{}");

        Assert.Equal("HUTLOCAL-login-code", config.AccountLoginCode);
        Assert.Equal(2_592_000, config.AccountTokenLifetimeSeconds);
    }

    [Fact]
    public void Both_values_are_read()
    {
        var config = Parse(
            """{ "account": { "login_code": "HUTLOCAL-other", "token_lifetime_seconds": 600 } }""");

        Assert.Equal("HUTLOCAL-other", config.AccountLoginCode);
        Assert.Equal(600, config.AccountTokenLifetimeSeconds);
    }

    [Theory]
    [InlineData("""{ "account": { "login_code": "" } }""", "account.login_code")]
    [InlineData("""{ "account": { "login_code": 5 } }""", "account.login_code")]
    // The code goes into a web address as it is.
    [InlineData("""{ "account": { "login_code": "a&b" } }""", "account.login_code")]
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
