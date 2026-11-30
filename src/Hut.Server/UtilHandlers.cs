using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// Answers the Util requests the game sends first on a Blaze connection, with the
/// contents R-017 proposes. Field names and tags are the binary's (R-014).
/// </summary>
public static class UtilHandlers
{
    public const ushort Component = 9;
    public const ushort FetchClientConfig = 1;
    public const ushort Ping = 2;
    public const ushort PreAuth = 7;

    public static Dictionary<(ushort Component, ushort Command), BlazeHandler> Create(
        BlazeConfig config, TimeProvider clock, ClientConfig? clientConfig = null) => new()
        {
            [(Component, FetchClientConfig)] = request => Section(clientConfig ?? ClientConfig.Empty, request),
            // serverTime; that its unit is seconds since 1970 is inferred from the name.
            [(Component, Ping)] = _ => new BlazeReply(new TdfStruct(
                [new TdfField("STIM", new TdfInteger((uint)clock.GetUtcNow().ToUnixTimeSeconds()))])),
            [(Component, PreAuth)] = _ => new BlazeReply(new TdfStruct(
            [
                new TdfField("CLID", new TdfText(config.PreAuth.ClientId)),
                new TdfField("CONF", ConfigSection(config.PreAuth.Config)),
            ])),
        };

    // The request names the section in CFID (R-014). One the file lacks, or a request
    // without a name, gets an empty list.
    private static BlazeReply Section(ClientConfig file, BlazeRequest request)
    {
        var name = request.Body.Fields.FirstOrDefault(f => f.Tag == "CFID")?.Value is TdfText text
            ? text.Value
            : "";
        return file.Sections.TryGetValue(name, out var pairs)
            ? new BlazeReply(ConfigSection(pairs))
            : new BlazeReply(
                ConfigSection(new Dictionary<string, string>()),
                Note: $"the client settings file has no section '{name}': an empty list");
    }

    /// <summary>
    /// A FetchConfigResponse: one map of names to values. The game halves the map to find
    /// a name, comparing in lower case, so the pairs go out in that order (R-017).
    /// </summary>
    public static TdfStruct ConfigSection(IReadOnlyDictionary<string, string> pairs) => new(
    [
        new TdfField("CONF", new TdfMap(
            TdfType.Text,
            TdfType.Text,
            [.. pairs.OrderBy(p => p.Key.ToLowerInvariant(), StringComparer.Ordinal)
                .Select(p => ((TdfValue)new TdfText(p.Key), (TdfValue)new TdfText(p.Value)))])),
    ]);
}
