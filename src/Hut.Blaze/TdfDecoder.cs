using System.Buffers.Binary;
using System.Text;

namespace Hut.Blaze;

/// <summary>A message body that cannot be read, and the offset where reading stopped.</summary>
public sealed class TdfException(int position, string problem)
    : Exception($"TDF at byte {position}: {problem}")
{
    public int Position { get; } = position;
}

/// <summary>
/// Reads a message body into a tree of tagged values, by the byte forms of R-012
/// section 2. It knows no message layouts, so it keeps every field as received. Where
/// the game's own reader would skip something, this one keeps it; where the form is not
/// known, it refuses.
/// </summary>
public static class TdfDecoder
{
    /// <summary>The nesting the game's skipping routine allows (R-012).</summary>
    public const int MaxDepth = 50;

    private static readonly UTF8Encoding Utf8 = new(false, throwOnInvalidBytes: true);

    /// <exception cref="TdfException">The only exception for bad input.</exception>
    public static TdfStruct Decode(ReadOnlySpan<byte> body)
    {
        var reader = new Reader(body);
        var fields = new List<TdfField>();
        while (!reader.AtEnd)
        {
            fields.Add(reader.Field(0));
        }

        return new TdfStruct(fields);
    }

    private ref struct Reader(ReadOnlySpan<byte> bytes)
    {
        private readonly ReadOnlySpan<byte> _bytes = bytes;
        private int _position;

        public readonly bool AtEnd => _position == _bytes.Length;

        public TdfField Field(int depth)
        {
            var start = _position;
            var header = Take(4);
            if (header[0] == 0)
            {
                throw new TdfException(start, "a zero byte where a field starts");
            }

            // Four characters of six bits each; 0 pads a short tag.
            var packed = (header[0] << 16) | (header[1] << 8) | header[2];
            Span<char> tag = stackalloc char[4];
            for (var i = 0; i < 4; i++)
            {
                tag[i] = (char)(((packed >> (18 - (6 * i))) & 63) + 32);
            }

            var type = Kind(header[3], start + 3, inField: true);
            var name = new string(tag).TrimEnd(' ');
            return new TdfField(name, Value(type, depth, name));
        }

        // The tag is that of the field the value belongs to; null for an element of a
        // list or map. A generic value is written differently in the two places; a
        // variable value is only known as a field.
        private TdfValue Value(TdfType type, int depth, string? tag = null)
        {
            var start = _position;
            if (depth >= MaxDepth
                && type is TdfType.Message or TdfType.List or TdfType.Map or TdfType.Choice or TdfType.Generic
                    or TdfType.Variable)
            {
                throw new TdfException(start, $"values nested more than {MaxDepth} deep");
            }

            switch (type)
            {
                case TdfType.Integer:
                    return new TdfInteger(Number());
                case TdfType.Time:
                    return new TdfTime(Number());
                case TdfType.Text:
                    var text = Take(Length(1));
                    if (text[^1] != 0)
                    {
                        throw new TdfException(start, "text that does not end in a zero byte");
                    }

                    try
                    {
                        return new TdfText(Utf8.GetString(text[..^1]));
                    }
                    catch (DecoderFallbackException)
                    {
                        throw new TdfException(start, "text that is not UTF-8");
                    }

                case TdfType.Blob:
                    return new TdfBlob(Take(Length(0)).ToArray());
                case TdfType.Float:
                    return new TdfFloat(BinaryPrimitives.ReadSingleBigEndian(Take(4)));
                case TdfType.ObjectType:
                    return new TdfObjectType(Short(), Short());
                case TdfType.ObjectId:
                    return new TdfObjectId(Short(), Short(), Number());
                case TdfType.Message:
                    var fields = new List<TdfField>();
                    while (Peek() != 0)
                    {
                        fields.Add(Field(depth + 1));
                    }

                    _position++;
                    return new TdfStruct(fields);
                case TdfType.List:
                    var element = Kind(Take(1)[0], _position - 1, inField: false);
                    var items = new List<TdfValue>();
                    for (var left = Length(0); left > 0; left--)
                    {
                        items.Add(Value(element, depth + 1));
                    }

                    return new TdfList(element, items);
                case TdfType.Map:
                    var keyType = Kind(Take(1)[0], _position - 1, inField: false);
                    var valueType = Kind(Take(1)[0], _position - 1, inField: false);
                    var entries = new List<(TdfValue, TdfValue)>();
                    for (var left = Length(0); left > 0; left--)
                    {
                        entries.Add((Value(keyType, depth + 1), Value(valueType, depth + 1)));
                    }

                    return new TdfMap(keyType, valueType, entries);
                case TdfType.Generic:
                    var (generic, held) = Typed(depth, tag, "generic");
                    return new TdfGeneric(generic, held);
                case TdfType.Variable: // Kind lets it through only in a field header.
                    var (variable, inside) = Typed(depth, tag, "variable");
                    return new TdfVariable(variable, inside);
                default: // Choice: Kind lets nothing else through.
                    var index = Take(1)[0];
                    return index == 0x7F
                        ? new TdfChoice(null, null)
                        : new TdfChoice(index, Field(depth + 1));
            }
        }

        // docs/protocol.md "TDF encoding": a present byte; if 1, the type id, the value
        // and a zero byte. The value of a field has a field header with the same tag; a
        // generic element of a list or map has none, and only the type id says its form.
        private (uint? TypeId, TdfValue? Value) Typed(int depth, string? tag, string kind)
        {
            var start = _position;
            var present = Take(1)[0];
            if (present == 0)
            {
                return (null, null);
            }

            if (present != 1)
            {
                throw new TdfException(start, $"a {kind} value marked {present}, not 0 or 1");
            }

            start = _position;
            var number = Number();
            if (number is <= 0 or > uint.MaxValue)
            {
                throw new TdfException(start, $"{number} is not a type id");
            }

            var typeId = (uint)number;
            TdfValue value;
            if (tag is null)
            {
                var type = TypeOf(typeId) ?? throw new TdfException(
                    start, $"a {kind} value of the unknown type id 0x{typeId:X8}");
                value = Value(type, depth + 1);
            }
            else
            {
                start = _position;
                var field = Field(depth + 1);
                value = field.Tag == tag
                    ? field.Value
                    : throw new TdfException(start, $"a {kind} value under another tag than its field's");
            }

            return Take(1)[0] == 0
                ? (typeId, value)
                : throw new TdfException(_position - 1, $"a {kind} value without its zero byte");
        }

        // The wire type of the types whose ids are known (docs/protocol.md). A built-in
        // type's id is its kind number; a named type's is the FNV-1 hash of its full
        // name. Add a named type only with evidence for its id and form.
        private static TdfType? TypeOf(uint typeId) => typeId switch
        {
            6 => TdfType.Text,
            9 => TdfType.Blob,
            12 => TdfType.ObjectType,
            13 => TdfType.ObjectId,
            14 => TdfType.Time,
            >= 15 and <= 23 => TdfType.Integer, // bool and the whole numbers
            0xB219C5C1 => TdfType.Integer, // Blaze::PresenceMode, an enumeration
            0x51FDDF0D => TdfType.List, // list<Blaze::ClientPlatformType>
            _ => null,
        };

        private static TdfType Kind(byte value, int position, bool inField)
        {
            var type = (TdfType)value;
            return Enum.IsDefined(type) && !(inField ? type == TdfType.Time : type == TdfType.Variable)
                ? type
                : throw new TdfException(position, $"wire type {value} is not known here");
        }

        // The first byte holds "more follows", the sign and six bits; each further byte
        // "more follows" and seven bits, lowest first.
        private long Number()
        {
            var start = _position;
            var next = Take(1)[0];
            var negative = (next & 0x40) != 0;
            var magnitude = (ulong)(next & 0x3F);
            for (var shift = 6; (next & 0x80) != 0; shift += 7)
            {
                next = Take(1)[0];
                var bits = (ulong)(next & 0x7F);
                if (shift > 62 || (bits << shift) >> shift != bits)
                {
                    throw new TdfException(start, "a number larger than 64 bits");
                }

                magnitude |= bits << shift;
            }

            const ulong Smallest = 1UL << 63;
            if (negative)
            {
                // "Minus zero" is how the smallest number is written.
                return magnitude == 0 || magnitude == Smallest ? long.MinValue
                    : magnitude < Smallest ? -(long)magnitude
                    : throw new TdfException(start, "a number below the smallest 64-bit one");
            }

            return magnitude < Smallest
                ? (long)magnitude
                : throw new TdfException(start, "a number above the largest 64-bit one");
        }

        // A length or count. Every byte or element takes at least one byte of input.
        private int Length(int least)
        {
            var start = _position;
            var length = Number();
            return length >= least && length <= _bytes.Length - _position
                ? (int)length
                : throw new TdfException(start, $"a length or count of {length} that does not fit");
        }

        private ushort Short()
        {
            var start = _position;
            var number = Number();
            return number is >= 0 and <= ushort.MaxValue
                ? (ushort)number
                : throw new TdfException(start, $"{number} where at most 65,535 fits");
        }

        private readonly byte Peek() =>
            _position < _bytes.Length ? _bytes[_position] : throw new TdfException(_position, "the input ends early");

        private ReadOnlySpan<byte> Take(int count)
        {
            if (count > _bytes.Length - _position)
            {
                throw new TdfException(_position, "the input ends early");
            }

            var taken = _bytes.Slice(_position, count);
            _position += count;
            return taken;
        }
    }
}
