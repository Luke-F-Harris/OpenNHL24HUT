using Hut.Blaze;

namespace Hut.Server;

/// <summary>
/// The replies of a team that was just created: the squad (707), the team info (301) and
/// the gamer info (104), R-029 section 5. They are built from the saved club (T-093): the
/// squad is the club's cards, the lines are filled from the lineup's slots by the players'
/// positions. Only fields R-029 and R-034 name are written.
/// </summary>
public static class SquadReplies
{
    // The club's own squad's number: above 0, since 0 means "no current squad" to the game (R-029).
    private const int OwnSquadId = 1;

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

    /// <summary>The 707 reply: active, the cards, the lines, name, abbreviation, logo, rating.</summary>
    /// <param name="cards">The club's cards in card order.</param>
    /// <param name="lineup">The lineup's cards in slot order; the lines are built from them.</param>
    /// <param name="overall">The team's overall rating, 0 to 99.</param>
    /// <param name="logo">The logo's team number; if null, that of the first card's team.</param>
    /// <param name="squadId">The squad's number; if null, that of the club's own squad.</param>
    public static TdfStruct Squad(
        IReadOnlyList<OwnedCard> cards,
        IReadOnlyList<OwnedCard> lineup,
        int grade,
        long userId,
        string name,
        string abbreviation,
        int overall,
        int? logo = null,
        int? squadId = null) => new(
    [
        new TdfField("ACTV", new TdfInteger(1)),
        new TdfField("LN", Lines(lineup)),
        // A team number of the roster: the team bar reads the logo's team number (R-029).
        new TdfField("LOGO", new TdfInteger(logo ?? LogoTeam(cards))),
        new TdfField("NAME", new TdfText(name)),
        new TdfField("PLRS", PlayerCards.All(cards, grade)),
        // The binary calls it starRating; the game keeps one byte of it and shows it as the team
        // bar's overall rating, from which it also makes the stars (T-106, docs/protocol.md).
        new TdfField("RTNG", new TdfInteger(overall)),
        new TdfField("SQID", new TdfInteger(squadId ?? OwnSquadId)),
        new TdfField("TMAB", new TdfText(abbreviation)),
        new TdfField("UID", new TdfInteger(userId)),
    ]);

    // The first card's team that is a team of the roster; the free agent number only if no card has one.
    private static int LogoTeam(IReadOnlyList<OwnedCard> cards) => cards
        .Select(card => card.Player.TeamId)
        .FirstOrDefault(team => team != CardPlayer.FreeAgentTeam, CardPlayer.FreeAgentTeam);

    /// <summary>
    /// The 301 reply: team name, abbreviation and coins, and the seconds until the next daily
    /// reward (R-034 section 4: without them the game takes a reward to be available).
    /// </summary>
    public static TdfStruct DeckInfo(long userId, string name, string abbreviation, long coins, long rewardSecondsLeft) => new(
    [
        new TdfField("DRTR", new TdfInteger(rewardSecondsLeft)),
        new TdfField("GEN", new TdfStruct([new TdfField("CRED", new TdfInteger(coins))])),
        new TdfField("HABR", new TdfText(abbreviation)),
        new TdfField("HNME", new TdfText(name)),
        new TdfField("UID", new TdfInteger(userId)),
    ]);

    /// <summary>The 104 reply: coins, name and abbreviation.</summary>
    public static TdfStruct GamerInfo(long userId, string name, string abbreviation, long coins) => new(
    [
        new TdfField("CRED", new TdfInteger(coins)),
        new TdfField("INFO", new TdfStruct(
        [
            new TdfField("NAME", new TdfText(name)),
            new TdfField("TMAB", new TdfText(abbreviation)),
        ])),
        new TdfField("UID", new TdfInteger(userId)),
    ]);

    // Players are taken by position in lineup order; a position with fewer players than
    // lines repeats its players, one with none leaves out the lines that need it. A line
    // never repeats a player.
    private static TdfList Lines(IReadOnlyList<OwnedCard> lineup)
    {
        var byPosition = Enumerable.Range(0, 6)
            .Select(position => lineup
                .Where(card => card.Player.Position == position)
                .Select(card => card.Id)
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
