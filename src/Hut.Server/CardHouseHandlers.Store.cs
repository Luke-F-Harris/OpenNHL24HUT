using Hut.Blaze;
using Hut.Core.Config;
using Hut.Core.Packs;
using Hut.Core.Starter;
using Hut.Data;

namespace Hut.Server;

// The store (T-126, R-038): the packs of the settings (808), buying one for coins (412), opening a
// bought one (401), the unopened packs (413), and sending a revealed card to the collection (307),
// which the opening screen needs: it has no way back, and closes when no card is left on it. The
// cards of a pack are drawn and stored at the purchase; opening only reveals them (T-125, owner
// 2026-12-03). No real money has a way in (REQ-114). The item inbox (414) lists the revealed cards
// not yet sent to the collection, and quick sell (403) sells cards for the configured value, all or
// none, in one transaction (T-127). Any move that is not to the collection, "Send to trade pile"
// among them, is refused, and so is anything that sells (REQ-025).
public static partial class CardHouseHandlers
{
    // R-038 section 2: the purchase's currency for coins, and a moved card's destination for the
    // collection.
    private const int CoinCurrency = 1;
    private const int CollectionDestination = 7;

    // R-038 section 2: the inbox is the deck of the unassigned cards.
    private const int InboxDeck = 6;

    private sealed class Shop(
        BlazeConfig config,
        PackConfig packs,
        StarterSquadConfig starter,
        string? catalogPath,
        ClubStore? store)
    {
        private readonly PackService? service = store is null || catalogPath is null
            ? null
            : new PackService(store, catalogPath, packs, starter);

        private readonly QuickSellService? seller = store is null || catalogPath is null
            ? null
            : new QuickSellService(store, catalogPath, packs);

        public BlazeReply PackTypes(TdfStruct body) => With(body, (_, club) => new BlazeReply(
            StoreReplies.PackTypes(
                club.Coins,
                packs.Packs.Where(p => !p.RewardOnly).Select(p => new ListedPack(
                    p.Id, p.Name, p.Description, p.Art, (int)p.Section, p.Price, p.CardCount, 0)),
                club.UnopenedPacks.Count,
                Now()),
            Note: "the store's packs from the settings, coin prices only (R-038, T-126)"));

        public BlazeReply Buy(TdfStruct body) => With(body, (shop, _) =>
        {
            // Coins, and no console store product (DIME's number in the request is DID).
            if (Field(body, "CURC")?.Value is not TdfInteger { Value: CoinCurrency }
                || (Field(body, "DID") is { } product && product.Value is not TdfInteger { Value: 0 }))
            {
                return No("only a purchase with coins and without a store product is served (REQ-114)");
            }

            var pack = Integer(body, "PID");
            var bought = shop.Buy(pack);
            return bought.Kind switch
            {
                PurchaseKind.Bought => new BlazeReply(
                    StoreReplies.Purchase(bought.Coins, bought.Pack!.Ticket, pack, bought.Unopened, Now()),
                    Note: $"pack {pack} bought, ticket {bought.Pack.Ticket}, its cards stored (R-038, T-126)"),
                PurchaseKind.NotEnoughCoins => new BlazeReply(
                    ErrorCode: config.Store.NotEnoughCoinsErrorCode,
                    Note: $"refused: {bought.Coins} coins do not cover pack {pack} (REQ-021)"),
                PurchaseKind.UnknownPack => No($"the store has no pack {pack}"),
                _ => new BlazeReply(Declined: true),
            };
        });

        public BlazeReply Open(TdfStruct body) => With(body, (shop, club) =>
        {
            var ticket = Integer(body, "ENT");
            if (!config.Store.OpenPacks)
            {
                return No("opening is switched off (blaze.card_house.store.open_packs)");
            }

            if (club.UnopenedPacks.FirstOrDefault(p => p.Ticket == ticket) is not { } pack)
            {
                return No($"no unopened pack has the ticket {ticket}");
            }

            // The cards are made before the pack is opened, so that a pack the catalog cannot show
            // stays unopened.
            var cards = Cards(pack.Cards.Select(c => (c.Id, c.CatalogId, c.Type)).ToList());
            if (cards.Count != pack.Cards.Count)
            {
                return No($"the catalog gives {cards.Count} of the {pack.Cards.Count} cards of ticket {ticket}");
            }

            // A pick-one pack is only shown here: it opens when the picks are confirmed (T-162).
            if (packs.Find(pack.Definition)?.Choice is { } choice)
            {
                return new BlazeReply(
                    StoreReplies.Offered(
                        PlayerCards.All(cards, config.CardHouseCardGrade, config.CardHousePlayerType, c => packs.QuickSellValue(c.Player.Overall)),
                        club.Coins,
                        ticket,
                        club.UnopenedPacks.Count,
                        Now(),
                        choice.Picks),
                    Note: $"ticket {ticket} is a pick-one pack: {cards.Count} cards offered, {choice.Picks} to keep, nothing opened yet (T-162)");
            }

            var opened = shop.Open(ticket);
            return opened.Kind == OpeningKind.Opened
                ? new BlazeReply(
                    StoreReplies.Opened(
                        PlayerCards.All(cards, config.CardHouseCardGrade, config.CardHousePlayerType, c => packs.QuickSellValue(c.Player.Overall)),
                        opened.Coins,
                        ticket,
                        opened.Unopened,
                        Now()),
                    Note: $"ticket {ticket} opened: the cards stored at its purchase, now in the inbox (R-038, T-126)")
                : No($"the pack of ticket {ticket} cannot be opened: {opened.Kind}");
        });

        // 402: the game sends it after 404 with the same picks (T-162 run, R-061). Before the picks
        // are confirmed they are only checked; after, the kept cards are sent again and nothing
        // changes, so the picks are stored once, at 404.
        public BlazeReply Choose(TdfStruct body) => With(body, (_, club) =>
        {
            if (Picked(body, club) is { } picked)
            {
                return new BlazeReply(Note: $"ticket {Integer(body, "ENT")}: {picked.Picks.Count} picks accepted, not yet stored (T-162)");
            }

            var ticket = Integer(body, "ENT");
            if (Field(body, "CRDS")?.Value is TdfList list
                && club.Packs.FirstOrDefault(p => p.Ticket == ticket && p.OpenedAt is not null) is { } done
                && packs.Find(done.Definition)?.Choice is not null
                && list.Items.OfType<TdfInteger>().Select(i => i.Value).Order().SequenceEqual(done.Cards.Select(c => c.Id).Order()))
            {
                var cards = Cards(done.Cards.Select(c => (c.Id, c.CatalogId, c.Type)).ToList());
                return new BlazeReply(
                    StoreReplies.Opened(
                        PlayerCards.All(cards, config.CardHouseCardGrade, config.CardHousePlayerType, c => packs.QuickSellValue(c.Player.Overall)),
                        club.Coins,
                        ticket,
                        club.UnopenedPacks.Count,
                        Now()),
                    Note: $"ticket {ticket}: the picks were stored at 404, the kept cards sent again (T-162)");
            }

            return No("the picks are not the cards of a pick-one pack");
        });

        // 404: confirms the picks. The picked cards go to the inbox, the others are dropped, once.
        public BlazeReply Confirm(TdfStruct body) => With(body, (shop, club) =>
        {
            if (Picked(body, club) is not { } picked)
            {
                return No("the picks are not the cards of an unopened pick-one pack");
            }

            var opened = shop.ConfirmPicks(picked.Pack.Ticket, picked.Picks, picked.Allowed);
            if (opened.Kind != OpeningKind.Opened)
            {
                return No($"the picks of ticket {picked.Pack.Ticket} cannot be stored: {opened.Kind}");
            }

            var cards = Cards(opened.Pack!.Cards.Select(c => (c.Id, c.CatalogId, c.Type)).ToList());
            return new BlazeReply(
                StoreReplies.Opened(
                    PlayerCards.All(cards, config.CardHouseCardGrade, config.CardHousePlayerType, c => packs.QuickSellValue(c.Player.Overall)),
                    opened.Coins,
                    picked.Pack.Ticket,
                    opened.Unopened,
                    Now()),
                Note: $"ticket {picked.Pack.Ticket}: {cards.Count} picked cards stored in the inbox, the others dropped (T-162)");
        });

        // The pack and the card numbers of a pick request, when they fit an unopened pick-one pack.
        private (SavedPack Pack, IReadOnlyList<long> Picks, int Allowed)? Picked(TdfStruct body, SavedClub club)
        {
            if (Field(body, "CRDS")?.Value is not TdfList { Items.Count: > 0 } list
                || !list.Items.All(item => item is TdfInteger)
                || club.UnopenedPacks.FirstOrDefault(p => p.Ticket == Integer(body, "ENT")) is not { } pack
                || packs.Find(pack.Definition)?.Choice is not { } choice)
            {
                return null;
            }

            var picks = list.Items.Select(item => ((TdfInteger)item).Value).ToList();
            return picks.Count == choice.Picks && picks.Distinct().Count() == picks.Count
                && picks.All(id => pack.Cards.Any(c => c.Id == id))
                ? (pack, picks, choice.Picks)
                : null;
        }

        public BlazeReply Unopened(TdfStruct body) => With(body, (shop, _) =>
        {
            var waiting = shop.Unopened();
            var page = Integer(body, "PAGE");
            // All on page 0: how the game pages was not tried (R-038).
            return new BlazeReply(
                StoreReplies.Unopened(page, page == 0 ? waiting.Select(Waiting) : [], waiting.Count),
                Note: $"the {waiting.Count} unopened packs (R-038, T-126)");
        });

        // The item inbox: the cards revealed and not yet sent to the collection (R-038 section 2).
        public BlazeReply Inbox(TdfStruct body) => With(body, (_, club) =>
        {
            if (Field(body, "DECK")?.Value is not TdfInteger { Value: InboxDeck })
            {
                return No("only the item inbox's deck is listed");
            }

            var page = Integer(body, "PAGE");
            // All on page 0, as with the unopened packs: how the game pages was not tried.
            var cards = page == 0 ? Cards(club.Inbox.Select(c => (c.Id, c.CatalogId, c.CardType)).ToList()) : [];
            return new BlazeReply(
                StoreReplies.Inbox(
                    page,
                    PlayerCards.All(cards, config.CardHouseCardGrade, config.CardHousePlayerType, c => packs.QuickSellValue(c.Player.Overall)),
                    club.Inbox.Count),
                Note: $"{club.Inbox.Count} cards in the item inbox (R-038, T-127)");
        });

        // Quick sell: the cards of the request, all or none (R-038 section 2).
        public BlazeReply Sell(TdfStruct body) => With(body, (_, _) =>
        {
            if (seller is null
                || Field(body, "CID")?.Value is not TdfList { Items.Count: > 0 } list
                || !list.Items.All(item => item is TdfInteger))
            {
                return No("a quick sell names the cards to sell");
            }

            var sale = seller.Sell(list.Items.Select(item => ((TdfInteger)item).Value).ToList());
            return sale.Refusal switch
            {
                CardRefusal.None => new BlazeReply(
                    StoreReplies.Sold(sale.Removed, sale.Coins, sale.Inbox),
                    Note: $"{sale.Removed.Count} cards sold for {sale.Credited} coins, {sale.Coins} coins now (R-038, T-127)"),
                CardRefusal.InLineup => new BlazeReply(
                    ErrorCode: config.Store.ActiveCardErrorCode,
                    Note: $"refused: card {sale.Card} is used by a lineup (R-038 section 6, T-127)"),
                _ => No($"card {sale.Card} cannot be sold: {sale.Refusal}"),
            };
        });

        // Only "Send to collection". Where else the game moves cards ("Send to trade pile" included)
        // is not served: REQ-025.
        public BlazeReply Move(TdfStruct body) => With(body, (shop, _) =>
        {
            if (Field(body, "LIST")?.Value is not TdfList { Items.Count: > 0 } list
                || !list.Items.All(item => item is TdfStruct move
                    && Field(move, "CID")?.Value is TdfInteger
                    && Field(move, "DTYP")?.Value is TdfInteger { Value: CollectionDestination }))
            {
                return No("only a move of cards to the collection is served");
            }

            var cards = list.Items.Select(item => Integer((TdfStruct)item, "CID")).ToList();
            var moved = shop.SendToCollection(cards);
            return moved.Refusal == CardRefusal.None
                ? new BlazeReply(Note: $"{cards.Count} cards sent to the collection (R-038, T-126)")
                : No($"card {moved.Card} cannot be moved: {moved.Refusal}");
        });

        // The store's requests need a saved club and the catalog, and are the one user's (REQ-054).
        private BlazeReply With(TdfStruct body, Func<PackService, SavedClub, BlazeReply> answer) =>
            service is null || store!.Load() is not { } club
                ? new BlazeReply(Declined: true)
                : OtherUser(body, config) ? No("it is another user's") : answer(service, club);

        private BlazeReply No(string why) =>
            new(ErrorCode: config.Store.RefusalErrorCode, Note: $"refused: {why} (T-126)");

        // An unopened pack as it is listed. Its cards' number is the stored one; the rest is its
        // definition's, if the settings still have it.
        private ListedPack Waiting(SavedPack pack)
        {
            var definition = packs.Find(pack.Definition);
            return new ListedPack(
                pack.Definition,
                definition?.Name ?? $"Pack {pack.Definition}",
                definition?.Description ?? $"{pack.Cards.Count} players",
                definition?.Art ?? PackConfig.Default.Packs[0].Art,
                StoreReplies.UnopenedSection,
                definition?.Price ?? 0,
                pack.Cards.Count,
                pack.Ticket,
                definition?.Choice?.Picks ?? 0);
        }

        // The stored cards (number, catalog player) with their players; a card the catalog gives no
        // player for is left out.
        private List<OwnedCard> Cards(IReadOnlyList<(long Id, int CatalogId, int Type)> stored)
        {
            var catalog = CatalogReader.Open(catalogPath!);
            var teams = catalog.TeamIds();
            var players = catalog.Players(stored.Select(c => c.CatalogId))
                .Select(p => CardPlayer.From(p, starter, teams))
                .OfType<CardPlayer>()
                .ToDictionary(p => p.GameId);
            return stored
                .Where(c => players.ContainsKey(c.CatalogId))
                .Select(c => new OwnedCard(c.Id, players[c.CatalogId], c.Type))
                .ToList();
        }

        // The PC's time, in seconds since 1970 (UTC): the unit is inferred.
        private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }
}
