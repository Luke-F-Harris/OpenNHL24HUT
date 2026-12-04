using Hut.Blaze;
using Hut.Core.Config;
using Hut.Data;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Server.Tests;

/// <summary>
/// T-102: the entry login (createPlayer 0) answers success with the fields of R-034 section 5 when
/// club.db holds a usable club, and keeps the configured error without one, when the club cannot
/// be used or when the setting says so. Every player here is made up.
/// </summary>
public sealed class EntryLoginTests : IDisposable
{
    private const int NoPlayerInfo = 67684;
    private const ushort SquadLoad = 707;

    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 34, 56, TimeSpan.Zero);

    private readonly CatalogWorld world = new();

    public void Dispose() => world.Dispose();

    [Fact]
    public void With_a_saved_club_the_entry_login_succeeds_with_the_fields_of_R034_and_no_other()
    {
        world.Created();

        // A new set of handlers over a reopened file: a restart of the server.
        SqliteConnection.ClearAllPools();
        var result = Entry(world.Start(store: ClubStore.Open(world.ClubPath), clock: new Clock(Now)));

        Assert.True(result.Handled);
        var body = result.Body();
        // R-034 section 5; ERMC must be absent for the game to open the hub (R-027).
        Assert.Equal(["ABBR", "COND", "NAME", "TNOW", "UID"], body.Fields.Select(f => f.Tag));
        Assert.Equal("Keepers", Text(body, "NAME"));
        Assert.Equal("KEP", Text(body, "ABBR"));
        Assert.Equal(HutConfig.Parse("{}", Path.GetTempPath()).Blaze.Login.BlazeId, Number(body, "UID"));
        Assert.Equal(1, Number(body, "COND"));
        Assert.Equal(Now.ToUnixTimeSeconds(), Number(body, "TNOW"));
    }

    [Fact]
    public void The_user_number_and_the_consecutive_days_come_from_the_settings()
    {
        world.Created();

        var body = Entry(world.Start(
            """{ "blaze": { "login": { "blaze_id": 4242 }, "card_house": { "entry_consecutive_days": 6 } } }""")).Body();

        Assert.Equal(4242, Number(body, "UID"));
        Assert.Equal(6, Number(body, "COND"));
    }

    [Fact]
    public void The_entry_login_changes_nothing_in_the_club()
    {
        var session = world.Created();
        var before = Assert.IsType<SavedClub>(world.Store.Load());

        Entry(session);
        Entry(session);

        var after = Assert.IsType<SavedClub>(world.Store.Load());
        Assert.Equal((before.Name, before.Coins, before.CreatedAt), (after.Name, after.Coins, after.CreatedAt));
        Assert.Equal(before.Cards, after.Cards);
        Assert.Equal(before.ActiveLineup.Positions, after.ActiveLineup.Positions);
        Assert.False(Directory.Exists(world.BackupFolder));
    }

    [Fact]
    public void The_squad_the_hub_needs_is_answered_after_a_successful_entry()
    {
        world.Created();
        var session = world.Start();

        Entry(session);
        var squad = session.Send(SquadLoad).Body();

        // R-034 section 6: ACTV 1 and a LOGO, or the team bar crashes.
        Assert.Equal(1, Number(squad, "ACTV"));
        Assert.Contains(squad.Fields, f => f.Tag == "LOGO");
    }

    [Fact]
    public void Without_a_club_the_entry_login_keeps_the_configured_error()
    {
        AssertNoTeam(Entry(world.Start()), NoPlayerInfo);
        AssertNoTeam(
            Entry(world.Start("""{ "blaze": { "card_house": { "login_error_code": 460900 } } }""")), 460900);
    }

    [Fact]
    public void Switched_off_the_entry_login_finds_no_team_even_with_a_saved_club()
    {
        world.Created();

        var result = Entry(world.Start("""{ "blaze": { "card_house": { "open_saved_club": false } } }"""));

        AssertNoTeam(result, NoPlayerInfo);
        Assert.Contains("open_saved_club", result.ReplyNote);
        Assert.NotNull(world.Store.Load());
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(-1, false)]
    public void Only_createPlayer_0_is_the_entry_of_a_saved_club(long createPlayer, bool succeeds)
    {
        world.Created();

        var result = world.Start().Send(
            CardHouseHandlers.Login, CatalogWorld.Login(createPlayer, "Others", "OTH"));

        // 1 is the team creation: an empty success, as before (R-028).
        Assert.Equal(succeeds ? FrameKind.Reply : FrameKind.ErrorReply, Assert.IsType<Frame>(result.Reply).Kind);
        Assert.Equal(0, result.Reply!.Body.Length);
    }

    [Fact]
    public void A_login_without_createPlayer_keeps_the_configured_error()
    {
        world.Created();

        AssertNoTeam(world.Start().Send(CardHouseHandlers.Login), NoPlayerInfo);
    }

    [Fact]
    public void The_team_creation_login_over_a_saved_club_is_unchanged()
    {
        var session = world.Created();

        var result = session.Send(CardHouseHandlers.Login, CatalogWorld.Login(1, "Others", "OTH"));

        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.Reply, reply.Kind);
        Assert.Equal(0, reply.Body.Length);
        Assert.Equal("Others", world.Store.Load()!.Name);
        Assert.Single(Directory.GetFiles(world.BackupFolder, "club-*.db"));
    }

    [Fact]
    public void With_the_catalog_missing_the_entry_does_not_succeed()
    {
        world.Created();
        SqliteConnection.ClearAllPools();
        File.Delete(world.CatalogPath);

        var result = Entry(world.Start());

        AssertNoTeam(result, NoPlayerInfo);
        Assert.Contains("does not exist", result.ReplyNote);
    }

    [Fact]
    public void With_a_catalog_that_cannot_be_read_the_entry_does_not_succeed()
    {
        world.Created();
        SqliteConnection.ClearAllPools();
        File.WriteAllText(world.CatalogPath, new string('x', 4096));

        var result = Entry(world.Start());

        AssertNoTeam(result, NoPlayerInfo);
        Assert.Contains("cannot be used", result.ReplyNote);
    }

    [Fact]
    public void With_one_card_s_player_missing_from_the_catalog_the_entry_does_not_succeed()
    {
        world.Created();
        var gone = world.Expected.Cards[19].Player.GameId;
        world.Rewrite(world.Pool.Where(p => p.GameId != gone));

        var result = Entry(world.Start());

        AssertNoTeam(result, NoPlayerInfo);
        Assert.Contains("19 of 20", result.ReplyNote);
    }

    [Theory]
    [InlineData("DELETE FROM lineup_slot")]
    [InlineData("DELETE FROM lineup_slot; DELETE FROM card")]
    [InlineData("UPDATE club SET created_at = 'not a time'")]
    [InlineData("DROP TABLE lineup_slot")]
    public void With_a_club_that_is_not_whole_the_entry_does_not_succeed(string damage)
    {
        world.Created();
        Execute(damage);

        AssertNoTeam(Entry(world.Start()), NoPlayerInfo);
    }

    [Fact]
    public void With_a_damaged_club_file_the_entry_does_not_succeed()
    {
        world.Created();
        SqliteConnection.ClearAllPools();
        File.WriteAllText(world.ClubPath, new string('x', 8192));

        var result = Entry(world.Start());

        AssertNoTeam(result, NoPlayerInfo);
        Assert.Contains("cannot be used", result.ReplyNote);
    }

    [Fact]
    public void The_note_of_a_refused_entry_holds_no_player_name()
    {
        world.Created();
        var gone = world.Expected.Cards[19].Player.GameId;
        world.Rewrite(world.Pool.Where(p => p.GameId != gone));

        var result = Entry(world.Start());

        Assert.DoesNotContain("Madeup1", result.ReplyNote);
    }

    private static Dispatched Entry(CatalogWorld.Session session) =>
        session.Send(CardHouseHandlers.Login, CatalogWorld.Login(0, "", ""));

    private static void AssertNoTeam(Dispatched result, int code)
    {
        Assert.True(result.Handled);
        var reply = Assert.IsType<Frame>(result.Reply);
        Assert.Equal(FrameKind.ErrorReply, reply.Kind);
        Assert.Equal(0, reply.Body.Length);
        var field = Assert.Single(TdfDecoder.Decode(reply.Metadata.Span).Fields);
        Assert.Equal(code, Assert.IsType<TdfInteger>(field.Value).Value);
    }

    private static long Number(TdfStruct message, string tag) =>
        Assert.IsType<TdfInteger>(Assert.Single(message.Fields, f => f.Tag == tag).Value).Value;

    private static string Text(TdfStruct message, string tag) =>
        Assert.IsType<TdfText>(Assert.Single(message.Fields, f => f.Tag == tag).Value).Value;

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={world.ClubPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
