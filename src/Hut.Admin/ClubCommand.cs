using System.Globalization;
using Hut.Core.Champions;
using Hut.Core.Lineups;
using Hut.Core.Matches;
using Hut.Core.Milestones;
using Hut.Core.Packs;
using Hut.Core.Rivals;
using Hut.Data;

namespace Hut.Admin;

/// <summary>
/// hut-admin club: prints the saved club (T-093). With the catalog the cards show their
/// players; the names appear on the console only and are never written anywhere.
/// </summary>
public static class ClubCommand
{
    private const int RecentResults = 10;

    private static readonly string[] Positions = ["C", "LW", "RW", "LD", "RD", "G"];

    public static int Run(
        ClubPreview? preview,
        CatalogReader? catalog,
        LadderConfig rules,
        ChampionsConfig champions,
        MilestoneConfig milestones,
        PackConfig packs,
        TextWriter output,
        TextWriter error)
    {
        var club = preview?.Club;
        if (club is null)
        {
            output.WriteLine("No club is saved.");
            return 0;
        }

        var unopened = club.UnopenedPacks;
        var numbers = club.Cards.Select(c => c.CatalogId).Concat(unopened.SelectMany(p => p.Cards).Select(c => c.CatalogId));
        var players = catalog?.Players(numbers).ToDictionary(p => p.GameId) ?? [];
        string Player(int number) =>
            players.TryGetValue(number, out var p)
                ? $"catalog {number}  {p.LastName}, {p.FirstName}  {Positions[p.Position]}  overall {p.Overall?.ToString() ?? "?"}"
                : $"catalog {number}";
        string Describe(SavedCard card) => Player(card.CatalogId);

        if (preview!.NeedsMigration)
        {
            output.WriteLine(
                "club.db is of an earlier schema: shown as the server will move it at its next start; the file is unchanged.");
        }

        output.WriteLine($"Club: {club.Name} [{club.Abbreviation}]");
        output.WriteLine($"Created: {club.CreatedAt:u}");
        output.WriteLine($"Coins: {club.Coins} (ledger sum {club.LedgerSum})");
        output.WriteLine($"Cards: {club.Cards.Count} ({club.Inbox.Count} in the inbox)");
        foreach (var card in club.Cards)
        {
            var pile = card.Pile == CardPile.Inbox ? "  inbox" : "";
            output.WriteLine($"  card {card.Id}  {card.Source}{pile}  {Describe(card)}");
        }

        output.WriteLine($"Unopened packs: {unopened.Count}");
        foreach (var pack in unopened)
        {
            output.WriteLine($"  ticket {pack.Ticket}  pack {pack.Definition}  bought {pack.BoughtAt:u}");
            foreach (var card in pack.Cards)
            {
                output.WriteLine($"    card {card.Id}  {Player(card.CatalogId)}");
            }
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

        Standings(club.Rivals, rules, output);
        Champions(club, champions, output);
        Milestones(milestones, packs, club.Milestones, output);

        if (club.Coins == club.LedgerSum)
        {
            return 0;
        }

        error.WriteLine($"The club's balance ({club.Coins}) differs from the ledger's sum ({club.LedgerSum}).");
        return 1;
    }

    // Every milestone of the settings with its saved count (T-170, REQ-026).
    private static void Milestones(
        MilestoneConfig config, PackConfig packs, IReadOnlyList<SavedMilestone> saved, TextWriter output)
    {
        var views = MilestoneView.All(config, saved);
        if (views.Count == 0)
        {
            output.WriteLine("Milestones: none in the settings");
            return;
        }

        var byId = views.ToDictionary(v => v.Milestone.Id);
        output.WriteLine(
            $"Milestones: {views.Count(v => v.State == MilestoneState.Collected)} collected, "
            + $"{views.Count(v => v.State == MilestoneState.Complete)} waiting to be collected, of {views.Count}");
        foreach (var group in config.Groups)
        {
            output.WriteLine($"  {group.Name}");
            foreach (var view in group.Milestones.Select(m => byId[m.Id]))
            {
                var state = view.State switch
                {
                    MilestoneState.Collected => "collected",
                    MilestoneState.Complete => "complete, waiting to be collected",
                    _ => "in progress",
                };
                output.WriteLine(
                    $"    {view.Milestone.Id}  {view.Milestone.Description}: {view.Shown} of {view.Milestone.Goal}, "
                    + $"{state}  (reward {MilestoneView.RewardText(view.Milestone, packs)})");
            }
        }
    }

    // The Rivals ladder (T-152, ADR-0006).
    private static void Standings(SavedLadder ladder, LadderConfig rules, TextWriter output)
    {
        var state = ladder.State;
        var left = Math.Max(rules.PeriodMatches - state.MatchesPlayed, 1);
        output.WriteLine($"Rivals: Division {state.Division}, {state.Points} points, win streak {state.Streak}");
        output.WriteLine(
            $"  period {state.Period}: {state.MatchesPlayed} of {rules.PeriodMatches} matches played, {left} left; "
            + Record(state.Wins, state.Losses, state.OvertimeLosses));
        var moves = new List<string>();
        if (state.Division > LadderState.HighestDivision)
        {
            moves.Add($"{rules.PromotionPoints} points or more promote");
        }

        if (state.Division < LadderState.LowestDivision)
        {
            moves.Add($"{rules.RelegationPoints} or fewer relegate");
        }

        output.WriteLine($"  at the end of the period: {string.Join(", ", moves)}");
        var bonus = rules.OpponentBonus(state.Division, state.Streak).ToString("0.0#", CultureInfo.InvariantCulture);
        output.WriteLine($"  next opponent's strength bonus: +{bonus}");
        output.WriteLine($"  ended periods: {ladder.Periods.Count}");
        foreach (var period in ladder.Periods)
        {
            var close = period.Close;
            var moved = close.Movement switch
            {
                Movement.Promoted => $"promoted to Division {close.NewDivision}",
                Movement.Relegated => $"relegated to Division {close.NewDivision}",
                _ => "stayed",
            };
            var packs = close.Reward.Packs.Count == 0 ? "" : $", packs {string.Join(", ", close.Reward.Packs)}";
            output.WriteLine(
                $"    period {close.Period}: Division {close.Division}, {close.Points} points, "
                + $"{Record(close.Wins, close.Losses, close.OvertimeLosses)}; {moved}; "
                + $"reward {close.Reward.Coins} coins{packs}; ended {period.ClosedAt:u}");
        }

        var recent = ladder.Matches.Reverse().Take(RecentResults).ToList();
        output.WriteLine($"  recent results, newest first: {recent.Count} of {ladder.Matches.Count}");
        foreach (var match in recent)
        {
            var result = match.Result switch
            {
                LadderResult.Win => "win",
                LadderResult.RegulationLoss => "loss",
                LadderResult.OvertimeLoss => "overtime loss",
                _ => "abandoned (a loss)",
            };
            output.WriteLine($"    match {match.MatchId}  period {match.Period}  {result}, {match.Points} points  {match.At:u}");
        }
    }

    // The local Champions runs (T-179, ADR-0012), as stored: the server counts, pays and opens.
    private static void Champions(SavedClub club, ChampionsConfig rules, TextWriter output)
    {
        var runs = club.ChampionsRuns;
        if (runs.LastOrDefault() is { EndedBy: null } open)
        {
            var run = open.Run;
            output.WriteLine(
                $"Champions: run {run.Number} open, {run.Wins} won, {run.Losses} lost, "
                + $"{run.Length - run.Played} of {run.Length} matches to play; opened {open.OpenedAt:u}");
            foreach (var (match, result) in open.Matches)
            {
                var text = result switch
                {
                    null => "not counted yet",
                    "win" => "win",
                    "abandoned" => "abandoned (a loss)",
                    // An overtime loss is a loss of the run like any other.
                    _ => "loss",
                };
                output.WriteLine($"    match {match}  {text}");
            }
        }
        else
        {
            var last = runs.Count == 0 ? 0 : runs.Max(r => r.EndedBy ?? 0);
            var used = runs.SelectMany(r => r.Matches).Select(m => m.MatchId).ToHashSet();
            var wins = club.Matches.Count(m =>
                m.State == MatchState.Finished && m.Outcome == MatchOutcome.Win && m.Id > last
                && rules.QualifyModes.Contains(m.Started.Mode) && !used.Contains(m.Id));
            output.WriteLine($"Champions: no run open, {wins} of {rules.QualifyWins} qualifying wins");
        }

        var ended = runs.Where(r => r.EndedBy is not null).ToList();
        output.WriteLine($"  ended runs: {ended.Count}");
        foreach (var saved in ended)
        {
            var run = saved.Run;
            var reward = run.Reward!;
            var packs = reward.Packs.Count == 0 ? "" : $", packs {string.Join(", ", reward.Packs)}";
            output.WriteLine(
                $"    run {run.Number}: {run.Wins} won, {run.Losses} lost; reward {reward.Coins} coins{packs}; "
                + $"ended {saved.ClosedAt:u}");
        }
    }

    private static string Record(int wins, int losses, int overtimeLosses) =>
        $"{wins} won, {losses} lost, {overtimeLosses} lost in overtime";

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
