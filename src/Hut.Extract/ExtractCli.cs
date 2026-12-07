using Hut.Core.Config;
using Hut.Extract.Archive;
using Hut.Extract.Catalog;
using Hut.Extract.Database;

namespace Hut.Extract;

/// <summary>
/// The command line of hut-extract. The real command is <c>extract</c> (T-098, also the default when only a
/// game folder is given); <c>index</c> (T-094), <c>chunks</c> (T-095, T-096) and <c>players</c> (T-097) are
/// read-only diagnostics, and <c>check</c> summarizes a written catalog.
/// </summary>
public static class ExtractCli
{
    private const int SampleNames = 5;

    private const string Usage = """
        Usage: hut-extract [extract] <game folder> [--config <hut.jsonc>]
               hut-extract check [<catalog.db>] [--config <hut.jsonc>]
               hut-extract index <game folder>
               hut-extract chunks <game folder> <file name> [--list <loose-file list>] [--config <hut.jsonc>]
               hut-extract players <game folder> [--config <hut.jsonc>]

        extract (the default) runs the whole chain on the game folder (read-only) and writes catalog.db
        in the data folder of the local data folder (paths.local_root of the settings file, default
        .local; <local>\data\catalog.db, next to club.db). It needs the Oodle library you already have
        (extract.oodle_library of the settings file; --config names another file, default config\hut.jsonc).
        The catalog is written to a temporary file and replaces catalog.db only when complete, so a failed
        run leaves the old one; a second run gives the same rows. It prints counts only, never names.
        check prints the counts and a content hash (an ordered dump of all rows, not the file bytes) of a
        catalog.db (default: the one in the local data folder), so two runs can be compared.

        index reads the archive index files of the game folder (read-only) and prints counts:
        index files, bundles, assets by kind, the distinct named assets, bundles that could not
        be read, and a few asset names. It writes nothing.

        chunks finds the blocks that make up one loose file of the game, for example
        gamemodes/database/t3db/nhl_game.db, and prints their count and sizes (stored and
        unpacked), the chunk they are in and which layer it comes from. With the library it also unpacks the file in memory and prints its size and first four
        bytes. It writes nothing. The
        list of loose files is itself packed with Oodle, so it is unpacked with the Oodle library
        you already have, whose path is the setting extract.oodle_library of the settings file
        (--config, default config\hut.jsonc); the library is loaded where it is and never copied.
        With --list <file> the list is given already unpacked and no library is needed.

        players unpacks the roster database (gamemodes/database/t3db/nhl_game.db) and its description
        file in memory, reads the player tables and prints counts and, for five players, numbers only
        (never names). It needs the Oodle library like chunks does. It writes nothing.
        """;

    /// <returns>0, or 1 when the command could not be carried out.</returns>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        var options = new Dictionary<string, string>();
        var positional = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "--list" or "--config" && i + 1 < args.Length)
            {
                if (!options.TryAdd(args[i], args[++i]))
                {
                    positional.Add("?");
                }
            }
            else
            {
                positional.Add(args[i]);
            }
        }

        if (positional is ["check"] or ["check", _])
        {
            return !options.ContainsKey("--list")
                ? Check(positional.Count == 2 ? positional[1] : null, options.GetValueOrDefault("--config"), output, error)
                : Usage1(error);
        }

        if (positional is [var only] && only is not ("extract" or "index" or "chunks" or "players"))
        {
            positional.Insert(0, "extract");
        }

        var valid = positional switch
        {
            ["index", _] => options.Count == 0,
            ["extract", _] => !options.ContainsKey("--list"),
            ["chunks", _, _] => true,
            ["players", _] => !options.ContainsKey("--list"),
            _ => false,
        };
        if (!valid)
        {
            error.WriteLine(Usage);
            return 1;
        }

        var gameFolder = positional[1];
        if (!Directory.Exists(gameFolder))
        {
            error.WriteLine($"The game folder '{gameFolder}' does not exist.");
            return 1;
        }

        byte[]? list = null;
        OodleDecompressor? oodle = null;
        HutConfig? settings = null;
        if (positional[0] is "chunks" or "players" or "extract")
        {
            if (options.TryGetValue("--list", out var listPath))
            {
                if (!File.Exists(listPath))
                {
                    error.WriteLine($"The list file '{listPath}' does not exist.");
                    return 1;
                }

                list = File.ReadAllBytes(listPath);
            }
            else
            {
                try
                {
                    settings = HutConfig.Load(options.GetValueOrDefault("--config", Path.Combine("config", "hut.jsonc")));
                    oodle = OodleDecompressor.Open(settings.OodleLibrary);
                }
                catch (Exception e) when (e is ConfigException or OodleLibraryException)
                {
                    error.WriteLine(e.Message);
                    return 1;
                }
            }
        }

        using var unpacker = oodle;
        using var source = new GameFolderSource(gameFolder);
        var index = new ArchiveIndex(source);
        if (positional[0] == "index")
        {
            return Index(index, output, error);
        }

        if (positional[0] == "players")
        {
            return Players(index, unpacker!, output, error);
        }

        if (positional[0] == "extract")
        {
            return Extract(index, unpacker!, CatalogPath(settings!.LocalRoot), output, error);
        }

        return Chunks(index, positional[2], list, unpacker, output, error);
    }

    private static int Usage1(TextWriter error)
    {
        error.WriteLine(Usage);
        return 1;
    }

    /// <summary>catalog.db in the data folder of the local data folder, next to club.db (ADR-0002).</summary>
    public static string CatalogPath(string localRoot) => Path.Combine(localRoot, "data", "catalog.db");

    /// <summary>
    /// The whole chain: index, chunks, loose-file list, the roster database and its description unpacked in
    /// memory, the players, teams, stock jerseys and portrait names, then the catalog written to <paramref name="catalogPath"/>.
    /// Counts only are printed.
    /// </summary>
    public static int Extract(ArchiveIndex index, IBlockDecompressor decompressor, string catalogPath, TextWriter output, TextWriter error)
    {
        try
        {
            var chunks = ChunkTable.Build(index);
            var files = LooseFileList.Load(index, chunks, decompressor);
            byte[] Unpack(string name)
            {
                var file = files.LastOrDefault(f => f.Name == name)
                    ?? throw new ArchiveFormatException($"The file '{name}' is not in the loose-file list");
                return FileChunks.Locate(index.Source, chunks, file).Unpack(index.Source, decompressor);
            }

            var database = Unpack(RosterDatabase);
            var description = Unpack(RosterDescription);
            var portraits = PortraitScan.Find(index);
            return WriteCatalog(database, description, portraits, catalogPath, output, error);
        }
        catch (ArchiveFormatException e)
        {
            error.WriteLine($"The catalog could not be built: {e.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Reads players, teams and stock jerseys from the bytes of a roster database and its description and writes the catalog
    /// atomically (see <see cref="CatalogWriter.Write"/>). Prints counts only, never names.
    /// </summary>
    public static int WriteCatalog(byte[] database, byte[] description, IReadOnlySet<int> portraits, string catalogPath, TextWriter output, TextWriter error)
    {
        try
        {
            var db = T3dbDatabase.Open(database, description);
            var players = PlayerCatalog.Read(db);
            var teams = TeamCatalog.Read(db);
            CatalogWriter.Write(catalogPath, players.Players, portraits, teams, JerseyCatalog.Read(db));
            var counts = CatalogWriter.Count(catalogPath);
            output.WriteLine($"Catalog written: {counts.Players} players ({counts.WithPortrait} with a portrait asset), {counts.Attributes} attribute values, {counts.Teams} teams, {counts.JerseyNumbers} jersey numbers, {counts.StockJerseys} stock jerseys, format version {counts.SchemaVersion}; {players.WithoutRatings} players without a rating record");
            output.WriteLine($"Content hash: {CatalogWriter.ContentHash(catalogPath)}");
            return 0;
        }
        catch (Exception e) when (e is ArchiveFormatException or CatalogException)
        {
            error.WriteLine($"The catalog could not be built: {e.Message}");
            return 1;
        }
    }

    /// <summary>Prints the counts and the content hash of a catalog file.</summary>
    public static int Check(string? catalogPath, string? configPath, TextWriter output, TextWriter error)
    {
        try
        {
            catalogPath ??= CatalogPath(HutConfig.Load(configPath ?? Path.Combine("config", "hut.jsonc")).LocalRoot);
            var counts = CatalogWriter.Count(catalogPath);
            output.WriteLine($"Catalog: {counts.Players} players ({counts.WithPortrait} with a portrait asset), {counts.Attributes} attribute values, {counts.Teams} teams, {counts.JerseyNumbers} jersey numbers, {counts.StockJerseys} stock jerseys, format version {counts.SchemaVersion}");
            output.WriteLine($"Content hash: {CatalogWriter.ContentHash(catalogPath)}");
            return 0;
        }
        catch (Exception e) when (e is ConfigException or CatalogException)
        {
            error.WriteLine(e.Message);
            return 1;
        }
    }

    /// <summary>The roster database and its description file, as they are named in the loose-file list.</summary>
    public const string RosterDatabase = "gamemodes/database/t3db/nhl_game.db";

    public const string RosterDescription = "gamemodes/database/t3db/nhl_game-meta.xml";

    /// <summary>
    /// The whole path for the manual step: index, chunks, loose-file list, the two files unpacked in
    /// memory with <paramref name="decompressor"/>, then <see cref="PlayerReport"/>.
    /// </summary>
    public static int Players(ArchiveIndex index, IBlockDecompressor decompressor, TextWriter output, TextWriter error)
    {
        try
        {
            var chunks = ChunkTable.Build(index);
            var files = LooseFileList.Load(index, chunks, decompressor);
            byte[] Unpack(string name)
            {
                var file = files.LastOrDefault(f => f.Name == name)
                    ?? throw new ArchiveFormatException($"The file '{name}' is not in the loose-file list");
                return FileChunks.Locate(index.Source, chunks, file).Unpack(index.Source, decompressor);
            }

            var database = Unpack(RosterDatabase);
            var description = Unpack(RosterDescription);
            output.WriteLine($"Unpacked in memory: {RosterDatabase} {database.Length} bytes, {RosterDescription} {description.Length} bytes");
            return PlayerReport(database, description, output, error);
        }
        catch (ArchiveFormatException e)
        {
            error.WriteLine($"The players could not be read: {e.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Reads the player tables from the bytes of a database and its description and prints counts and the
    /// numbers of five players spread over the table. Names are never printed.
    /// </summary>
    public static int PlayerReport(byte[] database, byte[] description, TextWriter output, TextWriter error)
    {
        try
        {
            var db = T3dbDatabase.Open(database, description);
            var catalog = PlayerCatalog.Read(db);
            var players = catalog.Players;
            output.WriteLine($"Tables in the database: {db.TableCount}");
            output.WriteLine($"Players: {players.Count} ({players.Count(p => p.IsGoalie)} goalies; without a rating record: {catalog.WithoutRatings})");
            output.WriteLine("By position (0 C, 1 LW, 2 RW, 3 LD, 4 RD, 5 G): " + string.Join(", ", players.GroupBy(p => p.Position).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}")));
            output.WriteLine($"Distinct teams: {players.Select(p => p.Team).Distinct().Count()}; distinct game numbers: {players.Select(p => p.GameId).Distinct().Count()}; distinct picture numbers: {players.Select(p => p.ArtId).Distinct().Count()}");
            output.WriteLine("Fields read per player: game_id, artid, firstname, lastname, positionprimary, team, skill_overall, jersey, and the skill_ and c_ columns of the rating record");
            foreach (var (label, group) in new[] { ("Skater", players.Where(p => !p.IsGoalie && p.Overall is not null)), ("Goalie", players.Where(p => p.IsGoalie && p.Overall is not null)) })
            {
                var sample = group.FirstOrDefault();
                if (sample is not null)
                {
                    output.WriteLine($"{label} attribute columns ({sample.Attributes.Count}): {string.Join(", ", sample.Attributes.Keys.Order(StringComparer.Ordinal))}");
                }
            }

            for (var i = 0; i < 5 && players.Count > 0; i++)
            {
                var p = players[i * players.Count / 5];
                var some = string.Join(", ", p.Attributes.OrderBy(a => a.Key, StringComparer.Ordinal).Take(4).Select(a => $"{a.Key} {a.Value}"));
                output.WriteLine($"  game_id {p.GameId}, artid {p.ArtId}, position {p.Position}, team {p.Team}, skill_overall {p.Overall?.ToString() ?? "none"}; first columns: {some}");
            }

            return 0;
        }
        catch (ArchiveFormatException e)
        {
            error.WriteLine($"The players could not be read: {e.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Finds the blocks of one loose file and prints their count and sizes. The loose-file list is
    /// <paramref name="list"/> (already unpacked) or, when null, read from the archive, which needs a
    /// <paramref name="decompressor"/> for its compressed blocks.
    /// </summary>
    public static int Chunks(ArchiveIndex index, string fileName, byte[]? list, IBlockDecompressor? decompressor, TextWriter output, TextWriter error)
    {
        try
        {
            var chunks = ChunkTable.Build(index);
            output.WriteLine($"Chunk table: {chunks.Count} chunks ({chunks.FromIndexFiles} index file rows, {chunks.FromBundles} bundle rows; {chunks.Replaced} replaced, {chunks.ReplacedByUpdate} of them by the update layer; {chunks.FailedBundles} bundles failed)");
            var files = list is null ? LooseFileList.Load(index, chunks, decompressor) : LooseFileList.Parse(list);
            output.WriteLine($"Loose files listed: {files.Count}");
            var file = files.LastOrDefault(f => f.Name == fileName);
            if (file is null)
            {
                error.WriteLine($"The file '{fileName}' is not in the loose-file list.");
                return 1;
            }

            var found = FileChunks.Locate(index.Source, chunks, file);
            output.WriteLine($"File: {file.Name}, {file.Size} bytes");
            output.WriteLine($"Chunk {file.Chunk}: {found.Chunk.Size} bytes stored in {found.Chunk.Location} at {found.Chunk.Offset} ({found.Chunk.Location.Layer} layer)");
            output.WriteLine($"Stored stretch: {found.Stored.Size} bytes at {found.Stored.Offset}; the file starts {file.InnerOffset} bytes into the unpacked blocks");
            output.WriteLine($"Blocks: {found.BlockCount}, packed {found.PackedBytes} bytes, unpacked {found.UnpackedBytes} bytes");
            output.WriteLine($"Compression codes: {string.Join(", ", found.Blocks.GroupBy(b => b.Code).OrderBy(g => g.Key).Select(g => $"0x{g.Key:x} x {g.Count()}"))}");
            if (decompressor is not null)
            {
                // Proof that unpacking works: the size and the first four bytes (the file's kind), never its content.
                var bytes = found.Unpack(index.Source, decompressor);
                output.WriteLine($"Unpacked with the Oodle library: {bytes.Length} bytes, the table states {file.Size}; first bytes {Convert.ToHexString(bytes.AsSpan(0, Math.Min(4, bytes.Length)))}");
            }

            return 0;
        }
        catch (ArchiveFormatException e)
        {
            error.WriteLine($"The chunks could not be found: {e.Message}");
            return 1;
        }
    }

    /// <summary>Counts what the archive index holds and prints the totals.</summary>
    public static int Index(ArchiveIndex index, TextWriter output, TextWriter error)
    {
        var tocs = new List<string>();
        var bundles = 0;
        var failures = 0;
        var assetsByKind = new long[3];
        var distinct = new HashSet<(ArchiveLayer, AssetKind, string)>();
        var samples = new List<string>();

        try
        {
            foreach (var toc in index.OpenTocs())
            {
                tocs.Add($"{toc.Layer} {toc.Name}: {toc.BundleCount} bundles, {toc.ChunkCount} chunks");
            }

            foreach (var result in index.ReadBundles())
            {
                bundles++;
                if (result.Bundle is not { } bundle)
                {
                    failures++;
                    if (failures <= 3)
                    {
                        error.WriteLine($"Could not read bundle '{result.BundleName}' of {result.Layer} {result.TocName}: {result.Error}");
                    }

                    continue;
                }

                foreach (var asset in bundle.Assets)
                {
                    assetsByKind[(int)asset.Kind]++;
                    if (asset.Kind != AssetKind.Chunk && distinct.Add((bundle.Layer, asset.Kind, asset.Name)) && samples.Count < SampleNames)
                    {
                        samples.Add(asset.Name);
                    }
                }
            }
        }
        catch (ArchiveFormatException e)
        {
            error.WriteLine($"The archive index could not be read: {e.Message}");
            return 1;
        }

        output.WriteLine($"Index files: {tocs.Count}");
        foreach (var line in tocs)
        {
            output.WriteLine($"  {line}");
        }

        output.WriteLine($"Bundles: {bundles}, failed: {failures}");
        output.WriteLine($"Entries: named data {assetsByKind[(int)AssetKind.Ebx]}, resources {assetsByKind[(int)AssetKind.Res]}, chunks {assetsByKind[(int)AssetKind.Chunk]}");
        output.WriteLine($"Distinct named assets (layer, kind, name): {distinct.Count}");
        output.WriteLine($"Sample names: {string.Join(", ", samples)}");
        return failures == 0 ? 0 : 1;
    }
}
