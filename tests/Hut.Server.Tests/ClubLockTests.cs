using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Hut.Data;

namespace Hut.Server.Tests;

/// <summary>
/// The server marks the club database as in use for as long as it runs, so that hut-admin
/// backup, restore and reset refuse (T-105, REQ-102).
/// </summary>
public sealed class ClubLockTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("hut-club-lock-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string DbPath => ClubStore.PathIn(Path.Combine(_folder, "local"));

    [Fact]
    public async Task A_running_server_keeps_maintenance_out_until_it_ends()
    {
        using var server = Start();
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            string? line;
            do
            {
                line = await server.StandardOutput.ReadLineAsync(limit.Token);
                Assert.True(line is not null, "the server ended before it was ready");
            }
            while (line != "Ready.");

            Assert.Throws<ClubStoreException>(() => ClubMaintenance.Begin(DbPath));
        }
        finally
        {
            // Ended outright, as scripts\stop-server.ps1 does.
            server.Kill(entireProcessTree: true);
            await server.WaitForExitAsync();
        }

        ClubMaintenance.Begin(DbPath).Dispose();
    }

    [Fact]
    public async Task The_server_does_not_start_while_the_club_is_being_worked_on()
    {
        using var maintenance = ClubMaintenance.Begin(DbPath);
        using var server = Start();
        var error = server.StandardError.ReadToEndAsync();
        _ = server.StandardOutput.ReadToEndAsync();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await server.WaitForExitAsync(limit.Token);
        }
        finally
        {
            if (!server.HasExited)
            {
                server.Kill(entireProcessTree: true);
            }
        }

        Assert.Equal(1, server.ExitCode);
        Assert.Contains("hut-admin", await error);
        Assert.False(File.Exists(DbPath));
    }

    private Process Start()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        // Relative paths in a settings file start at the parent of its folder.
        var config = Path.Combine(_folder, "config", "hut.jsonc");
        Directory.CreateDirectory(Path.GetDirectoryName(config)!);
        File.WriteAllText(
            config,
            $$"""{ "server": { "listeners": [ { "name": "test", "port": {{port}} } ] }, "paths": { "local_root": "local" } }""");
        return Process.Start(new ProcessStartInfo("dotnet")
        {
            ArgumentList = { Path.Combine(AppContext.BaseDirectory, "Hut.Server.dll"), config },
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        })!;
    }
}
