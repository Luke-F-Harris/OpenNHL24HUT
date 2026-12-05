using Hut.Core.Lineups;
using Hut.Core.Matches;
using Hut.Data;

namespace Hut.Admin;

/// <summary>
/// hut-admin club: prints the saved club (T-093). With the catalog the cards show their
/// players; the names appear on the console only and are never written anywhere.
/// </summary>
public static class ClubCommand
{
    private static readonly string[] Positions = ["C", "LW", "RW", "LD", "RD", "G"];

    public static int Run(ClubPreview? preview, CatalogReader? catalog, TextWriter output, TextWriter error)
    {
        var club = preview?.Club;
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

        if (preview!.NeedsMigration)
        {
            output.WriteLine(
                "club.db is of an earlier schema: shown as the server will move it at its next start; the file is unchanged.");
        }

        output.WriteLine($"Club: {club.Name} [{club.Abbreviation}]");
        output.WriteLine($"Created: {club.CreatedAt:u}");
        output.WriteLine($"Coins: {club.Coins} (ledger sum {club.LedgerSum})");
        output.WriteLine($"Cards: {club.Cards.Count}");
        foreach (var card in club.Cards)
        {
            output.WriteLine($"  card {card.Id}  {card.Source}  {Describe(card)}");
        }

        var byId = club.Cards.ToDictionary(c => c.Id);
        output.WriteLine($"Lineups: {club.Lineups.Count}");
        foreach (var lineup in club.Lineups)
        {
            var filled = lineup.Positions.Where(card => card != 0).ToList();
            output.WriteLine(
                $"Lineup {lineup.Id} \"{lineup.Name}\"{(lineup.IsActive ? " (active)" : "")}: {filled.Count} of "
                + $"{LineupShape.Positions} positions filled, {filled.Distinct().Count()} different cards");
            var values = lineup.Values;
            var kept = new (string Tag, byte[]? Value)[]
            {
                ("STGY", values.Strategies), ("ABTY", values.Abilities), ("AUCT", values.AudioCity),
                ("AUGH", values.GoalHorn), ("AUTM", values.AudioTeam),
            }.Where(v => v.Value is not null).Select(v => v.Tag).ToList();
            output.WriteLine($"  kept values: {(kept.Count == 0 ? "none" : string.Join(", ", kept))}");
            foreach (var type in LineupShape.LineTypes)
            {
                for (var line = 0; line < type.Lines; line++)
                {
                    output.WriteLine($"  {type.Name} {line + 1}:");
                    foreach (var card in lineup.Positions.Skip(type.Start + (line * type.Cards)).Take(type.Cards))
                    {
                        output.WriteLine(card == 0 ? "    empty" : $"    card {card}  {Describe(byId[card])}");
                    }
                }
            }
        }

        output.WriteLine($"Matches: {club.Matches.Count}");
        foreach (var match in club.Matches)
        {
            var started = match.Started;
            output.WriteLine(
                $"  match {match.Id}  mode {started.Mode} ({(started.Ranked ? "ranked" : "unranked")})  against "
                + $"{started.Opponent.Name} [{started.Opponent.Abbreviation}], opponent {started.Opponent.Place}, "
                + $"overall {started.Opponent.Overall}  {(started.Home ? "home" : "away")}  difficulty {started.Difficulty}  "
                + $"period {started.PeriodLength}");
            output.WriteLine($"    started {match.StartedAt:u}; {Ending(match)}");
        }

        if (club.Coins == club.LedgerSum)
        {
            return 0;
        }

        error.WriteLine($"The club's balance ({club.Coins}) differs from the ledger's sum ({club.LedgerSum}).");
        return 1;
    }

    private static string Ending(SavedMatch match)
    {
        if (match.State == MatchState.Started)
        {
            return "open: no result yet";
        }

        var state = $"{match.State.ToString().ToLowerInvariant()} {match.FinishedAt:u}";
        var outcome = match.Outcome switch
        {
            MatchOutcome.Win => "win",
            MatchOutcome.Loss => "loss",
            MatchOutcome.OvertimeLoss => "overtime loss",
            _ => "no outcome",
        };
        var score = match.Score is { } s
            ? $" {s.For}-{s.Against}{(s.Shootout ? " after a shootout" : s.Overtime ? " after overtime" : "")}"
            : "";
        return $"{state}: {outcome}{score}, {match.Reward} coins";
    }
}
