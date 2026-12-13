using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Hut.Core;
using Hut.Core.Config;
using Hut.Core.Logging;
using Hut.Data;
using Hut.Server;

// Usage: Hut.Server [path to hut.jsonc [--log <file>]]
// Default config: config\hut.jsonc in the current folder. --log sends output to a file.
// Exit codes: 0 stopped normally, 1 could not start.
var configPath = args.Length > 0 ? args[0] : Path.Combine("config", "hut.jsonc");
var listeners = new List<IAsyncDisposable>();
ProtocolLog? log = null;
TlsCertificate? certificate = null;
StreamWriter? output = null;
ClubLock? clubLock = null;
try
{
    if (args is [_, "--log", var logPath])
    {
        output = new StreamWriter(new FileStream(logPath, FileMode.Create, FileAccess.Write, FileShare.Read))
        {
            AutoFlush = true,
        };
        Console.SetOut(TextWriter.Synchronized(output));
        Console.SetError(TextWriter.Synchronized(output));
        // A crash would otherwise be printed to a window nobody sees.
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Console.Error.WriteLine(e.ExceptionObject);
    }

    var config = HutConfig.Load(configPath);
    if (config.Listeners.Count == 0)
    {
        Console.Error.WriteLine("No listeners are configured (server.listeners).");
        return 1;
    }

    var redirector = Redirector.FromConfig(config);
    // The client settings file stands beside the config file.
    var clientConfigPath = Path.Combine(
        Path.GetDirectoryName(Path.GetFullPath(configPath))!, ClientConfig.FileName);
    var clientConfig = ClientConfig.Load(clientConfigPath);
    // The redirector listener also answers the EA Sports sign-in (R-024).
    var signIn = SportsSignIn.FromConfig(config, clientConfig);
    // The catalog (design 3.9): read only, made by hut-extract. A missing one fails the team creation only.
    var catalogPath = CatalogReader.PathIn(config.LocalRoot);
    // The club database (ADR-0002, T-093): made and migrated here; the balance must equal the ledger.
    var clubPath = ClubStore.PathIn(config.LocalRoot);
    // Held until the server ends, so that hut-admin backup, restore and reset refuse meanwhile (T-105).
    clubLock = ClubLock.ForServer(clubPath);
    var clubStore = ClubStore.Open(clubPath, catalogPath: catalogPath);
    clubStore.Verify();
    if (clubStore.MigrationBackupPath is { } earlier)
    {
        Console.WriteLine($"Club database moved to schema {clubStore.SchemaVersion}; the copy from before: {earlier}");
    }
    // The game groups: made through GameManager, set up through GameSetup (T-128, T-129).
    var gameGroups = new GameManagerHandlers.Groups(
        config.Blaze,
        new GroupNumbers(GroupNumbers.PathIn(config.LocalRoot), config.Blaze.MatchSetup.FirstGroupNumber).Next,
        TimeProvider.System);
    // The local Rivals ladder (T-152): it counts the finished matches (T-151).
    var ladder = new RivalsLadder(clubStore, catalogPath, config.Ladder, config.Packs, config.StarterClub);
    // The local Champions runs (T-176): they count their matches (T-178).
    var champions = new ChampionsRuns(clubStore, catalogPath, config.Champions, config.Packs, config.StarterClub);
    // The milestones' rewards (T-168, REQ-026), granted when the player collects them.
    var milestones = new MilestoneService(clubStore, catalogPath, config.Milestones, config.Packs, config.StarterClub);
    // The CPU opponents of the Rivals setups (T-150), stronger by what the division and streak add.
    var rivals = new RivalsOpponents(
        config.Blaze, config.StarterClub, config.Strength, catalogPath, clubStore,
        targetBonus: () => ladder.ForOpponent().Bonus, championsBonus: champions.OpponentBonus);
    // A request without a handler gets the configured default reply.
    var handlers = UtilHandlers.Create(config.Blaze, TimeProvider.System, clientConfig)
        .Concat(LoginHandlers.Create(config.Blaze, gameGroups, () => MatchHandlers.SessionBegins(clubStore, ladder, champions)))
        .Concat(OptInHandlers.Create())
        .Concat(CommerceHandlers.Create())
        .Concat(CardHouseHandlers.Create(
            config.Blaze, config.StarterClub, catalogPath, clubStore, TimeProvider.System, config.Strength, config.Packs,
            rivals, gameGroups, config.Ladder))
        // A played match: its registration, result and end, and the post-game screens (T-119).
        .Concat(MatchHandlers.Create(
            config.Blaze, config.Matches, config.StarterClub, catalogPath, clubStore, config.Strength,
            gameGroups, ladder, config.Milestones, champions))
        // The CPU difficulty of a Rivals match is that of the ladder's division (REQ-043, T-153).
        .Concat(GameSetupHandlers.Create(
            config.Blaze, gameGroups, rivals, () => config.Ladder.Difficulty(ladder.Standing().Division),
            config.Champions))
        .Concat(GameManagerHandlers.Create(gameGroups))
        .Concat(ObjectivesHandlers.Create(config.Milestones, config.Packs, clubStore, milestones))
        .Concat(ContentReporterHandlers.Create())
        .Concat(CompetitiveSeasonsHandlers.Create(config.Blaze))
        .ToDictionary();
    // The Champions screens of the saved club, from its stored run (T-177).
    CompetitiveSeasonsHandlers.AddScreens(handlers, clubStore, champions, config.Champions, TimeProvider.System);
    var removalAfter = TimeSpan.FromSeconds(config.Matches.RivalsRemovalAfterSeconds);
    var dispatcher = new Dispatcher(config.Blaze, handlers, () => gameGroups.RemovalOnKeepAlive(removalAfter));
    log = ProtocolLog.Create(config.LocalRoot);
    Console.WriteLine($"Hut.Server {ProductInfo.Version}; protocol log {log.FilePath}");
    Console.WriteLine(clientConfig.Sections.Count == 0
        ? $"Client settings: no sections ({clientConfigPath})"
        : $"Client settings: {string.Join(", ", clientConfig.Sections.Keys)} ({clientConfigPath})");
    Console.WriteLine(CatalogLine(catalogPath));
    var savedClub = clubStore.Load();
    Console.WriteLine(savedClub is null
        ? $"Club: none saved yet ({clubPath})"
        : $"Club: {savedClub.Name} [{savedClub.Abbreviation}], {savedClub.Coins} coins, "
        + $"{savedClub.Cards.Count} cards ({clubPath})");
    if (config.Listeners.Any(l => l.Tls))
    {
        certificate = TlsCertificate.Load(Path.Combine(config.LocalRoot, "certs", "server.pfx"));
        // scripts\start-server.ps1 records this name, so that stopping can remove the key.
        Console.WriteLine($"TLS key: {certificate.KeyName}");
    }

    foreach (var wanted in config.Listeners)
    {
        try
        {
            Responder? respond = redirector is not null && wanted.Name == Redirector.ListenerName
                ? signIn?.Before(redirector.Respond) ?? redirector.Respond
                : null;
            RawListener? listener = null;
            IPEndPoint? endPoint = null;
            if (wanted.Name == GrpcListener.AccountListenerName)
            {
                // The game's account connection is gRPC over TLS (R-019, ADR-0010).
                if (!wanted.Tls)
                {
                    Console.Error.WriteLine($"The '{wanted.Name}' listener needs \"tls\": true.");
                    return 1;
                }

                var account = await GrpcListener.StartAsync(
                    config.BindAddress,
                    wanted.Port,
                    wanted.Name,
                    log,
                    certificate!,
                    AccountHandlers.Create(config));
                listeners.Add(account);
                endPoint = account.LocalEndPoint;
            }
            else if (wanted.Name == Redirector.BlazeListenerName)
            {
                listener = BlazeListener.Start(
                    config.BindAddress,
                    wanted.Port,
                    wanted.Name,
                    log,
                    dispatcher,
                    config.Blaze.MaxPacketBytes,
                    wanted.Tls ? certificate : null);
            }
            else
            {
                listener = wanted.Tls
                    ? TlsListener.Start(config.BindAddress, wanted.Port, wanted.Name, log, certificate!, respond)
                    : RawListener.Start(config.BindAddress, wanted.Port, wanted.Name, log, respond: respond);
            }

            if (listener is not null)
            {
                listeners.Add(listener);
                endPoint = listener.LocalEndPoint;
            }

            Console.WriteLine($"Listening: {wanted.Name} on {endPoint}{(wanted.Tls ? " (TLS)" : "")}");
        }
        catch (Exception e) when (e is SocketException or IOException)
        {
            Console.Error.WriteLine($"Cannot listen on port {wanted.Port} ({wanted.Name}): {e.Message}");
            return 1;
        }
    }

    if (redirector is not null)
    {
        Console.WriteLine($"Redirector reply: {redirector.Description}");
    }

    Console.WriteLine(signIn is null
        ? "EA Sports sign-in: not answered (no CTS_AUTH_SERVER in the client settings)"
        : $"EA Sports sign-in: answered on the '{Redirector.ListenerName}' listener");

    // scripts\start-server.ps1 waits for this line.
    Console.WriteLine("Ready.");
    var stop = new TaskCompletionSource();
    void RequestStop(PosixSignalContext context)
    {
        context.Cancel = true;
        stop.TrySetResult();
    }

    using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, RequestStop);
    using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, RequestStop);
    await stop.Task;
    return 0;
}
catch (Exception e) when (e is ConfigException or ClubStoreException or IOException or UnauthorizedAccessException
    or System.Security.Cryptography.CryptographicException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
finally
{
    foreach (var listener in listeners)
    {
        await listener.DisposeAsync();
    }

    clubLock?.Dispose();
    certificate?.Dispose();
    log?.Dispose();
    output?.Flush();
}

// One line for the start-up log: whether team creation can read the catalog (counts only, no names).
static string CatalogLine(string catalogPath)
{
    try
    {
        return $"Catalog: {CatalogReader.Open(catalogPath).PlayerCount()} players ({catalogPath})";
    }
    catch (CatalogReadException e)
    {
        return $"Catalog: not usable, so team creation will fail ({e.Message})";
    }
}
