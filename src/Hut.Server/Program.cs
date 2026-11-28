using System.Net.Sockets;
using System.Runtime.InteropServices;
using Hut.Core;
using Hut.Core.Config;
using Hut.Core.Logging;
using Hut.Server;

// Usage: Hut.Server [path to hut.jsonc]   (default: config\hut.jsonc in the current folder)
// Exit codes: 0 stopped normally, 1 could not start.
var configPath = args.Length > 0 ? args[0] : Path.Combine("config", "hut.jsonc");
var listeners = new List<RawListener>();
ProtocolLog? log = null;
try
{
    var config = HutConfig.Load(configPath);
    if (config.Listeners.Count == 0)
    {
        Console.Error.WriteLine("No listeners are configured (server.listeners).");
        return 1;
    }

    log = ProtocolLog.Create(config.LocalRoot);
    Console.WriteLine($"Hut.Server {ProductInfo.Version}; protocol log {log.FilePath}");
    foreach (var wanted in config.Listeners)
    {
        try
        {
            var listener = RawListener.Start(config.BindAddress, wanted.Port, wanted.Name, log);
            listeners.Add(listener);
            Console.WriteLine($"Listening: {wanted.Name} on {listener.LocalEndPoint}");
        }
        catch (SocketException e)
        {
            Console.Error.WriteLine($"Cannot listen on port {wanted.Port} ({wanted.Name}): {e.Message}");
            return 1;
        }
    }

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
catch (Exception e) when (e is ConfigException or IOException or UnauthorizedAccessException)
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

    log?.Dispose();
}
