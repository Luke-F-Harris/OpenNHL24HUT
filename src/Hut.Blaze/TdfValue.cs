namespace Hut.Blaze;

/// <summary>
/// The kind byte of a value on the wire (R-012 section 2; the variable value, R-040 section 3).
/// </summary>
public enum TdfType : byte
{
    /// <summary>Also booleans, enumerations, bit sets, and times that are a field.</summary>
    Integer = 0,
    Text = 1,
    Blob = 2,
    Message = 3,
    List = 4,
    Map = 5,
    Choice = 6,

    /// <summary>
    /// A value that says its own type, seen only as a field (R-040 section 3). Read only:
    /// <see cref="TdfEncoder"/> refuses it.
    /// </summary>
    Variable = 7,
    ObjectType = 8,
    ObjectId = 9,
    Float = 10,

    /// <summary>A time inside a list or map; never in a field header.</summary>
    Time = 11,

    /// <summary>A value that says its own type. Read only: <see cref="TdfEncoder"/> refuses it.</summary>
    Generic = 12,
}

/// <summary>One value of a TDF message, without any meaning attached to it.</summary>
public abstract record TdfValue(TdfType WireType);

/// <summary>A tag of one to four characters and its value.</summary>
public sealed record TdfField(string Tag, TdfValue Value);

/// <param name="Value">An unsigned 64-bit value from 2^63 up appears as a negative number.</param>
public sealed record TdfInteger(long Value) : TdfValue(TdfType.Integer);

public sealed record TdfText(string Value) : TdfValue(TdfType.Text);

public sealed record TdfBlob(byte[] Value) : TdfValue(TdfType.Blob);

/// <summary>A message: the whole body, or one inside another value.</summary>
public sealed record TdfStruct(IReadOnlyList<TdfField> Fields) : TdfValue(TdfType.Message);

public sealed record TdfList(TdfType ElementType, IReadOnlyList<TdfValue> Items) : TdfValue(TdfType.List);

public sealed record TdfMap(
    TdfType KeyType,
    TdfType ValueType,
    IReadOnlyList<(TdfValue Key, TdfValue Value)> Entries) : TdfValue(TdfType.Map);

/// <param name="Index">Which of the choice's fields is set, from 0; null if none is.</param>
/// <param name="Field">That field, or null if none is set.</param>
public sealed record TdfChoice(byte? Index, TdfField? Field) : TdfValue(TdfType.Choice);

public sealed record TdfObjectType(ushort Component, ushort Type) : TdfValue(TdfType.ObjectType);

public sealed record TdfObjectId(ushort Component, ushort Type, long Id) : TdfValue(TdfType.ObjectId);

public sealed record TdfFloat(float Value) : TdfValue(TdfType.Float);

public sealed record TdfTime(long Value) : TdfValue(TdfType.Time);

/// <param name="TypeId">The game's number for the type of the value; null if no value is set.</param>
/// <param name="Value">The value, or null if none is set.</param>
public sealed record TdfGeneric(uint? TypeId, TdfValue? Value) : TdfValue(TdfType.Generic);

/// <param name="TypeId">The game's number for the type of the value; null if no value is set.</param>
/// <param name="Value">The value, or null if none is set.</param>
public sealed record TdfVariable(uint? TypeId, TdfValue? Value) : TdfValue(TdfType.Variable);
