using Hut.Blaze;
using Hut.Core.Config;

namespace Hut.Server;

/// <summary>
/// The replies of a team that was just created: the squad (707), the team info (301) and
/// the gamer info (104), R-029 section 5. The squad is all the players of the list; the
/// lines are filled from the list's positions. Only fields R-029 names are written.
/// </summary>
public static class SquadReplies
{
    // The squad's number: above 0, since 0 means "no current squad" to the game (R-029).
    private const int SquadId = 1;

    // TeamLine (R-029 section 5): lines of each type and cards in each line.
    private const int Forwards = 0;
    private const int Defense = 1;
    private const int PowerPlay5 = 2;
    private const int PowerPlay4 = 3;
    private const int PenaltyKill4 = 4;
    private const int PenaltyKill3 = 5;
    private const int Shootout = 6;
    private const int ExtraAttackers = 7;
    private const int Goalies = 8;
    private const int Overtime3 = 9;

    /// <summary>The 707 reply: active, the cards, the lines, name, abbreviation, logo.</summary>
    public static TdfStruct Squad(PlayerList list, int grade, long userId, string name, string abbreviation) => new(
    [
        new TdfField("ACTV", new TdfInteger(1)),
        new TdfField("LN", Lines(list)),
        // A team number of the roster: the team bar reads the logo's team number (R-029).
        new TdfField("LOGO", new TdfInteger(list.Players[0].TeamId)),
        new TdfField("NAME", new TdfText(name)),
        new TdfField("PLRS", PlayerCards.All(list, grade)),
        new TdfField("SQID", new TdfInteger(SquadId)),
        new TdfField("TMAB", new TdfText(abbreviation)),
        new TdfField("UID", new TdfInteger(userId)),
    ]);

    /// <summary>The 301 reply: team name, abbreviation and coins.</summary>
    public static TdfStruct DeckInfo(long userId, string name, string abbreviation, int coins) => new(
    [
        new TdfField("GEN", new TdfStruct([new TdfField("CRED", new TdfInteger(coins))])),
        new TdfField("HABR", new TdfText(abbreviation)),
        new TdfField("HNME", new TdfText(name)),
        new TdfField("UID", new TdfInteger(userId)),
    ]);

    /// <summary>The 104 reply: coins, name and abbreviation.</summary>
    public static TdfStruct GamerInfo(long userId, string name, string abbreviation, int coins) => new(
    [
        new TdfField("CRED", new TdfInteger(coins)),
        new TdfField("INFO", new TdfStruct(
        [
            new TdfField("NAME", new TdfText(name)),
            new TdfField("TMAB", new TdfText(abbreviation)),
        ])),
        new TdfField("UID", new TdfInteger(userId)),
    ]);

    // Card ids are the player's place in the list from 1. Players are taken by position in
    // list order; a position with fewer players than lines repeats its players, one with
    // none leaves out the lines that need it. A line never repeats a player.
    private static TdfList Lines(PlayerList list)
    {
        var byPosition = Enumerable.Range(0, 6)
            .Select(position => list.Players
                .Select((player, at) => (player, id: at + 1))
                .Where(p => p.player.Position == position)
                .Select(p => (long)p.id)
                .ToList())
            .ToList();
        var c = byPosition[0];
        var lw = byPosition[1];
        var rw = byPosition[2];
        var ld = byPosition[3];
        var rd = byPosition[4];
        var g = byPosition[5];

        var lines = new List<TdfValue>();

        // Each type's lines are built from the same forward and defense pairs, line by line.
        void Add(int type, int count, Func<int, long[]> cards)
        {
            for (var i = 0; i < count; i++)
            {
                var ids = cards(i);
                if (ids.Contains(0) || ids.Distinct().Count() != ids.Length)
                {
                    // A position without players: the line is left out, never an empty slot.
                    return;
                }

                lines.Add(new TdfStruct(
                [
                    new TdfField("CDS", new TdfList(
                        TdfType.Integer, ids.Select(id => (TdfValue)new TdfInteger(id)).ToList())),
                    // Numbers start at 1 and are not checked by the game (R-029).
                    new TdfField("LI", new TdfInteger(i + 1)),
                    new TdfField("LT", new TdfInteger(type)),
                ]));
            }
        }

        Add(Forwards, 4, i => [At(lw, i), At(c, i), At(rw, i)]);
        Add(Defense, 3, i => [At(ld, i), At(rd, i)]);
        Add(PowerPlay5, 2, i => [At(lw, i), At(c, i), At(rw, i), At(ld, i), At(rd, i)]);
        Add(PowerPlay4, 2, i => [At(c, i), At(rw, i), At(ld, i), At(rd, i)]);
        Add(PenaltyKill4, 3, i => [At(c, i), At(lw, i), At(ld, i), At(rd, i)]);
        Add(PenaltyKill3, 3, i => [At(c, i), At(ld, i), At(rd, i)]);
        Add(Shootout, 1, _ => [At(c, 0), At(lw, 0), At(rw, 0), At(c, 1), At(lw, 1)]);
        Add(ExtraAttackers, 1, _ => [At(c, 2), At(lw, 2)]);
        Add(Goalies, 1, _ => [At(g, 0), At(g, 1)]);
        Add(Overtime3, 3, i => [At(c, i), At(lw, i), At(ld, i)]);
        return new TdfList(TdfType.Message, lines);
    }

    // The player at that place of the position's players, repeating from the start; 0 (no
    // card) when the position has none.
    private static long At(List<long> ids, int place) => ids.Count == 0 ? 0 : ids[place % ids.Count];
}
