using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Jerseys;
using Hut.Core.Starter;
using Hut.Data;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Server.Tests;

/// <summary>
/// A temporary local data folder with a made-up catalog.db and a club.db (T-100), for the tests
/// of the card house handlers. Every player is made up.
/// </summary>
internal sealed class CatalogWorld : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-world-" + Guid.NewGuid().ToString("N"));

    public CatalogWorld(IEnumerable<MadeUpCatalog.Player>? pool = null, IEnumerable<int>? teams = null, bool catalog = true,
        IEnumerable<StockJersey>? jerseys = null)
    {
        Pool = (pool ?? MadeUpCatalog.Pool()).ToList();
        if (catalog)
        {
            MadeUpCatalog.Write(CatalogPath, Pool, teams, jerseys: jerseys);
        }

        Store = ClubStore.Open(ClubPath);
    }

    public List<MadeUpCatalog.Player> Pool { get; }

    public string CatalogPath => CatalogReader.PathIn(folder);

    public string ClubPath => ClubStore.PathIn(folder);

    public string BackupFolder => Path.Combine(folder, "data", "backups");

    public ClubStore Store { get; }

    /// <summary>The squad the rules choose from the pool with the shipped settings.</summary>
    public StarterSquad Expected => StarterSquad.Choose(
        Pool.Select(p => p.ToCatalogPlayer()), StarterSquadConfig.Default);

    /// <summary>Replaces the catalog: a new made-up one with these players.</summary>
    public void Rewrite(IEnumerable<MadeUpCatalog.Player> pool, IEnumerable<int>? teams = null) =>
        MadeUpCatalog.Write(CatalogPath, pool, teams);

    /// <summary>One connection's worth of requests against one set of handlers (a server start).</summary>
    public Session Start(
        string settings = "{}", ClubStore? store = null, bool withCatalog = true, TimeProvider? clock = null,
        bool ladder = false) =>
        new(settings, withCatalog ? CatalogPath : null, store ?? Store, clock, ladder);

    /// <summary>A session that has already created the team "Keepers" [KEP].</summary>
    public Session Created(string settings = "{}")
    {
        var session = Start(settings);
        session.Send(CardHouseHandlers.Login, Login(1, "Keepers", "KEP"));
        return session;
    }

    public static TdfStruct Login(long createPlayer, string name, string abbreviation) => new(
    [
        new TdfField("CP", new TdfInteger(createPlayer)),
        new TdfField("NAME", new TdfText(name)),
        new TdfField("TMAB", new TdfText(abbreviation)),
    ]);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    public sealed class Session
    {
        private readonly Dispatcher dispatcher;
        private readonly long user;

        /// <param name="ladder">The Rivals replies come from the stored ladder, as in the server (T-153).</param>
        public Session(
            string settings, string? catalogPath, ClubStore? store, TimeProvider? clock = null, bool ladder = false)
        {
            var config = HutConfig.Parse(settings, Path.GetTempPath());
            user = config.Blaze.Login.BlazeId;
            dispatcher = new Dispatcher(
                config.Blaze,
                CardHouseHandlers.Create(
                    config.Blaze, config.StarterClub, catalogPath, store, clock, config.Strength, config.Packs,
                    ladder: ladder ? config.Ladder : null));
        }

        public Dispatched Send(ushort command, TdfStruct? body = null)
        {
            // A squad load is answered by its user number (T-129), so it names the one user.
            var uid = new TdfField("UID", new TdfInteger(command == CardHouseHandlers.SquadLoad ? user : 7));
            var fields = (body ?? new TdfStruct([])).Fields;
            var withUser = new TdfStruct(fields.Any(f => f.Tag == "UID") ? fields : [.. fields, uid]);
            return dispatcher.Dispatch(new Frame(CardHouseHandlers.Component, command, 9, FrameKind.Request)
            {
                Body = TdfEncoder.Encode(withUser),
            });
        }
    }
}
