using Hut.Blaze;
using Hut.Data;

namespace Hut.Server;

/// <summary>
/// The fields of a lineup whose meaning is unknown (design 3.10): STGY, ABTY, AUCT, AUGH and AUTM.
/// Each is kept as the Blaze encoding of the one field, tag and value as received, and goes back
/// into the squad reply, which has the same tags (R-037 section 4).
/// </summary>
public static class LineupFields
{
    /// <summary>The bytes to keep for a field.</summary>
    public static byte[] Pack(TdfField field) => TdfEncoder.Encode(new TdfStruct([field])).ToArray();

    /// <summary>The fields kept with a lineup.</summary>
    /// <exception cref="InvalidOperationException">Kept bytes are not the one field they stand for.</exception>
    public static IReadOnlyList<TdfField> Kept(LineupValues values) => new (string Tag, byte[]? Value)[]
        {
            ("STGY", values.Strategies), ("ABTY", values.Abilities), ("AUCT", values.AudioCity),
            ("AUGH", values.GoalHorn), ("AUTM", values.AudioTeam),
        }
        .Where(kept => kept.Value is not null)
        .Select(kept => TdfDecoder.Decode(kept.Value).Fields is [var field] && field.Tag == kept.Tag
            ? field
            : throw new InvalidOperationException($"The kept value of {kept.Tag} is not that field."))
        .ToList();
}
