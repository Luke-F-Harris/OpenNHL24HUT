using Hut.Core.Matches;
using Hut.Core.Packs;
using Hut.Core.Starter;
using Hut.Tests.Shared;
using Microsoft.Data.Sqlite;

namespace Hut.Data.Tests;

/// <summary>
/// The wallet, pack and quick-sell services of T-125 (design 3.10, REQ-011, 021, 022, 114): cards
/// drawn and stored at purchase in one transaction with the coins, opened once, kept or sold. Every
/// club, card and player here is made up.
/// </summary>
public sealed class PackStorageTests : IDisposable
{
    private const int Cheap = 1;
    private const int Dear = 2;
    private const int Start = 1000;

    // Low cards (overall below 80) sell for 10, high ones for 70.
    private static readonly PackConfig Config = new(
        0,
        31,
        true,
        [new("low", 0, 10), new("high", 80, 70)],
        [
            new(Cheap, "Cheap", "Made up", "art", PackSection.Essentials, 100, [new(3, [new("low", 3), new("high", 1)])]),
            new(Dear, "Dear", "Made up", "art", PackSection.Special, 450, [new(2, [new("low", 1)]), new(1, [new("high", 1)])]),
        ]);

    private readonly string folder = Path.Combine(Path.GetTempPath(), "hut-packs-" + Guid.NewGuid().ToString("N"));

    // Half of each position at overall 70 to 74, half at 80 to 84.
    private readonly List<MadeUpCatalog.Player> pool = MadeUpCatalog.Pool()
        .Select((p, i) => p with { Overall = 70 + (i / 6 % 2 * 10) + (i % 5) })
        .ToList();

    private readonly Clock clock = new();
    private int seed;

    private string DbPath => Path.Combine(folder, "data", "club.db");

    private string CatalogPath => Path.Combine(folder, "data", "catalog.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_purchase_takes_the_price_writes_the_ledger_row_and_stores_the_drawn_cards()
    {
        var (store, packs, _) = Club();
        clock.Now = clock.Now.AddHours(1);

        var purchase = packs.Buy(Cheap);

        Assert.Equal((PurchaseKind.Bought, Start - 100L, 1), (purchase.Kind, purchase.Coins, purchase.Unopened));
        var pack = purchase.Pack!;
        Assert.True(pack.Ticket > 0);
        Assert.Equal((Cheap, clock.Now, (DateTimeOffset?)null), (pack.Definition, pack.BoughtAt, pack.OpenedAt));
        // Numbered after the club's three cards.
        Assert.Equal([4L, 5, 6], pack.Cards.Select(c => c.Id));
        Assert.Equal(3, pack.Cards.Select(c => c.CatalogId).Distinct().Count());
        Assert.All(pack.Cards, c => Assert.Contains(pool, p => p.GameId == c.CatalogId));

        var club = ClubStore.Open(DbPath).Load()!;
        Assert.Equal((Start - 100L, Start - 100L), (club.Coins, club.LedgerSum));
        Assert.Equal(Text(pack), Text(Assert.Single(club.Packs)));
        var entry = store.Ledger()[^1];
        Assert.Equal(
            ("pack_purchase", -100L, "pack", (long?)pack.Ticket, clock.Now),
            (entry.Kind, entry.CoinsDelta, entry.RefType, entry.RefId, entry.At));
    }

    [Fact]
    public void Cards_of_an_unopened_pack_are_in_neither_the_inbox_nor_the_collection()
    {
        var (_, packs, _) = Club();

        var bought = packs.Buy(Cheap).Pack!;

        Assert.Empty(packs.Inbox());
        Assert.Equal([1L, 2, 3], packs.Collection().Select(c => c.Id));
        Assert.Equal([1L, 2, 3], ClubStore.Open(DbPath).Load()!.Cards.Select(c => c.Id));
        Assert.Equal(bought.Ticket, Assert.Single(packs.Unopened()).Ticket);
    }

    [Fact]
    public void Too_few_coins_or_an_unknown_pack_changes_nothing()
    {
        var (_, packs, _) = Club(coins: 449);
        var before = Dump();

        var dear = packs.Buy(Dear);
        var unknown = packs.Buy(99);

        Assert.Equal((PurchaseKind.NotEnoughCoins, 449L, null), (dear.Kind, dear.Coins, dear.Pack));
        Assert.Equal((PurchaseKind.UnknownPack, null), (unknown.Kind, unknown.Pack));
        Assert.Equal(before, Dump());
    }

    [Fact]
    public void The_whole_balance_can_be_spent()
    {
        var (_, packs, _) = Club(coins: 450);

        var purchase = packs.Buy(Dear);

        Assert.Equal((PurchaseKind.Bought, 0L), (purchase.Kind, purchase.Coins));
        Assert.Equal(PurchaseKind.NotEnoughCoins, packs.Buy(Cheap).Kind);
    }

    [Fact]
    public void Without_a_club_nothing_is_bought()
    {
        MadeUpCatalog.Write(CatalogPath, pool);
        var packs = Packs(ClubStore.Open(DbPath, clock));
        var before = Dump();

        Assert.Equal(PurchaseKind.NoClub, packs.Buy(Cheap).Kind);
        Assert.Equal(before, Dump());
    }

    [Theory]
    [InlineData("CREATE TRIGGER stop BEFORE INSERT ON pack_open BEGIN SELECT RAISE(ABORT, 'stop'); END")]
    [InlineData("CREATE TRIGGER stop BEFORE INSERT ON ledger BEGIN SELECT RAISE(ABORT, 'stop'); END")]
    [InlineData("CREATE TRIGGER stop BEFORE UPDATE OF coins ON club BEGIN SELECT RAISE(ABORT, 'stop'); END")]
    public void A_purchase_that_fails_part_way_changes_nothing(string trap)
    {
        var (_, packs, _) = Club();
        Execute(trap);
        var before = Dump();

        Assert.Throws<ClubStoreException>(() => packs.Buy(Cheap));

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_purchase_whose_cards_cannot_be_drawn_changes_nothing()
    {
        var (_, packs, _) = Club();
        MadeUpCatalog.Write(CatalogPath, pool.Where(p => p.Overall < 80));
        var before = Dump();

        Assert.Throws<PackDrawException>(() => packs.Buy(Cheap));
        File.Delete(CatalogPath);
        Assert.Throws<CatalogReadException>(() => packs.Buy(Cheap));

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void Opening_gives_exactly_the_stored_cards_draws_nothing_and_puts_them_in_the_inbox()
    {
        var (store, packs, _) = Club();
        var bought = packs.Buy(Cheap).Pack!;
        var boughtAt = clock.Now;
        var ledger = store.Ledger().Count;
        // No catalog and no definitions: opening needs neither.
        File.Delete(CatalogPath);
        clock.Now = clock.Now.AddDays(1);

        var opening = new PackService(
            ClubStore.Open(DbPath, clock), CatalogPath, Config with { Packs = [] }, StarterSquadConfig.Default,
            () => throw new InvalidOperationException("opening draws nothing")).Open(bought.Ticket);

        Assert.Equal((OpeningKind.Opened, Start - 100L, 0), (opening.Kind, opening.Coins, opening.Unopened));
        Assert.Equal(bought.Cards, opening.Pack!.Cards);
        Assert.Equal(
            (Cheap, (DateTimeOffset?)clock.Now, boughtAt),
            (opening.Pack.Definition, opening.Pack.OpenedAt, opening.Pack.BoughtAt));
        Assert.Equal(
            bought.Cards.Select(c => (c.Id, c.CatalogId, "bought_pack", CardPile.Inbox)),
            packs.Inbox().Select(c => (c.Id, c.CatalogId, c.Source, c.Pile)));
        Assert.Equal([1L, 2, 3], packs.Collection().Select(c => c.Id));
        Assert.Empty(packs.Unopened());
        Assert.Equal(ledger, store.Ledger().Count);
        store.Verify();
    }

    [Fact]
    public void A_ticket_opens_once_and_an_unknown_one_is_refused()
    {
        var (_, packs, sales) = Club();
        var first = packs.Buy(Cheap).Pack!;
        var second = packs.Buy(Cheap).Pack!;
        packs.Open(first.Ticket);
        sales.Sell([first.Cards[0].Id]);
        var before = Dump();

        var again = packs.Open(first.Ticket);
        var unknown = packs.Open(second.Ticket + 1);
        var zero = packs.Open(0);

        Assert.Equal((OpeningKind.AlreadyOpened, null), (again.Kind, again.Pack));
        Assert.Equal((OpeningKind.UnknownTicket, null), (unknown.Kind, unknown.Pack));
        Assert.Equal(OpeningKind.UnknownTicket, zero.Kind);
        Assert.Equal(1, again.Unopened);
        Assert.Equal(before, Dump());
    }

    [Theory]
    [InlineData("CREATE TRIGGER stop BEFORE INSERT ON card WHEN NEW.id = 6 BEGIN SELECT RAISE(ABORT, 'stop'); END")]
    [InlineData("CREATE TRIGGER stop BEFORE UPDATE ON pack_open BEGIN SELECT RAISE(ABORT, 'stop'); END")]
    public void An_opening_that_fails_part_way_changes_nothing(string trap)
    {
        var (_, packs, _) = Club();
        var ticket = packs.Buy(Cheap).Pack!.Ticket;
        Execute(trap);
        var before = Dump();

        Assert.Throws<ClubStoreException>(() => packs.Open(ticket));

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void Sending_to_the_collection_moves_the_cards()
    {
        var (_, packs, _) = Club();
        packs.Open(packs.Buy(Cheap).Pack!.Ticket);

        var move = packs.SendToCollection([5]);

        Assert.Equal((CardRefusal.None, 2), (move.Refusal, move.Inbox));
        Assert.Equal([4L, 6], packs.Inbox().Select(c => c.Id));
        Assert.Equal([1L, 2, 3, 5], packs.Collection().Select(c => c.Id));
        // A card that is there already stays.
        Assert.Equal(CardRefusal.None, packs.SendToCollection([5, 1]).Refusal);
    }

    [Fact]
    public void A_move_that_names_an_unknown_card_or_one_of_an_unopened_pack_changes_nothing()
    {
        var (_, packs, _) = Club();
        packs.Open(packs.Buy(Cheap).Pack!.Ticket);
        var hidden = packs.Buy(Cheap).Pack!.Cards[0].Id;
        var before = Dump();

        var unknown = packs.SendToCollection([4, 999]);
        var unopened = packs.SendToCollection([4, hidden]);

        Assert.Equal((CardRefusal.UnknownCard, 999L, 3), (unknown.Refusal, unknown.Card, unknown.Inbox));
        Assert.Equal((CardRefusal.UnopenedCard, hidden), (unopened.Refusal, unopened.Card));
        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_move_that_fails_part_way_changes_nothing()
    {
        var (_, packs, _) = Club();
        packs.Open(packs.Buy(Cheap).Pack!.Ticket);
        Execute("CREATE TRIGGER stop BEFORE UPDATE ON card WHEN OLD.id = 5 BEGIN SELECT RAISE(ABORT, 'stop'); END");
        var before = Dump();

        Assert.Throws<ClubStoreException>(() => packs.SendToCollection([4, 5]));

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_quick_sell_removes_the_cards_and_credits_their_values_with_a_ledger_row_each()
    {
        var (store, packs, sales) = Club();
        var cards = packs.Open(packs.Buy(Dear).Pack!.Ticket).Pack!.Cards;
        packs.SendToCollection([cards[2].Id]);

        // One from the inbox (low), one from the collection (high).
        Assert.Equal([10, 70], new[] { cards[0], cards[2] }.Select(c => sales.Value(c.CatalogId)!.Value));
        var sale = sales.Sell([cards[0].Id, cards[2].Id, cards[0].Id]);

        Assert.Equal((CardRefusal.None, 80L, Start - 450 + 80L, 1), (sale.Refusal, sale.Credited, sale.Coins, sale.Inbox));
        Assert.Equal([cards[0].Id, cards[2].Id], sale.Removed);
        var club = ClubStore.Open(DbPath).Load()!;
        Assert.Equal([1L, 2, 3, cards[1].Id], club.Cards.Select(c => c.Id));
        Assert.Equal((sale.Coins, sale.Coins), (club.Coins, club.LedgerSum));
        Assert.Equal(
            [("quick_sell", 10L, "card", cards[0].Id), ("quick_sell", 70L, "card", cards[2].Id)],
            store.Ledger().TakeLast(2).Select(e => (e.Kind, e.CoinsDelta, e.RefType!, e.RefId!.Value)));
    }

    [Fact]
    public void A_starter_card_in_no_lineup_sells_for_its_bands_value()
    {
        var (_, _, sales) = Club();

        var sale = sales.Sell([3]);

        Assert.Equal((CardRefusal.None, 10L), (sale.Refusal, sale.Credited));
    }

    [Fact]
    public void A_quick_sell_of_an_unknown_card_an_unopened_one_or_one_a_lineup_uses_changes_nothing()
    {
        var (store, packs, sales) = Club();
        var open = packs.Open(packs.Buy(Cheap).Pack!.Ticket).Pack!.Cards;
        var hidden = packs.Buy(Cheap).Pack!.Cards[1].Id;
        // Card 2 stands only in a lineup that is not the active one.
        store.AddLineup("Other", TestLineup.Of(2), LineupValues.None, activate: false);
        var before = Dump();

        foreach (var (card, refusal) in new[]
        {
            (999L, CardRefusal.UnknownCard), (0L, CardRefusal.UnknownCard), (hidden, CardRefusal.UnopenedCard),
            (1L, CardRefusal.InLineup), (2L, CardRefusal.InLineup),
        })
        {
            // A card that could be sold is named first: it stays too.
            var sale = sales.Sell([open[0].Id, card]);
            Assert.Equal((refusal, card, 0L, Start - 200L, 3), (sale.Refusal, sale.Card, sale.Credited, sale.Coins, sale.Inbox));
            Assert.Empty(sale.Removed);
        }

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_card_whose_player_the_catalog_lacks_has_no_value_and_is_not_sold()
    {
        var (_, _, sales) = Club();
        MadeUpCatalog.Write(CatalogPath, pool.Skip(3));
        var before = Dump();

        Assert.Equal(CardRefusal.NoValue, sales.Sell([3]).Refusal);
        Assert.Equal(before, Dump());
    }

    [Fact]
    public void A_sold_card_cannot_be_sold_again_and_its_number_is_not_given_again()
    {
        var (_, packs, sales) = Club();
        var last = packs.Open(packs.Buy(Cheap).Pack!.Ticket).Pack!.Cards[^1].Id;
        sales.Sell([last]);

        Assert.Equal(CardRefusal.UnknownCard, sales.Sell([last]).Refusal);
        Assert.Equal(last + 1, packs.Buy(Cheap).Pack!.Cards[0].Id);
    }

    [Theory]
    [InlineData("CREATE TRIGGER stop BEFORE DELETE ON card WHEN OLD.id = 5 BEGIN SELECT RAISE(ABORT, 'stop'); END")]
    [InlineData("CREATE TRIGGER stop BEFORE INSERT ON ledger WHEN NEW.ref_id = 5 BEGIN SELECT RAISE(ABORT, 'stop'); END")]
    [InlineData("CREATE TRIGGER stop BEFORE UPDATE OF coins ON club WHEN NEW.coins > OLD.coins BEGIN SELECT RAISE(ABORT, 'stop'); END")]
    public void A_quick_sell_that_fails_part_way_changes_nothing(string trap)
    {
        var (_, packs, sales) = Club();
        packs.Open(packs.Buy(Cheap).Pack!.Ticket);
        Execute(trap);
        var before = Dump();

        Assert.Throws<ClubStoreException>(() => sales.Sell([4, 5]));

        Assert.Equal(before, Dump());
    }

    [Fact]
    public void The_card_type_of_each_drawn_card_is_stored_with_the_pack_and_goes_to_the_card_when_it_opens()
    {
        var (store, packs, _) = Club();

        var bought = store.BuyTypedPack(Cheap, 100, () => [(pool[0].GameId, 0), (pool[1].GameId, 5), (pool[2].GameId, 255)]);

        Assert.Equal(PurchaseKind.Bought, bought.Kind);
        Assert.Equal([0, 5, 255], bought.Pack!.Cards.Select(c => c.Type));
        Assert.Equal([0, 5, 255], ClubStore.Open(DbPath).Load()!.Packs[0].Cards.Select(c => c.Type));
        Assert.All(ClubStore.Open(DbPath).Load()!.Cards, c => Assert.Equal(0, c.CardType));

        packs.Open(bought.Pack.Ticket);

        var inbox = ClubStore.Open(DbPath).Load()!.Inbox;
        Assert.Equal([0, 5, 255], inbox.Select(c => c.CardType));
        packs.SendToCollection(inbox.Select(c => c.Id).ToList());
        Assert.Equal([5, 255], ClubStore.Open(DbPath).Load()!.Collection.Where(c => c.CardType > 0).Select(c => c.CardType));
    }

    [Fact]
    public void A_pack_stored_before_card_types_reads_as_cards_of_type_0()
    {
        var (_, packs, _) = Club();
        var bought = packs.Buy(Cheap).Pack!;
        Execute("UPDATE pack_open SET cards_json = '[{\"Id\":4,\"CatalogId\":1001},{\"Id\":5,\"CatalogId\":1002}]'");

        var stored = ClubStore.Open(DbPath).Load()!.Packs[0];
        packs.Open(bought.Ticket);

        Assert.Equal([0, 0], stored.Cards.Select(c => c.Type));
        Assert.All(ClubStore.Open(DbPath).Load()!.Inbox, c => Assert.Equal(0, c.CardType));
    }

    [Fact]
    public void A_card_type_outside_0_to_255_cannot_be_opened_into_the_club()
    {
        var (store, _, _) = Club();

        var bought = store.BuyTypedPack(Cheap, 100, () => [(pool[0].GameId, 256)]);
        Assert.Throws<ClubStoreException>(() => store.OpenPack(bought.Pack!.Ticket));

        Assert.Empty(ClubStore.Open(DbPath).Load()!.Inbox);
    }

    [Fact]
    public void Confirming_the_picks_of_a_pick_one_pack_keeps_only_the_picked_card_once()
    {
        var (store, packs, _) = Club();
        var bought = packs.Buy(Cheap).Pack!;
        var ledger = store.Ledger().Count;
        var pick = bought.Cards[1];

        var opening = packs.ConfirmPicks(bought.Ticket, [pick.Id], 1);

        Assert.Equal((OpeningKind.Opened, 0), (opening.Kind, opening.Unopened));
        Assert.Equal([pick], opening.Pack!.Cards);
        Assert.Equal([pick.Id], packs.Inbox().Select(c => c.Id));
        Assert.Equal([1L, 2, 3], packs.Collection().Select(c => c.Id));
        // The cards not picked are in no list of the club, and the pack keeps only the picked one.
        Assert.Single(ClubStore.Open(DbPath).Load()!.Packs.Single(p => p.Ticket == bought.Ticket).Cards);
        Assert.Equal(ledger, store.Ledger().Count);

        var before = Dump();
        var again = packs.ConfirmPicks(bought.Ticket, [pick.Id], 1);
        var other = packs.ConfirmPicks(bought.Ticket, [bought.Cards[0].Id], 1);
        Assert.Equal((OpeningKind.AlreadyOpened, OpeningKind.AlreadyOpened), (again.Kind, other.Kind));
        Assert.Equal(before, Dump());
        store.Verify();
    }

    [Fact]
    public void Picks_that_are_not_the_packs_cards_or_not_the_allowed_number_change_nothing()
    {
        var (_, packs, _) = Club();
        var bought = packs.Buy(Cheap).Pack!;
        var before = Dump();

        Assert.Equal(OpeningKind.BadPicks, packs.ConfirmPicks(bought.Ticket, [bought.Cards[0].Id + 100], 1).Kind);
        Assert.Equal(OpeningKind.BadPicks, packs.ConfirmPicks(bought.Ticket, [], 1).Kind);
        Assert.Equal(OpeningKind.BadPicks, packs.ConfirmPicks(bought.Ticket, [bought.Cards[0].Id, bought.Cards[1].Id], 1).Kind);
        Assert.Equal(OpeningKind.BadPicks, packs.ConfirmPicks(bought.Ticket, [bought.Cards[0].Id, bought.Cards[0].Id], 2).Kind);
        Assert.Equal(OpeningKind.UnknownTicket, packs.ConfirmPicks(bought.Ticket + 9, [bought.Cards[0].Id], 1).Kind);
        Assert.Equal(before, Dump());
        Assert.Single(packs.Unopened());
    }

    [Fact]
    public void A_reward_only_pack_cannot_be_bought()
    {
        var (store, _, _) = Club();
        var packs = new PackService(
            store,
            CatalogPath,
            Config with
            {
                Packs = [.. Config.Packs, new(9, "Reward", "Made up", "art", PackSection.Special, 0, [new(3, [new("low", 1)])], new ChoiceRules(1), true)],
            },
            StarterSquadConfig.Default,
            () => ++seed);

        Assert.Equal(PurchaseKind.UnknownPack, packs.Buy(9).Kind);
        Assert.Empty(packs.Unopened());
    }

    [Fact]
    public void A_new_club_has_none_of_the_old_ones_packs_and_tickets_are_not_given_again()
    {
        var (store, packs, _) = Club();
        var old = packs.Buy(Cheap).Pack!.Ticket;

        store.CreateClub(NewClub(Start));

        Assert.Empty(packs.Unopened());
        Assert.Equal(OpeningKind.UnknownTicket, packs.Open(old).Kind);
        var next = packs.Buy(Cheap).Pack!;
        Assert.True(next.Ticket > old);
        Assert.Equal(4, next.Cards[0].Id);
    }

    // The property of design 3.10 and of T-125's verification: whatever is done, in whatever order,
    // the coins equal the ledger's sum, a refusal changes nothing, an opened pack gives what was
    // stored at its purchase, and no card number stands for two cards.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Any_sequence_of_operations_keeps_the_coins_equal_to_the_ledger(int run)
    {
        var (store, packs, sales) = Club(coins: 1500);
        var random = new Random(run);
        var bought = new Dictionary<long, IReadOnlyList<PackCard>>();
        var opened = new HashSet<long>();
        var cards = store.Load()!.Cards.ToDictionary(c => c.Id, c => c.CatalogId);
        var sold = new HashSet<long>();
        long coins = 1500;
        var reports = 0;

        for (var step = 0; step < 150; step++)
        {
            var club = store.Load()!;
            var before = Dump();
            var refused = false;
            // Any number the club has used, and some it has not.
            long AnyCard() => random.Next(0, (int)cards.Keys.Max() + 3);
            switch (random.Next(6))
            {
                case 0 or 1:
                    var id = random.Next(1, 4);
                    var price = Config.Find(id)?.Price;
                    var purchase = packs.Buy(id);
                    Assert.Equal(
                        price is null ? PurchaseKind.UnknownPack : price > coins ? PurchaseKind.NotEnoughCoins : PurchaseKind.Bought,
                        purchase.Kind);
                    refused = purchase.Kind != PurchaseKind.Bought;
                    if (!refused)
                    {
                        coins -= price!.Value;
                        bought.Add(purchase.Pack!.Ticket, purchase.Pack.Cards);
                        foreach (var card in purchase.Pack.Cards)
                        {
                            Assert.True(cards.TryAdd(card.Id, card.CatalogId));
                        }
                    }

                    break;
                case 2:
                    var ticket = bought.Count == 0 || random.Next(8) == 0
                        ? random.Next(0, 100)
                        : bought.Keys.ElementAt(random.Next(bought.Count));
                    var opening = packs.Open(ticket);
                    Assert.Equal(
                        !bought.ContainsKey(ticket) ? OpeningKind.UnknownTicket
                        : opened.Contains(ticket) ? OpeningKind.AlreadyOpened : OpeningKind.Opened,
                        opening.Kind);
                    refused = opening.Kind != OpeningKind.Opened;
                    if (!refused)
                    {
                        Assert.Equal(bought[ticket], opening.Pack!.Cards);
                        opened.Add(ticket);
                    }

                    break;
                case 3:
                    var moved = AnyCard();
                    var there = club.Cards.Any(c => c.Id == moved);
                    refused = packs.SendToCollection([moved]).Refusal != CardRefusal.None;
                    Assert.Equal(there, !refused);
                    break;
                case 4:
                    var wanted = Enumerable.Range(0, random.Next(1, 3)).Select(_ => AnyCard()).Distinct().ToList();
                    var sellable = wanted.All(w => club.Cards.Any(c => c.Id == w)
                        && !club.Lineups.Any(l => l.Positions.Contains(w)));
                    var sale = sales.Sell(wanted);
                    Assert.Equal(sellable, sale.Refusal == CardRefusal.None);
                    refused = !sellable;
                    if (sellable)
                    {
                        coins += wanted.Sum(w => (long)sales.Value(cards[w])!.Value);
                        sold.UnionWith(wanted);
                    }

                    break;
                default:
                    store.StartMatch(new NewMatch(72, false, new MatchOpponent(1, 5, "Made up", "MU", 75, []), 1, 2, 5, true));
                    store.RecordResult(new MatchResult($"report {++reports}", 1, new(2, 1, false, false)), new MatchRewards(60, 40, 30));
                    coins += 60;
                    break;
            }

            var after = store.Load()!;
            Assert.Equal((coins, coins), (after.Coins, after.LedgerSum));
            Assert.Equal(coins, store.Ledger().Sum(e => e.CoinsDelta));
            if (refused)
            {
                Assert.Equal(before, Dump());
            }

            var hidden = bought.Where(b => !opened.Contains(b.Key)).SelectMany(b => b.Value).Select(c => c.Id).ToHashSet();
            Assert.Equal(
                cards.Keys.Where(c => !hidden.Contains(c) && !sold.Contains(c)).Order(),
                packs.Inbox().Concat(packs.Collection()).Select(c => c.Id).Order());
            Assert.Equal(bought.Keys.Except(opened).Order(), packs.Unopened().Select(p => p.Ticket).Order());
        }

        Assert.NotEmpty(opened);
        Assert.NotEmpty(sold);
        store.Verify();
    }

    // Three cards: card 1 in the lineup, cards 2 and 3 in none; card 3 is a low one.
    private NewClub NewClub(long coins) => new(
        "Keepers",
        "KEP",
        coins,
        [new(1, pool[0].GameId, "starter_squad"), new(2, pool[1].GameId, "starter_squad"), new(3, pool[2].GameId, "starter_pack")],
        TestLineup.Of(1));

    private (ClubStore Store, PackService Packs, QuickSellService Sales) Club(long coins = Start)
    {
        MadeUpCatalog.Write(CatalogPath, pool);
        var store = ClubStore.Open(DbPath, clock);
        store.CreateClub(NewClub(coins));
        return (store, Packs(store), new QuickSellService(store, CatalogPath, Config));
    }

    private PackService Packs(ClubStore store) => new(store, CatalogPath, Config, StarterSquadConfig.Default, () => ++seed);

    private string Dump() => ClubOfVersion1.Dump(DbPath);

    private static string Text(SavedPack pack) =>
        $"{pack.Ticket} {pack.Definition} {pack.BoughtAt:o} {pack.OpenedAt:o} {string.Join(',', pack.Cards)}";

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DbPath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
