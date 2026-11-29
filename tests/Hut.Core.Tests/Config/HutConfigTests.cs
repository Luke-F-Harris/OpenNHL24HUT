using System.Net;
using Hut.Core.Config;

namespace Hut.Core.Tests.Config;

public class HutConfigTests
{
    private static readonly string BaseDirectory = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "hut-base"));

    private static readonly ListenerConfig[] Defaults =
    [
        new ListenerConfig("test", 42100),
        new ListenerConfig("redirector", 42230, Tls: true),
        new ListenerConfig("blaze", 42127),
    ];

    private static HutConfig Parse(string json) => HutConfig.Parse(json, BaseDirectory);

    private static string WithBindAddress(string address) =>
        $$"""{ "server": { "bind_address": "{{address}}" } }""";

    [Fact]
    public void Empty_object_loads_the_defaults()
    {
        var config = Parse("{}");

        Assert.Equal(IPAddress.Loopback, config.BindAddress);
        Assert.Equal(Defaults, config.Listeners);
        Assert.False(config.RedirectorSecure);
        Assert.Equal(Path.Combine(BaseDirectory, ".local"), config.LocalRoot);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void The_redirector_secure_setting_is_read(string written, bool expected)
    {
        var config = Parse($$"""{ "server": { "redirector": { "secure": {{written}} } } }""");

        Assert.Equal(expected, config.RedirectorSecure);
    }

    [Fact]
    public void Committed_config_file_loads_the_defaults_relative_to_the_repository()
    {
        var repo = FindRepository();

        var config = HutConfig.Load(Path.Combine(repo, "config", "hut.jsonc"));

        Assert.Equal(IPAddress.Loopback, config.BindAddress);
        Assert.Equal(Defaults, config.Listeners);
        Assert.False(config.RedirectorSecure);
        Assert.Equal(Path.Combine(repo, ".local"), config.LocalRoot);
    }

    [Fact]
    public void Values_in_the_file_replace_the_defaults()
    {
        var config = Parse("""
            {
              "server": { "listeners": [ { "name": "a", "port": 1 }, { "name": "b", "port": 65535 } ] },
              "paths": { "local_root": "elsewhere" }
            }
            """);

        Assert.Equal([new ListenerConfig("a", 1), new ListenerConfig("b", 65535)], config.Listeners);
        Assert.Equal(Path.Combine(BaseDirectory, "elsewhere"), config.LocalRoot);
    }

    [Fact]
    public void A_listener_uses_TLS_only_when_the_file_says_so()
    {
        var config = Parse("""
            { "server": { "listeners": [
              { "name": "a", "port": 1 },
              { "name": "b", "port": 2, "tls": true },
              { "name": "c", "port": 3, "tls": false } ] } }
            """);

        Assert.Equal([false, true, false], config.Listeners.Select(l => l.Tls));
    }

    [Fact]
    public void Comments_and_trailing_commas_do_not_break_loading()
    {
        var config = Parse("""
            // line comment
            {
              /* block comment */
              "server": {
                "bind_address": "::1", // after a value
              },
            }
            """);

        Assert.Equal(IPAddress.IPv6Loopback, config.BindAddress);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    public void Loopback_addresses_are_accepted(string address)
    {
        Assert.Equal(IPAddress.Parse(address), Parse(WithBindAddress(address)).BindAddress);
    }

    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("::")]
    [InlineData("192.168.1.20")]
    [InlineData("8.8.8.8")]
    [InlineData("localhost")]
    [InlineData("my-pc.lan")]
    [InlineData("")]
    public void Anything_but_a_loopback_address_is_rejected_naming_REQ_110(string address)
    {
        var error = Assert.Throws<ConfigException>(() => Parse(WithBindAddress(address)));

        Assert.Contains("REQ-110", error.Message);
        Assert.Contains($"'{address}'", error.Message);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{ "server": 5 }""")]
    [InlineData("""{ "server": { "bind_address": 127 } }""")]
    [InlineData("""{ "server": { "listeners": {} } }""")]
    [InlineData("""{ "server": { "listeners": [ { "port": 5 } ] } }""")]
    [InlineData("""{ "server": { "listeners": [ { "name": " ", "port": 5 } ] } }""")]
    [InlineData("""{ "server": { "listeners": [ { "name": "a" } ] } }""")]
    [InlineData("""{ "server": { "listeners": [ { "name": "a", "port": 0 } ] } }""")]
    [InlineData("""{ "server": { "listeners": [ { "name": "a", "port": 65536 } ] } }""")]
    [InlineData("""{ "server": { "listeners": [ { "name": "a", "port": 1.5 } ] } }""")]
    [InlineData("""{ "server": { "listeners": [ { "name": "a", "port": 5 }, { "name": "a", "port": 6 } ] } }""")]
    [InlineData("""{ "server": { "listeners": [ { "name": "a", "port": 5 }, { "name": "b", "port": 5 } ] } }""")]
    [InlineData("""{ "server": { "listeners": [ { "name": "a", "port": 5, "tls": "yes" } ] } }""")]
    [InlineData("""{ "server": { "redirector": true } }""")]
    [InlineData("""{ "server": { "redirector": { "secure": "no" } } }""")]
    [InlineData("""{ "paths": { "local_root": "" } }""")]
    public void Invalid_content_is_rejected(string json)
    {
        Assert.Throws<ConfigException>(() => Parse(json));
    }

    [Fact]
    public void A_missing_file_is_reported_with_its_path()
    {
        var path = Path.Combine(BaseDirectory, "config", "missing.jsonc");

        var error = Assert.Throws<ConfigException>(() => HutConfig.Load(path));

        Assert.Contains(path, error.Message);
    }

    private static string FindRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Hut.sln")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("Hut.sln not found above the test folder");
    }
}
