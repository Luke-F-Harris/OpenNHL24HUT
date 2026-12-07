using Hut.Blaze;
using Hut.Core.Lineups;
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

    /// <summary>
    /// The fields kept with a lineup. A lineup that never saved strategy values (STGY) gets
    /// <paramref name="defaultStrategies"/>, our own set (T-134, R-041 section 4): the Strategies
    /// screen cannot be left with the game's own all-zero start. Kept values are sent as received,
    /// but for the faceoff spots of a special team line that are all 0
    /// (<see cref="LineupShape.WithFaceoffSpots"/>, T-138); what is stored does not change.
    /// </summary>
    /// <exception cref="InvalidOperationException">Kept bytes are not the one field they stand for.</exception>
    public static IReadOnlyList<TdfField> Kept(LineupValues values, IReadOnlyList<long> defaultStrategies) =>
        new (string Tag, byte[]? Value)[]
        {
            ("STGY", values.Strategies ?? Pack(Strategies(defaultStrategies))), ("ABTY", values.Abilities),
            ("AUCT", values.AudioCity), ("AUGH", values.GoalHorn), ("AUTM", values.AudioTeam),
        }
        .Where(kept => kept.Value is not null)
        .Select(kept => TdfDecoder.Decode(kept.Value).Fields is [var field] && field.Tag == kept.Tag
            ? (kept.Tag == "STGY" ? Repaired(field) : field)
            : throw new InvalidOperationException($"The kept value of {kept.Tag} is not that field."))
        .ToList();

    private static TdfField Repaired(TdfField field) =>
        field.Value is TdfList list && list.Items.All(item => item is TdfInteger)
            ? Strategies(LineupShape.WithFaceoffSpots(list.Items.Select(item => ((TdfInteger)item).Value).ToList()))
            : field;

    private static TdfField Strategies(IReadOnlyList<long> values) => new(
        "STGY", new TdfList(TdfType.Integer, values.Select(v => (TdfValue)new TdfInteger(v)).ToList()));
}
