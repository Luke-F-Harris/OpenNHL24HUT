using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Lineups;
using Hut.Core.Packs;
using Hut.Core.Starter;
using Hut.Core.Strength;
using Hut.Data;

namespace Hut.Server;

// Editing a lineup (T-121, R-037): the save (708) and the search of the club's cards (802) that
// "Substitute" and My Collection (T-122) ask. Swaps, substitutes and removals stay in the game
// until the one save that holds the whole lineup. Managing lineups (T-123): the list (709), a new
// lineup and making one active (708 again), renaming (710) and deleting (712).
public static partial class CardHouseHandlers
{
    // The reply to a save is read as a squad reply (R-037 section 4), so it is the saved lineup's.
    // A refused save changes nothing; the game then shows its popup and keeps nothing. A save with
    // NEWS asks for a new lineup, one with MACT alone for making a lineup active; any other save
    // holds an edited lineup (R-037 section 3).
    private static BlazeReply SaveSquad(
        TdfStruct body,
        BlazeConfig config,
        ClubStore? store,
        string? catalogPath,
        StarterSquadConfig starter,
        StrengthWeights weights,
        PackConfig packs)
    {
        // Without a club, or the catalog its squad reply needs, nothing is saved.
        if (Saved(store, catalogPath, starter) is not { } saved)
        {
            return new BlazeReply(Declined: true);
        }

        if (OtherUser(body, config))
        {
            return Refused(config, "it is another user's");
        }

        if (Integer(body, "TYPE") != RegularSquadType)
        {
            return Refused(config, "only the club's own squads are saved");
        }

        // The club has no coach cards, and no coach is kept.
        if (Integer(body, "MNGR") is var coach && coach != 0)
        {
            return Refused(config, $"the club owns no head coach card {coach}");
        }

        var create = Integer(body, "NEWS") != 0;
        var copy = Integer(body, "COPY") != 0;
        var activate = Integer(body, "MACT") != 0;
        var number = Integer(body, "SQID");
        string done;
        if (create)
        {
            var name = Text(body, "NAME");
            if (number != 0)
            {
                return Refused(config, $"a new lineup names no squad number, this one names {number}");
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                return Refused(config, "a new lineup needs a name");
            }

            // A copy of the active lineup, with what is kept with it; else what the request holds,
            // and a lineup with every position empty if it holds none.
            var positions = saved.Club.ActiveLineup.Positions;
            var values = saved.Club.ActiveLineup.Values;
            if (!copy)
            {
                if (Field(body, "LNS") is null)
                {
                    (positions, values) = (new long[LineupShape.Positions], LineupValues.None);
                }
                else if (Content(body, saved, out var why) is { } sent)
                {
                    (positions, values) = sent;
                }
                else
                {
                    return Refused(config, why);
                }
            }

            number = store!.AddLineup(name, positions, values, activate);
            done = $"lineup {number} created{(copy ? " as a copy of the active one" : "")}"
                + (activate ? " and made active" : "");
        }
        else
        {
            if (saved.Club.Lineups.All(l => l.Id != number))
            {
                return Refused(config, $"the club has no lineup {number}");
            }

            if (copy || (activate && Field(body, "LNS") is not null))
            {
                return Refused(config, "it is no save the game was seen to send (COPY or MACT with a save)");
            }

            if (activate)
            {
                store!.ActivateLineup(number);
                done = $"lineup {number} made active";
            }
            else if (Content(body, saved, out var why) is { } sent)
            {
                store!.SaveLineup(number, sent.Positions, sent.Values);
                done = $"lineup {number} saved";
            }
            else
            {
                return Refused(config, why);
            }
        }

        var asked = new TdfStruct(
        [
            new TdfField("SQID", new TdfInteger(number)),
            new TdfField("TYPE", new TdfInteger(RegularSquadType)),
            new TdfField("UID", new TdfInteger(UserId(body))),
        ]);
        return OwnSquad(asked, config, store, catalogPath, starter, weights, packs) with
        {
            Note = $"{done}, answered with its squad (R-037, T-121, T-123)",
        };
    }

    // The lineup a save holds, checked (REQ-013): its positions and the values kept with it. Null,
    // with the reason, when it may not be stored. The save holds the whole lineup: a value it does
    // not send is not kept.
    private static (IReadOnlyList<long> Positions, LineupValues Values)? Content(
        TdfStruct body, SavedSquad saved, out string why)
    {
        why = "";
        if (Numbers(body, "LNS") is not { } positions)
        {
            why = "it holds no list of positions (LNS)";
            return null;
        }

        // The binary's activation map is from card numbers to lists; its content is kept unread.
        IEnumerable<long> named = [];
        if (Field(body, "ABTY") is { } abilities)
        {
            if (abilities.Value is not TdfMap map || !map.Entries.All(e => e.Key is TdfInteger))
            {
                why = "its Ability activations (ABTY) are not a map of card numbers";
                return null;
            }

            named = map.Entries.Select(e => ((TdfInteger)e.Key).Value).ToList();
        }

        if (LineupRules.Refusal(positions, named, saved.Club.Cards.Select(c => c.Id).ToHashSet()) is { } refusal)
        {
            why = refusal;
            return null;
        }

        // The game's own read takes one value per strategy number (R-041 section 4): a list of any
        // other length is no save it was seen to send, and a read of it would go past its end.
        if (Field(body, "STGY") is { } strategies
            && (strategies.Value is not TdfList list || list.Items.Count != LineupShape.StrategyValues
                || !list.Items.All(i => i is TdfInteger)))
        {
            why = $"its strategy values (STGY) are not a list of {LineupShape.StrategyValues} numbers";
            return null;
        }

        byte[]? Kept(string tag) => Field(body, tag) is { } field ? LineupFields.Pack(field) : null;
        return (positions, new LineupValues(Kept("STGY"), Kept("ABTY"), Kept("AUCT"), Kept("AUGH"), Kept("AUTM")));
    }

    // Every lineup of the club with its rating, and which is active (709).
    private static BlazeReply Lineups(
        TdfStruct body,
        BlazeConfig config,
        ClubStore? store,
        string? catalogPath,
        StarterSquadConfig starter,
        StrengthWeights weights)
    {
        if (Saved(store, catalogPath, starter) is not { } saved)
        {
            return new BlazeReply(Declined: true);
        }

        if (OtherUser(body, config))
        {
            return Refused(config, "it is another user's");
        }

        return new BlazeReply(
            SquadReplies.SquadList(
                saved.Club.ActiveLineup.Id,
                saved.Club.Lineups
                    .Select(l => new ListedSquad(l.Id, l.Name, Played(saved, l, weights).Overall))
                    .ToList()),
            Note: $"the club's {saved.Club.Lineups.Count} lineups (R-037, T-123)");
    }

    // The new name is taken as the game sends it, after its name check (Util 9/20). Renaming and
    // deleting need no catalog. Both get an empty success (R-037 section 2).
    private static BlazeReply Rename(TdfStruct body, BlazeConfig config, ClubStore? store)
    {
        if (store?.Load() is not { } club)
        {
            return new BlazeReply(Declined: true);
        }

        var number = Integer(body, "SQID");
        var name = Text(body, "NAME");
        if (OtherUser(body, config))
        {
            return Refused(config, "it is another user's");
        }

        if (club.Lineups.All(l => l.Id != number))
        {
            return Refused(config, $"the club has no lineup {number}");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return Refused(config, "a lineup needs a name");
        }

        store.RenameLineup(number, name);
        return new BlazeReply(Note: $"lineup {number} renamed (R-037, T-123)");
    }

    private static BlazeReply Delete(TdfStruct body, BlazeConfig config, ClubStore? store)
    {
        if (store?.Load() is not { } club)
        {
            return new BlazeReply(Declined: true);
        }

        var number = Integer(body, "SQID");
        if (OtherUser(body, config))
        {
            return Refused(config, "it is another user's");
        }

        if (club.Lineups.FirstOrDefault(l => l.Id == number) is not { } lineup)
        {
            return Refused(config, $"the club has no lineup {number}");
        }

        // The game does not offer it for the active lineup (R-037 section 2).
        if (lineup.IsActive)
        {
            return Refused(config, $"lineup {number} is the active one");
        }

        store.DeleteLineup(number);
        return new BlazeReply(Note: $"lineup {number} deleted (R-037, T-123)");
    }

    // Only the club's own cards of the collection are listed: a card in the item inbox is not
    // there until it is sent to the collection (R-038 section 7, T-127). The filters applied are
    // those whose field the binary
    // names and the club's cards have: category, position, team, card definition, lowest and
    // highest rating, and cards to leave out. The request's other fields are not read.
    private static BlazeReply Search(
        TdfStruct body,
        BlazeConfig config,
        ClubStore? store,
        string? catalogPath,
        StarterSquadConfig starter,
        PackConfig packs)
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
        var collection = saved.Cards.Where(c => !saved.Inbox.Contains(c.Id)).ToList();
        var cards = collection.ToDictionary(c => c.Id);
        var page = CardSearch.Find(
            collection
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
                new TdfField("SRES", PlayerCards.All(
                    page.Cards.Select(id => cards[id]),
                    config.CardHouseCardGrade,config.CardHousePlayerType,
                    c => packs.QuickSellValue(c.Player.Overall))),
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
