using Hut.Core.Milestones;
using Hut.Data;

namespace Hut.Admin;

/// <summary>
/// hut-admin backup, restore and reset (T-105, REQ-102). They work on the database directly,
/// so only with the server stopped; <see cref="ClubMaintenance"/> sees to that.
/// </summary>
public static class ClubMaintenanceCommands
{
    private const string Confirmation = "reset";

    public static int Backup(ClubMaintenance club, TextWriter output)
    {
        var copy = club.Backup();
        output.WriteLine($"Backup: {copy}");
        output.WriteLine(Describe(club.Current()));
        return 0;
    }

    public static int Restore(ClubMaintenance club, string backupFile, TextWriter output)
    {
        var result = club.Restore(backupFile);
        output.WriteLine($"Restored: {Path.GetFullPath(backupFile)}");
        output.WriteLine(result.KeptPath is null
            ? "There was no club database before."
            : $"The database it replaced: {result.KeptPath}");
        output.WriteLine(Describe(result.Club));
        return 0;
    }

    /// <returns>0 when there is no club afterwards, 1 when it was not confirmed.</returns>
    public static int Reset(ClubMaintenance club, TextReader input, TextWriter output)
    {
        string current;
        try
        {
            var saved = club.Current();
            if (saved is null)
            {
                output.WriteLine("No club is saved; nothing to reset.");
                return 0;
            }

            current = Describe(saved);
        }
        catch (ClubStoreException e)
        {
            current = e.Message;
        }

        output.WriteLine(current);
        output.WriteLine("Reset removes this club. A copy is kept in the backups folder first.");
        if (!Confirmed(input, output))
        {
            return 1;
        }

        var kept = club.Reset();
        output.WriteLine($"Backup: {kept}");
        output.WriteLine("No club is saved now.");
        return 0;
    }

    /// <returns>0 when no milestone progress is saved afterwards, 1 when it was not confirmed.</returns>
    public static int ResetMilestones(ClubMaintenance club, TextReader input, TextWriter output)
    {
        var saved = club.Current();
        if (saved is null || saved.Milestones.Count == 0)
        {
            output.WriteLine("No milestone progress is saved; nothing to reset.");
            return 0;
        }

        var collected = saved.Milestones.Count(m => m.State == MilestoneState.Collected);
        output.WriteLine(Describe(saved));
        output.WriteLine(
            $"Reset clears the progress of {saved.Milestones.Count} milestones ({collected} collected). "
            + "Coins and packs already paid stay, and a collected milestone can be earned again. "
            + "A copy of the club is kept in the backups folder first.");
        if (!Confirmed(input, output))
        {
            return 1;
        }

        output.WriteLine($"Backup: {club.ResetMilestones()}");
        output.WriteLine("No milestone progress is saved now.");
        return 0;
    }

    private static bool Confirmed(TextReader input, TextWriter output)
    {
        output.Write($"Type {Confirmation} to confirm: ");
        output.Flush();
        var typed = input.ReadLine();
        output.WriteLine();
        // Windows PowerShell 5.1 puts a byte order mark before text it pipes into a program.
        if (typed?.Trim().TrimStart('\uFEFF').Trim() == Confirmation)
        {
            return true;
        }

        output.WriteLine("Reset cancelled; nothing was changed.");
        return false;
    }

    private static string Describe(SavedClub? club) => club is null
        ? "No club is saved."
        : $"Club: {club.Name} [{club.Abbreviation}], {club.Coins} coins, {club.Cards.Count} cards";
}
