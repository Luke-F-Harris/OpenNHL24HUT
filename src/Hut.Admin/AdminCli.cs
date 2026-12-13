using Hut.Core.Config;
using Hut.Data;

namespace Hut.Admin;

/// <summary>The command line of hut-admin.</summary>
public static class AdminCli
{
    private const string Usage = """
        Usage: hut-admin unhandled [--log <file or folder>] [--show <component>.<command>[:<n>]]
                                   [--config <path to hut.jsonc>]
               hut-admin roster-crc [--config <path to hut.jsonc>]
               hut-admin club [--config <path to hut.jsonc>]
               hut-admin backup [--config <path to hut.jsonc>]
               hut-admin restore <backup file> [--config <path to hut.jsonc>]
               hut-admin reset [--config <path to hut.jsonc>]
               hut-admin reset-milestones [--config <path to hut.jsonc>]

        Lists the Blaze requests nothing in the server handled. With --show, prints one of
        them decoded: the first of that kind, or the n-th. Without --log, every session in
        logs\protocol of the local data folder is read; --config names the settings file
        (default config\hut.jsonc in the current folder).

        roster-crc prints the roster checksum of the game running in our own emulator. It
        only reads that process's memory and changes nothing.

        club prints the saved club: name, abbreviation, coins, cards, unopened packs, lineups,
        milestone progress and stored matches (the players' names come from catalog.db and appear on the console
        only). It reads club.db and catalog.db in the data folder of the local data folder and
        changes nothing; a club.db of an earlier schema is shown as the server will move it at its next start.

        backup writes a checked, dated copy of club.db to data\backups. restore puts such a
        file back as club.db, after copying the current one there; a damaged file is refused
        and nothing changes. reset asks you to type "reset", copies club.db there and removes
        it, so that there is no club. reset-milestones asks the same, copies club.db there and
        clears the milestone progress only. All four refuse while the server runs.
        """;

    /// <returns>0, or 1 when the command could not be carried out.</returns>
    /// <param name="input">Where reset reads its confirmation; without it, nothing is confirmed.</param>
    public static int Run(string[] args, TextWriter output, TextWriter error, TextReader? input = null)
    {
        string? backupFile = null;
        if (args is ["restore", var file, .. var after] && !file.StartsWith("--", StringComparison.Ordinal))
        {
            backupFile = file;
            args = ["restore", .. after];
        }

        if (args is not [("unhandled" or "roster-crc" or "club" or "backup" or "restore" or "reset" or "reset-milestones") and var command, .. var rest]
            || (command == "restore" && backupFile is null)
            || Options(rest) is not { } options
            || (command != "unhandled" && options.Keys.Any(k => k != "--config")))
        {
            error.WriteLine(Usage);
            return 1;
        }

        ShowRequest? show = null;
        if (options.TryGetValue("--show", out var wanted) && (show = ShowRequest.Parse(wanted)) is null)
        {
            error.WriteLine(Usage);
            return 1;
        }

        try
        {
            HutConfig Config() =>
                HutConfig.Load(options.GetValueOrDefault("--config", Path.Combine("config", "hut.jsonc")));

            if (command == "roster-crc")
            {
                var program = Path.Combine(Config().LocalRoot, "emu", "nhl24.exe");
                return RosterCrcCommand.Run(OurGame.Memory(program), output, error);
            }

            if (command == "club")
            {
                var config = Config();
                var local = config.LocalRoot;
                var catalogFile = CatalogReader.PathIn(local);
                return ClubCommand.Run(
                    ClubStore.Preview(ClubStore.PathIn(local), catalogFile),
                    File.Exists(catalogFile) ? CatalogReader.Open(catalogFile) : null,
                    config.Ladder,
                    config.Champions,
                    config.Milestones,
                    config.Packs,
                    output,
                    error);
            }

            if (command is "backup" or "restore" or "reset" or "reset-milestones")
            {
                using var club = ClubMaintenance.Begin(ClubStore.PathIn(Config().LocalRoot));
                return command switch
                {
                    "backup" => ClubMaintenanceCommands.Backup(club, output),
                    "restore" => ClubMaintenanceCommands.Restore(club, backupFile!, output),
                    "reset-milestones" => ClubMaintenanceCommands.ResetMilestones(club, input ?? TextReader.Null, output),
                    _ => ClubMaintenanceCommands.Reset(club, input ?? TextReader.Null, output),
                };
            }

            if (!options.TryGetValue("--log", out var path))
            {
                var config = Config();
                path = Path.Combine(config.LocalRoot, "logs", "protocol");
            }

            return UnhandledCommand.Run(path, show, output, error);
        }
        catch (Exception e) when (e is ConfigException or ClubStoreException or CatalogReadException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine(e.Message);
            return 1;
        }
    }

    // Null unless the arguments are known options, each once and with a value.
    private static Dictionary<string, string>? Options(string[] args)
    {
        var options = new Dictionary<string, string>();
        for (var i = 0; i < args.Length; i += 2)
        {
            if (args[i] is not ("--log" or "--show" or "--config")
                || i + 1 >= args.Length
                || !options.TryAdd(args[i], args[i + 1]))
            {
                return null;
            }
        }

        return options;
    }
}
