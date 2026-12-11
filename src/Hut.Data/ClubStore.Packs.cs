using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Hut.Data;

/// <summary>
/// The rows of packs and of the cards that come from them (T-125, design 3.10). A bought pack's
/// cards are stored with it (pack_open.cards_json) and become rows of card only when it is opened,
/// so until then they are in no list of the club's cards. Their numbers are taken at the purchase,
/// and no card number is taken twice (club.last_card). Every change is one transaction.
/// </summary>
public sealed partial class ClubStore
{
    private const string PackPurchaseKind = "pack_purchase";
    private const string QuickSellKind = "quick_sell";
    private const string BoughtPackSource = "bought_pack";

    /// <summary>
    /// Buys a pack: with enough coins, draws its cards, stores them as an unopened pack under a new
    /// ticket and takes the price with a ledger row.
    /// </summary>
    /// <param name="price">The price in coins, 0 or more.</param>
    /// <param name="draw">
    /// The catalog numbers of the pack's cards, at least one; called only when the coins suffice.
    /// What it throws goes to the caller, and nothing has changed.
    /// </param>
    /// <exception cref="ClubStoreException">Not written; nothing changed.</exception>
    public PackPurchase BuyPack(int definition, int price, Func<IReadOnlyList<int>> draw) =>
        BuyTypedPack(definition, price, () => draw().Select(id => (id, 0)).ToList());

    /// <summary>As <see cref="BuyPack"/>, with a card type (0 to 255) for each card drawn (T-159).</summary>
    /// <param name="price">The price in coins, 0 or more.</param>
    /// <param name="draw">The catalog number and card type of each card, at least one.</param>
    /// <exception cref="ClubStoreException">Not written; nothing changed.</exception>
    public PackPurchase BuyTypedPack(int definition, int price, Func<IReadOnlyList<(int CatalogId, int Type)>> draw) => Guard(() =>
    {
        ArgumentOutOfRangeException.ThrowIfNegative(price);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        if (Balance(connection, transaction) is not { } coins)
        {
            return new PackPurchase(PurchaseKind.NoClub, null, 0, 0);
        }

        if (coins < price)
        {
            return new PackPurchase(PurchaseKind.NotEnoughCoins, null, coins, UnopenedCount(connection, transaction));
        }

        var ticket = AddUnopenedPack(connection, transaction, definition, draw());
        Book(connection, transaction, PackPurchaseKind, -price, "pack", ticket, $"pack {definition} bought");
        var bought = ReadPacks(connection, transaction, "WHERE ticket = $ticket", ("$ticket", ticket))[0];
        var unopened = UnopenedCount(connection, transaction);
        transaction.Commit();
        return new PackPurchase(PurchaseKind.Bought, bought, coins - price, unopened);
    });

    /// <summary>
    /// Opens a bought pack, once: the cards stored with it become cards of the club, in the inbox.
    /// </summary>
    /// <exception cref="ClubStoreException">Not read or not written; nothing changed.</exception>
    public PackOpening OpenPack(long ticket) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        var coins = Balance(connection, transaction) ?? 0;
        var found = ReadPacks(connection, transaction, "WHERE ticket = $ticket", ("$ticket", ticket));
        if (found.Count == 0 || found[0].OpenedAt is not null)
        {
            return new PackOpening(
                found.Count == 0 ? OpeningKind.UnknownTicket : OpeningKind.AlreadyOpened,
                null,
                coins,
                UnopenedCount(connection, transaction));
        }

        foreach (var card in found[0].Cards)
        {
            Run(
                connection,
                transaction,
                "INSERT INTO card (id, catalog_id, acquired_at, source, pile, card_type) VALUES ($id, $catalog, $at, $source, 'inbox', $type)",
                ("$id", card.Id),
                ("$type", card.Type),
                ("$catalog", card.CatalogId),
                ("$at", found[0].BoughtAt.ToString("o", CultureInfo.InvariantCulture)),
                ("$source", BoughtPackSource));
        }

        Run(
            connection,
            transaction,
            "UPDATE pack_open SET opened_at = $at WHERE ticket = $ticket",
            ("$at", Now()),
            ("$ticket", ticket));
        var opened = ReadPacks(connection, transaction, "WHERE ticket = $ticket", ("$ticket", ticket))[0];
        var unopened = UnopenedCount(connection, transaction);
        transaction.Commit();
        return new PackOpening(OpeningKind.Opened, opened, coins, unopened);
    });

    /// <summary>
    /// Opens a pick-one pack (T-162), once: only the picked cards become cards of the club, in the
    /// inbox, and the pack keeps only them. The cards not picked are dropped for good. A second
    /// call for the same ticket changes nothing.
    /// </summary>
    /// <param name="picks">The numbers of the cards kept; each is one of the pack's cards, none twice.</param>
    /// <param name="allowed">How many cards the pack lets be kept; <paramref name="picks"/> holds exactly that many.</param>
    /// <exception cref="ClubStoreException">Not read or not written; nothing changed.</exception>
    public PackOpening ConfirmPicks(long ticket, IReadOnlyList<long> picks, int allowed) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        var coins = Balance(connection, transaction) ?? 0;
        var found = ReadPacks(connection, transaction, "WHERE ticket = $ticket", ("$ticket", ticket));
        if (found.Count == 0 || found[0].OpenedAt is not null)
        {
            return new PackOpening(
                found.Count == 0 ? OpeningKind.UnknownTicket : OpeningKind.AlreadyOpened,
                null,
                coins,
                UnopenedCount(connection, transaction));
        }

        var kept = found[0].Cards.Where(c => picks.Contains(c.Id)).ToList();
        if (picks.Count != allowed || picks.Distinct().Count() != picks.Count || kept.Count != picks.Count)
        {
            return new PackOpening(OpeningKind.BadPicks, null, coins, UnopenedCount(connection, transaction));
        }

        foreach (var card in kept)
        {
            Run(
                connection,
                transaction,
                "INSERT INTO card (id, catalog_id, acquired_at, source, pile, card_type) VALUES ($id, $catalog, $at, $source, 'inbox', $type)",
                ("$id", card.Id),
                ("$type", card.Type),
                ("$catalog", card.CatalogId),
                ("$at", found[0].BoughtAt.ToString("o", CultureInfo.InvariantCulture)),
                ("$source", BoughtPackSource));
        }

        Run(
            connection,
            transaction,
            "UPDATE pack_open SET opened_at = $at, cards_json = $cards WHERE ticket = $ticket",
            ("$at", Now()),
            ("$cards", JsonSerializer.Serialize(kept)),
            ("$ticket", ticket));
        var opened = ReadPacks(connection, transaction, "WHERE ticket = $ticket", ("$ticket", ticket))[0];
        var unopened = UnopenedCount(connection, transaction);
        transaction.Commit();
        return new PackOpening(OpeningKind.Opened, opened, coins, unopened);
    });

    /// <summary>
    /// Puts cards into the collection; one that is there already stays. A card that is unknown or in
    /// an unopened pack refuses the whole move.
    /// </summary>
    /// <exception cref="ClubStoreException">Not read or not written; nothing changed.</exception>
    public CardMove SendToCollection(IReadOnlyList<long> cards) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        foreach (var card in cards.Distinct())
        {
            if (Run(connection, transaction, "UPDATE card SET pile = 'collection' WHERE id = $id", ("$id", card)) == 0)
            {
                var why = Missing(connection, transaction, card);
                transaction.Rollback();
                return new CardMove(why, card, InboxCount(connection, null));
            }
        }

        var inbox = InboxCount(connection, transaction);
        transaction.Commit();
        return new CardMove(CardRefusal.None, 0, inbox);
    });

    /// <summary>
    /// Quick sell (REQ-022): removes the cards and credits each one's value with a ledger row. One
    /// card that is unknown, in an unopened pack, used by any lineup or without a value refuses the
    /// whole sale.
    /// </summary>
    /// <param name="value">A card's value in coins, 0 or more; null when it has none.</param>
    /// <exception cref="ClubStoreException">Not read or not written; nothing changed.</exception>
    public CardSale SellCards(IReadOnlyList<long> cards, Func<SavedCard, long?> value) => Guard(() =>
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        var sold = cards.Distinct().ToList();
        long credited = 0;
        foreach (var id in sold)
        {
            var card = ReadCards(connection, transaction, Migrations.All[^1].Version, "WHERE id = $id", ("$id", id))
                .SingleOrDefault();
            long worth = 0;
            CardRefusal why;
            if (card is null)
            {
                why = Missing(connection, transaction, id);
            }
            else if (Number(connection, transaction, "SELECT 1 FROM lineup_slot WHERE card_id = $id LIMIT 1", ("$id", id)) is not null)
            {
                why = CardRefusal.InLineup;
            }
            else
            {
                var found = value(card);
                why = found is null ? CardRefusal.NoValue : CardRefusal.None;
                worth = found ?? 0;
            }

            if (why != CardRefusal.None)
            {
                transaction.Rollback();
                using var after = connection.BeginTransaction();
                return new CardSale(why, id, [], 0, Balance(connection, after) ?? 0, InboxCount(connection, after));
            }

            ArgumentOutOfRangeException.ThrowIfNegative(worth, nameof(value));
            Run(connection, transaction, "DELETE FROM card WHERE id = $id", ("$id", id));
            Book(connection, transaction, QuickSellKind, worth, "card", id, "quick sell");
            credited += worth;
        }

        var coins = Balance(connection, transaction) ?? 0;
        var inbox = InboxCount(connection, transaction);
        transaction.Commit();
        return new CardSale(CardRefusal.None, 0, sold, credited, coins, inbox);
    });

    // Stores a pack's drawn cards under a new ticket, which is returned.
    private long AddUnopenedPack(
        SqliteConnection connection, SqliteTransaction transaction, int definition, IReadOnlyList<(int CatalogId, int Type)> drawn)
    {
        if (drawn.Count == 0)
        {
            throw new ClubStoreException($"Pack {definition} drew no card.");
        }

        var last = Number(connection, transaction, "SELECT last_card FROM club")!.Value;
        var cards = drawn.Select((card, at) => new PackCard(last + at + 1, card.CatalogId, card.Type)).ToList();
        Run(connection, transaction, "UPDATE club SET last_card = $last", ("$last", cards[^1].Id));
        Run(
            connection,
            transaction,
            "INSERT INTO pack_open (at, pack_def, cards_json) VALUES ($at, $pack, $cards)",
            ("$at", Now()),
            ("$pack", definition),
            ("$cards", JsonSerializer.Serialize(cards)));
        // The row's number is never given twice (AUTOINCREMENT), so it serves as the ticket.
        var ticket = Number(connection, transaction, "SELECT last_insert_rowid()")!.Value;
        Run(connection, transaction, "UPDATE pack_open SET ticket = id WHERE id = $id", ("$id", ticket));
        return ticket;
    }

    // Why there is no card of this number among the club's.
    private static CardRefusal Missing(SqliteConnection connection, SqliteTransaction transaction, long card) =>
        ReadPacks(connection, transaction, "WHERE opened_at IS NULL").Any(p => p.Cards.Any(c => c.Id == card))
            ? CardRefusal.UnopenedCard
            : CardRefusal.UnknownCard;

    private static int UnopenedCount(SqliteConnection connection, SqliteTransaction transaction) =>
        (int)Number(connection, transaction, "SELECT COUNT(*) FROM pack_open WHERE opened_at IS NULL")!.Value;

    private static int InboxCount(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = Command(connection, "SELECT COUNT(*) FROM card WHERE pile = 'inbox'");
        command.Transaction = transaction;
        return (int)(long)command.ExecuteScalar()!;
    }

    private static List<SavedPack> ReadPacks(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string where = "",
        params (string Name, object Value)[] values)
    {
        using var command = Command(
            connection, $"SELECT ticket, pack_def, at, opened_at, cards_json FROM pack_open {where} ORDER BY id");
        command.Transaction = transaction;
        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value);
        }

        using var reader = command.ExecuteReader();
        var packs = new List<SavedPack>();
        DateTimeOffset At(int column) => DateTimeOffset.Parse(reader.GetString(column), CultureInfo.InvariantCulture);
        while (reader.Read())
        {
            var ticket = reader.GetInt64(0);
            List<PackCard> cards;
            try
            {
                cards = JsonSerializer.Deserialize<List<PackCard>>(reader.GetString(4))
                    ?? throw new ClubStoreException($"Pack ticket {ticket} of the club names no cards.");
            }
            catch (JsonException e)
            {
                throw new ClubStoreException($"The cards of pack ticket {ticket} of the club cannot be read.", e);
            }

            packs.Add(new SavedPack(ticket, reader.GetInt32(1), At(2), reader.IsDBNull(3) ? null : At(3), cards));
        }

        return packs;
    }
}
