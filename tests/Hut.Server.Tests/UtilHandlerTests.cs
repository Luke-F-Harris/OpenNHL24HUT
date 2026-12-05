using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server.Tests;

public sealed class UtilHandlerTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_796_000_000);

    [Fact]
    public void The_ping_reply_holds_the_server_time_in_seconds()
    {
        var result = Dispatch(Defaults(), UtilHandlers.Ping);

        Assert.True(result.Handled);
        var field = Assert.Single(Body(result).Fields);
        Assert.Equal("STIM", field.Tag);
        Assert.Equal(1_796_000_000, Assert.IsType<TdfInteger>(field.Value).Value);
    }

    // The name check before a rename and a new lineup (R-037 section 2): every text passes.
    [Fact]
    public void The_profanity_check_passes_every_text_and_gives_it_back()
    {
        var result = Dispatch(Defaults(), UtilHandlers.FilterForProfanity, Check("first name", "second"));

        Assert.True(result.Handled);
        var body = Body(result);
        Assert.Equal(["CTDT", "TLST"], body.Fields.Select(f => f.Tag));
        Assert.Equal(0, Assert.IsType<TdfInteger>(body.Fields[0].Value).Value);
        var items = Assert.IsType<TdfList>(body.Fields[1].Value).Items.Cast<TdfStruct>().ToList();
        Assert.Equal(2, items.Count);
        foreach (var (item, text) in items.Zip(["first name", "second"]))
        {
            Assert.Equal(["DIRT", "ISCR", "UTXT"], item.Fields.Select(f => f.Tag));
            Assert.Equal(0, Assert.IsType<TdfInteger>(item.Fields[0].Value).Value);
            Assert.Equal(text, Assert.IsType<TdfText>(item.Fields[2].Value).Value);
        }
    }

    [Fact]
    public void A_profanity_check_without_texts_is_not_answered()
    {
        var result = Dispatch(Defaults(), UtilHandlers.FilterForProfanity);

        Assert.False(result.Handled);
    }

    // As the game sends it: DIRT 2 before the check (R-037).
    private static TdfStruct Check(params string[] texts) => new(
    [
        new TdfField("CTDT", new TdfInteger(0)),
        new TdfField("TLST", new TdfList(TdfType.Message, texts
            .Select(text => (TdfValue)new TdfStruct(
            [
                new TdfField("DIRT", new TdfInteger(2)),
                new TdfField("ISCR", new TdfInteger(0)),
                new TdfField("UTXT", new TdfText(text)),
            ]))
            .ToList())),
    ]);

    [Fact]
    public void The_preAuth_reply_holds_the_proposed_fields_with_the_default_values()
    {
        var result = Dispatch(Defaults(), UtilHandlers.PreAuth);

        Assert.True(result.Handled);
        var (clientId, pairs) = PreAuth(Body(result));
        Assert.Equal("HUTLOCAL-client-id", clientId);
        // R-017: in name order, letter case ignored, which is how the game searches them.
        Assert.Equal(
            [
                ("APPEAR_OFFLINE_POLL_INTERVAL", "-1"),
                ("consoleClientId", "HUTLOCAL-client-id"),
                ("consoleClientSecret", "HUTLOCAL-client-secret"),
                ("GAMESETUP_MODE_KEY", "NHL_GAMETYPE"),
                ("identityRedirectUri", "http://127.0.0.1/hutlocal-redirect"),
                ("MAIN_HUB_FEATURED_TILE_1", "0"),
                ("MAIN_HUB_FEATURED_TILE_2", "0"),
                ("MAIN_HUB_FEATURED_TILE_3", "0"),
                ("MAIN_HUB_FEATURED_TILE_4", "0"),
                ("MAIN_HUB_RECOMMENDED_EXPERIENCED_1", "0"),
                ("MAIN_HUB_RECOMMENDED_EXPERIENCED_2", "0"),
                ("MAIN_HUB_RECOMMENDED_EXPERIENCED_3", "0"),
                ("MAIN_HUB_RECOMMENDED_EXPERIENCED_4", "0"),
                ("MAIN_HUB_RECOMMENDED_EXPERT_1", "0"),
                ("MAIN_HUB_RECOMMENDED_EXPERT_2", "0"),
                ("MAIN_HUB_RECOMMENDED_EXPERT_3", "0"),
                ("MAIN_HUB_RECOMMENDED_EXPERT_4", "0"),
                ("MAIN_HUB_RECOMMENDED_NEW_1", "0"),
                ("MAIN_HUB_RECOMMENDED_NEW_2", "0"),
                ("MAIN_HUB_RECOMMENDED_NEW_3", "0"),
                ("MAIN_HUB_RECOMMENDED_NEW_4", "0"),
                ("MAIN_HUB_RECOMMENDED_NOT_RECENT_1", "0"),
                ("MAIN_HUB_RECOMMENDED_NOT_RECENT_2", "0"),
                ("MAIN_HUB_RECOMMENDED_NOT_RECENT_3", "0"),
                ("MAIN_HUB_RECOMMENDED_NOT_RECENT_4", "0"),
                ("ONBOARDING_SETTINGS_ENABLED_HUT", "0"),
            ],
            pairs);
    }

    [Fact]
    public void The_preAuth_reply_holds_the_configured_values()
    {
        var config = HutConfig.Parse(
            """
            { "blaze": { "pre_auth": { "client_id": "mine",
              "config": { "b_key": "2", "B": "3", "a": "", "_z": "1" } } } }
            """,
            Path.GetTempPath()).Blaze;

        var (clientId, pairs) = PreAuth(Body(Dispatch(config, UtilHandlers.PreAuth)));

        Assert.Equal("mine", clientId);
        // '_' comes before the lower-case letters, as the game compares them.
        Assert.Equal([("_z", "1"), ("a", ""), ("B", "3"), ("b_key", "2")], pairs);
    }

    [Theory]
    [InlineData("""{ "blaze": { "pre_auth": { "client_id": 1 } } }""", "blaze.pre_auth.client_id")]
    [InlineData("""{ "blaze": { "pre_auth": { "config": [] } } }""", "blaze.pre_auth.config")]
    [InlineData("""{ "blaze": { "pre_auth": { "config": { "a": 0 } } } }""", "blaze.pre_auth.config: a")]
    [InlineData("""{ "blaze": { "pre_auth": { "config": { "a": "1", "A": "2" } } } }""", "repeats")]
    [InlineData("""{ "blaze": { "pre_auth": { "config": { "": "1" } } } }""", "empty name")]
    public void A_wrong_preAuth_setting_is_refused_by_name(string json, string named)
    {
        var error = Assert.Throws<ConfigException>(() => HutConfig.Parse(json, Path.GetTempPath()));

        Assert.Contains(named, error.Message);
    }

    [Fact]
    public void The_settings_file_of_the_project_holds_the_default_values()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var file = HutConfig.Load(Path.Combine(folder, "config", "hut.jsonc")).Blaze.PreAuth;
        var defaults = Defaults().PreAuth;

        Assert.Equal(defaults.ClientId, file.ClientId);
        Assert.Equal(defaults.Config, file.Config);
    }

    // R-020: missing means a profile request on every update; negative means no repeats.
    [Fact]
    public void The_settings_file_of_the_project_turns_the_repeated_profile_request_off()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Hut.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var config = HutConfig.Load(Path.Combine(folder, "config", "hut.jsonc")).Blaze;

        var (_, pairs) = PreAuth(Body(Dispatch(config, UtilHandlers.PreAuth)));

        Assert.Contains(("APPEAR_OFFLINE_POLL_INTERVAL", "-1"), pairs);
    }

    // R-032 and the owner's decision of 2026-12-03: sent with the value 0. Missing, the
    // job that asks for it fails.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_preAuth_reply_turns_the_onboarding_setting_of_HUT_off(bool fromTheProjectsFile)
    {
        var config = Defaults();
        if (fromTheProjectsFile)
        {
            var folder = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(folder, "Hut.sln")))
            {
                folder = Path.GetDirectoryName(folder)!;
            }

            var path = Path.Combine(folder, "config", "hut.jsonc");
            config = HutConfig.Load(path).Blaze;

            // The comment above the setting names the finding and the decision.
            var lines = File.ReadAllLines(path);
            var at = Array.FindIndex(lines, l => l.TrimStart().StartsWith("\"ONBOARDING_SETTINGS_ENABLED_HUT\"", StringComparison.Ordinal));
            Assert.True(at > 0);
            var comment = string.Join(
                ' ',
                lines.Take(at).Reverse().TakeWhile(l => l.TrimStart().StartsWith("//", StringComparison.Ordinal)).Reverse());
            Assert.Contains("R-032", comment);
            Assert.Contains("owner's decision", comment);
        }

        var (_, pairs) = PreAuth(Body(Dispatch(config, UtilHandlers.PreAuth)));

        Assert.Contains(("ONBOARDING_SETTINGS_ENABLED_HUT", "0"), pairs);
    }

    private static BlazeConfig Defaults() => HutConfig.Parse("{}", Path.GetTempPath()).Blaze;

    private static Dispatched Dispatch(BlazeConfig config, ushort command, TdfStruct? body = null)
    {
        var dispatcher = new Dispatcher(config, UtilHandlers.Create(config, new FixedClock()));
        return dispatcher.Dispatch(new Frame(UtilHandlers.Component, command, 5, FrameKind.Request)
        {
            Body = body is null ? ReadOnlyMemory<byte>.Empty : TdfEncoder.Encode(body),
        });
    }

    // Decoded from the reply's bytes, as the game would read them.
    private static TdfStruct Body(Dispatched result)
    {
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal((FrameKind.Reply, 5), (reply.Kind, reply.MessageNumber));
        return TdfDecoder.Decode(reply.Body.Span);
    }

    private static (string ClientId, List<(string, string)> Pairs) PreAuth(TdfStruct body)
    {
        Assert.Equal(["CLID", "CONF"], body.Fields.Select(f => f.Tag));
        var section = Assert.IsType<TdfStruct>(body.Fields[1].Value);
        var field = Assert.Single(section.Fields);
        Assert.Equal("CONF", field.Tag);
        var map = Assert.IsType<TdfMap>(field.Value);
        Assert.Equal((TdfType.Text, TdfType.Text), (map.KeyType, map.ValueType));
        return (
            Assert.IsType<TdfText>(body.Fields[0].Value).Value,
            [.. map.Entries.Select(e => (((TdfText)e.Key).Value, ((TdfText)e.Value).Value))]);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
