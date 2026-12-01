using Hut.Data;

namespace Hut.Admin;

/// <summary>
/// hut-admin club: prints the saved club (T-093). With the catalog the cards show their
/// players; the names appear on the console only and are never written anywhere.
/// </summary>
public static class ClubCommand
{
    private static readonly string[] Positions = ["C", "LW", "RW", "LD", "RD", "G"];

    public static int Run(ClubStore? store, CatalogReader? catalog, TextWriter output, TextWriter error)
    {
        var club = store?.Load();
        if (club is null)
        {
            output.WriteLine("No club is saved.");
            return 0;
        }

        var players = catalog?.Players(club.Cards.Select(c => c.CatalogId)).ToDictionary(p => p.GameId) ?? [];
        string Describe(SavedCard card) =>
            players.TryGetValue(card.CatalogId, out var p)
                ? $"catalog {card.CatalogId}  {p.LastName}, {p.FirstName}  {Positions[p.Position]}  overall {p.Overall?.ToString() ?? "?"}"
                : $"catalog {card.CatalogId}";

        output.WriteLine($"Club: {club.Name} [{club.Abbreviation}]");
        output.WriteLine($"Created: {club.CreatedAt:u}");
        output.WriteLine($"Coins: {club.Coins} (ledger sum {club.LedgerSum})");
        output.WriteLine($"Cards: {club.Cards.Count}");
        foreach (var card in club.Cards)
        {
            output.WriteLine($"  card {card.Id}  {card.Source}  {Describe(card)}");
        }

        var byId = club.Cards.ToDictionary(c => c.Id);
        output.WriteLine($"Lineup: {club.Lineup.Count} slots");
        foreach (var slot in club.Lineup)
        {
            output.WriteLine($"  slot {slot.Slot}  card {slot.CardId}  {Describe(byId[slot.CardId])}");
        }

        if (club.Coins == club.LedgerSum)
        {
            return 0;
        }

        error.WriteLine($"The club's balance ({club.Coins}) differs from the ledger's sum ({club.LedgerSum}).");
        return 1;
    }
}
