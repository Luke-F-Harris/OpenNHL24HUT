using System.Net.Sockets;
using System.Runtime.InteropServices;
using Hut.Core;
using Hut.Core.Config;
using Hut.Core.Logging;
using Hut.Server;

// Usage: Hut.Server [path to hut.jsonc [--log <file>]]
// Default config: config\hut.jsonc in the current folder. --log sends output to a file.
// Exit codes: 0 stopped normally, 1 could not start.
var configPath = args.Length > 0 ? args[0] : Path.Combine("config", "hut.jsonc");
var listeners = new List<RawListener>();
ProtocolLog? log = null;
TlsCertificate? certificate = null;
StreamWriter? output = null;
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
    // A request without a handler gets the configured default reply.
    var dispatcher = new Dispatcher(
        config.Blaze, UtilHandlers.Create(config.Blaze, TimeProvider.System, clientConfig));
    log = ProtocolLog.Create(config.LocalRoot);
    Console.WriteLine($"Hut.Server {ProductInfo.Version}; protocol log {log.FilePath}");
    Console.WriteLine(clientConfig.Sections.Count == 0
        ? $"Client settings: no sections ({clientConfigPath})"
        : $"Client settings: {string.Join(", ", clientConfig.Sections.Keys)} ({clientConfigPath})");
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
                ? redirector.Respond
                : null;
            RawListener listener;
            if (wanted.Name == Redirector.BlazeListenerName)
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
                // The game's account connection offers only HTTP/2 (R-019).
                listener = wanted.Tls
                    ? TlsListener.Start(
                        config.BindAddress,
                        wanted.Port,
                        wanted.Name,
                        log,
                        certificate!,
                        respond,
                        http2: wanted.Name == "account")
                    : RawListener.Start(config.BindAddress, wanted.Port, wanted.Name, log, respond: respond);
            }

            listeners.Add(listener);
            Console.WriteLine($"Listening: {wanted.Name} on {listener.LocalEndPoint}{(wanted.Tls ? " (TLS)" : "")}");
        }
        catch (SocketException e)
        {
            Console.Error.WriteLine($"Cannot listen on port {wanted.Port} ({wanted.Name}): {e.Message}");
            return 1;
        }
    }

    if (redirector is not null)
    {
        Console.WriteLine($"Redirector reply: {redirector.Description}");
    }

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
catch (Exception e) when (e is ConfigException or IOException or UnauthorizedAccessException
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

    certificate?.Dispose();
    log?.Dispose();
    output?.Flush();
}
