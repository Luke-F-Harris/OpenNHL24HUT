using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Lineups;
using Hut.Core.Starter;
using Hut.Core.Strength;
using Hut.Data;

namespace Hut.Server;

// Editing a lineup (T-121, R-037): the save (708) and the search of the club's cards (802) that
// "Substitute" and My Collection (T-122) ask. Swaps, substitutes and removals stay in the game
// until the one save that holds the whole lineup.
public static partial class CardHouseHandlers
{
    // The fields of a save that ask for something other than saving an edited lineup (R-037
    // section 3): a new lineup, a copy for it, and making one active.
    private static readonly string[] LineupActions = ["NEWS", "COPY", "MACT"];

    // The reply to a save is read as a squad reply (R-037 section 4), so it is the saved lineup's.
    // A refused save changes nothing; the game then shows its popup and keeps nothing.
    private static BlazeReply SaveSquad(
        TdfStruct body,
        BlazeConfig config,
        ClubStore? store,
        string? catalogPath,
        StarterSquadConfig starter,
        StrengthWeights weights)
    {
        // Without a club, or the catalog its squad reply needs, nothing is saved.
        if (Saved(store, catalogPath, starter) is not { } saved)
        {
            return new BlazeReply(Declined: true);
        }

        if (LineupActions.Any(tag => Integer(body, tag) != 0))
        {
            return new BlazeReply(Declined: true, Note: "a new lineup or making one active is not handled yet");
        }

        if (OtherUser(body, config))
        {
            return Refused(config, "it is another user's");
        }

        if (Integer(body, "TYPE") != RegularSquadType)
        {
            return Refused(config, "only the club's own squads are saved");
        }

        var number = Integer(body, "SQID");
        if (saved.Club.Lineups.All(l => l.Id != number))
        {
            return Refused(config, $"the club has no lineup {number}");
        }

        // The club has no coach cards, and no coach is kept.
        if (Integer(body, "MNGR") is var coach && coach != 0)
        {
            return Refused(config, $"the club owns no head coach card {coach}");
        }

        if (Numbers(body, "LNS") is not { } positions)
        {
            return Refused(config, "it holds no list of positions (LNS)");
        }

        // The binary's activation map is from card numbers to lists; its content is kept unread.
        IEnumerable<long> named = [];
        if (Field(body, "ABTY") is { } abilities)
        {
            if (abilities.Value is not TdfMap map || !map.Entries.All(e => e.Key is TdfInteger))
            {
                return Refused(config, "its Ability activations (ABTY) are not a map of card numbers");
            }

            named = map.Entries.Select(e => ((TdfInteger)e.Key).Value).ToList();
        }

        if (LineupRules.Refusal(positions, named, saved.Club.Cards.Select(c => c.Id).ToHashSet()) is { } why)
        {
            return Refused(config, why);
        }

        // The save holds the whole lineup: a value it does not send is no longer kept.
        byte[]? Kept(string tag) => Field(body, tag) is { } field ? LineupFields.Pack(field) : null;
        store!.SaveLineup(
            number, positions, new LineupValues(Kept("STGY"), Kept("ABTY"), Kept("AUCT"), Kept("AUGH"), Kept("AUTM")));

        return OwnSquad(body, config, store, catalogPath, starter, weights) with
        {
            Note = $"lineup {number} saved, answered with its squad (R-037, T-121)",
        };
    }

    // Only the club's own cards are listed. The filters applied are those whose field the binary
    // names and the club's cards have: category, position, team, card definition, lowest and
    // highest rating, and cards to leave out. The request's other fields are not read.
    private static BlazeReply Search(
        TdfStruct body, BlazeConfig config, ClubStore? store, string? catalogPath, StarterSquadConfig starter)
    {
        if (Saved(store, catalogPath, starter) is not { } saved)
        {
            return new BlazeReply(Declined: true);
        }

        if (OtherUser(body, config))
        {
            return Refused(config, "it is another user's");
        }

        // A field the request lacks asks for any.
        long Asked(string tag) => Field(body, tag)?.Value is TdfInteger value ? value.Value : -1;
        var cards = saved.Cards.ToDictionary(c => c.Id);
        var page = CardSearch.Find(
            saved.Cards
                .Select(c => new SearchableCard(
                    c.Id, c.Player.GameId, c.Player.Position, c.Player.TeamId, c.Player.Overall))
                .ToList(),
            new CardQuery(
                Asked("CAT"),
                Asked("POS"),
                Asked("DBID"),
                Asked("TEAM"),
                Asked("RGMN"),
                Asked("RGMX"),
                (Numbers(body, "IGCD") ?? []).ToHashSet(),
                Asked("STRT"),
                Asked("NUMR")));
        return new BlazeReply(
            new TdfStruct(
            [
                new TdfField("SRES", PlayerCards.All(page.Cards.Select(id => cards[id]), config.CardHouseCardGrade)),
                new TdfField("TOTC", new TdfInteger(page.Total)),
            ]),
            Note: $"{page.Cards.Count} of the {page.Total} cards of the club the search finds (R-037, T-121)");
    }

    private static BlazeReply Refused(BlazeConfig config, string why) => new(
        ErrorCode: config.LineupRefusalErrorCode, Note: $"refused: {why} (REQ-013, T-121)");

    // Whether the request names a user other than the one user (REQ-054).
    private static bool OtherUser(TdfStruct body, BlazeConfig config) =>
        UserId(body) != 0 && UserId(body) != config.Login.BlazeId;

    private static TdfField? Field(TdfStruct body, string tag) => body.Fields.FirstOrDefault(f => f.Tag == tag);

    // The request's list of numbers, or null if it has none of that name.
    private static List<long>? Numbers(TdfStruct body, string tag) =>
        Field(body, tag)?.Value is TdfList list && list.Items.All(i => i is TdfInteger)
            ? list.Items.Select(i => ((TdfInteger)i).Value).ToList()
            : null;
}
