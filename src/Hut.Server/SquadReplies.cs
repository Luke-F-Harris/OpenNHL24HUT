using Hut.Blaze;
using Hut.Core.Jerseys;
using Hut.Core.Lineups;

namespace Hut.Server;

/// <summary>One squad of the 709 reply: its number, name and overall rating.</summary>
public sealed record ListedSquad(long Id, string Name, int Overall);

/// <summary>
/// The replies of a team that was just created: the squad (707), the team info (301) and
/// the gamer info (104), R-029 section 5. They are built from the saved club (T-093): the
/// squad lists the cards of the lineup, the lines are the 75 positions of a saved lineup (T-120). Only fields R-029 and R-034 name are written.
/// </summary>
public static class SquadReplies
{
    // The club's own squad's number: above 0, since 0 means "no current squad" to the game (R-029).
    private const int FirstSquadId = 1;

    /// <summary>The 707 reply: active, the cards, the lines, name, abbreviation, logo, rating, jerseys.</summary>
    /// <param name="cards">The cards of the squad (those of its lineup) in card order.</param>
    /// <param name="positions">The lineup's 75 positions (<see cref="LineupShape"/>): a card number, or 0.</param>
    /// <param name="overall">The team's overall rating, 0 to 99.</param>
    /// <param name="jerseys">What the squad wears at home and away (R-043 section 1, T-137).</param>
    /// <param name="logo">The logo's team number; if null, that of the first card's team.</param>
    /// <param name="squadId">The squad's number; if null, 1.</param>
    /// <param name="active">Whether it is the active squad.</param>
    /// <param name="kept">The fields kept with the lineup, sent back as they are (design 3.10).</param>
    /// <param name="quickSell">The coins a card is quick-sold for, sent with it (PRIC); none without it.</param>
    public static TdfStruct Squad(
        IReadOnlyList<OwnedCard> cards,
        IReadOnlyList<long> positions,
        int grade,
        int playerType,
        long userId,
        string name,
        string abbreviation,
        int overall,
        SquadJerseys jerseys,
        int? logo = null,
        long? squadId = null,
        bool active = true,
        IReadOnlyList<TdfField>? kept = null,
        Func<OwnedCard, long>? quickSell = null)
    {
        List<TdfField> fields =
        [
            new TdfField("ACTV", new TdfInteger(active ? 1 : 0)),
            new TdfField("JEAA", new TdfInteger(jerseys.AwayJersey)),
            new TdfField("JEHA", new TdfInteger(jerseys.HomeJersey)),
            new TdfField("JERA", new TdfInteger(jerseys.AwayTeam)),
            new TdfField("JERH", new TdfInteger(jerseys.HomeTeam)),
            new TdfField("LN", Lines(positions)),
            // A team number of the roster: the team bar reads the logo's team number (R-029).
            new TdfField("LOGO", new TdfInteger(logo ?? LogoTeam(cards))),
            new TdfField("NAME", new TdfText(name)),
            new TdfField("PLRS", PlayerCards.All(cards, grade, playerType, quickSell)),
            // The binary calls it starRating; the game keeps one byte of it and shows it as the team
            // bar's overall rating, from which it also makes the stars (T-106, docs/protocol.md).
            new TdfField("RTNG", new TdfInteger(overall)),
            new TdfField("SQID", new TdfInteger(squadId ?? FirstSquadId)),
            new TdfField("TMAB", new TdfText(abbreviation)),
            new TdfField("UID", new TdfInteger(userId)),
            .. kept ?? [],
        ];
        return new TdfStruct(fields.OrderBy(f => f.Tag, StringComparer.Ordinal).ToList());
    }

    /// <summary>The 709 reply: the active squad's number and every squad (R-037 section 2).</summary>
    public static TdfStruct SquadList(long active, IReadOnlyList<ListedSquad> squads) => new(
    [
        new TdfField("ACTV", new TdfInteger(active)),
        new TdfField("SQDS", new TdfList(
            TdfType.Message,
            squads.Select(squad => (TdfValue)new TdfStruct(
            [
                new TdfField("ATV", new TdfInteger(squad.Id == active ? 1 : 0)),
                new TdfField("RTNG", new TdfInteger(squad.Overall)),
                new TdfField("SQID", new TdfInteger(squad.Id)),
                new TdfField("SQNM", new TdfText(squad.Name)),
            ])).ToList())),
    ]);

    /// <summary>The first card's team that is a team of the roster; the free agent number only if no card has one.</summary>
    public static int LogoTeam(IReadOnlyList<OwnedCard> cards) => cards
        .Select(card => card.Player.TeamId)
        .FirstOrDefault(team => team != CardPlayer.FreeAgentTeam, CardPlayer.FreeAgentTeam);

    /// <summary>
    /// The 301 reply: team name, abbreviation and coins, and the seconds until the next daily
    /// reward (R-034 section 4: without them the game takes a reward to be available).
    /// </summary>
    /// <param name="unopened">The bought packs that are not opened (NUPK, R-038 section 3).</param>
    /// <param name="inbox">The cards in the item inbox (NMUA).</param>
    public static TdfStruct DeckInfo(
        long userId, string name, string abbreviation, long coins, long rewardSecondsLeft, long unopened, long inbox) => new(
    [
        new TdfField("DRTR", new TdfInteger(rewardSecondsLeft)),
        new TdfField("GEN", new TdfStruct([new TdfField("CRED", new TdfInteger(coins))])),
        new TdfField("HABR", new TdfText(abbreviation)),
        new TdfField("HNME", new TdfText(name)),
        new TdfField("NMUA", new TdfInteger(inbox)),
        new TdfField("NUPK", new TdfInteger(unopened)),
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

    // Every line of every line type, an empty position as 0: the game saves lines with empty
    // positions and takes them back (R-037 sections 3 and 4).
    private static TdfList Lines(IReadOnlyList<long> positions) => new(
        TdfType.Message,
        LineupShape.LineTypes
            .SelectMany(type => Enumerable.Range(0, type.Lines).Select(line => (TdfValue)new TdfStruct(
            [
                new TdfField("CDS", new TdfList(
                    TdfType.Integer,
                    positions.Skip(type.Start + (line * type.Cards)).Take(type.Cards)
                        .Select(card => (TdfValue)new TdfInteger(card))
                        .ToList())),
                // Numbers start at 1 and are not checked by the game (R-029).
                new TdfField("LI", new TdfInteger(line + 1)),
                new TdfField("LT", new TdfInteger(type.Type)),
            ])))
            .ToList());
}
