using System.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace Hut.Blaze;

/// <summary>
/// Writes a tree of tagged values as a message body, by the byte forms of R-012 section
/// 2: the reverse of <see cref="TdfDecoder"/>. The fields of every message go out in
/// rising tag order, which the game's reader requires.
/// </summary>
public static class TdfEncoder
{
    private static readonly UTF8Encoding Utf8 = new(false, throwOnInvalidBytes: true);

    /// <exception cref="ArgumentException">The tree holds something that has no byte form.</exception>
    public static byte[] Encode(TdfStruct body)
    {
        var output = new ArrayBufferWriter<byte>();
        Fields(output, body, 0);
        return output.WrittenSpan.ToArray();
    }

    private static void Fields(ArrayBufferWriter<byte> output, TdfStruct message, int depth)
    {
        var previous = -1;
        foreach (var (packed, field) in message.Fields.Select(f => (Pack(f.Tag), f)).OrderBy(p => p.Item1))
        {
            if (packed == previous)
            {
                throw new ArgumentException($"The tag '{field.Tag}' occurs twice in one message.");
            }

            previous = packed;
            Field(output, packed, field, depth);
        }
    }

    private static void Field(ArrayBufferWriter<byte> output, int packed, TdfField field, int depth)
    {
        if (field.Value.WireType == TdfType.Time)
        {
            throw new ArgumentException($"'{field.Tag}': a time that is a field is written as an integer.");
        }

        output.Write([(byte)(packed >> 16), (byte)(packed >> 8), (byte)packed, (byte)field.Value.WireType]);
        Value(output, field.Value, depth);
    }

    // Four characters of six bits each: the character's code minus 32, short tags padded
    // with 0. A space is code 32, so it would read as padding.
    private static int Pack(string tag)
    {
        if (tag.Length is < 1 or > 4 || tag[0] == ' ' || tag[^1] == ' ' || tag.Any(c => c is < ' ' or > '_'))
        {
            throw new ArgumentException($"'{tag}' is not a tag: 1 to 4 characters from space to '_'.");
        }

        return tag.PadRight(4).Aggregate(0, (packed, c) => (packed << 6) | (c - 32));
    }

    private static void Value(ArrayBufferWriter<byte> output, TdfValue value, int depth)
    {
        if (depth >= TdfDecoder.MaxDepth && value is TdfStruct or TdfList or TdfMap or TdfChoice)
        {
            throw new ArgumentException($"Values nested more than {TdfDecoder.MaxDepth} deep.");
        }

        switch (value)
        {
            case TdfInteger integer:
                Number(output, integer.Value);
                break;
            case TdfTime time:
                Number(output, time.Value);
                break;
            case TdfText text:
                var characters = Utf8.GetBytes(text.Value);
                Number(output, characters.Length + 1);
                output.Write(characters);
                output.Write([(byte)0]);
                break;
            case TdfBlob blob:
                Number(output, blob.Value.Length);
                output.Write(blob.Value);
                break;
            case TdfFloat single:
                BinaryPrimitives.WriteSingleBigEndian(output.GetSpan(4), single.Value);
                output.Advance(4);
                break;
            case TdfObjectType type:
                Number(output, type.Component);
                Number(output, type.Type);
                break;
            case TdfObjectId id:
                Number(output, id.Component);
                Number(output, id.Type);
                Number(output, id.Id);
                break;
            case TdfStruct message:
                // The body itself has no end byte; a message inside another value does.
                Fields(output, message, depth + 1);
                output.Write([(byte)0]);
                break;
            case TdfList list:
                output.Write([Kind(list.ElementType)]);
                Number(output, list.Items.Count);
                foreach (var item in list.Items)
                {
                    Element(output, item, list.ElementType, depth + 1);
                }

                break;
            case TdfMap map:
                output.Write([Kind(map.KeyType), Kind(map.ValueType)]);
                Number(output, map.Entries.Count);
                foreach (var (key, entry) in map.Entries)
                {
                    Element(output, key, map.KeyType, depth + 1);
                    Element(output, entry, map.ValueType, depth + 1);
                }

                break;
            case TdfChoice { Index: null, Field: null }:
                output.Write([(byte)0x7F]);
                break;
            case TdfChoice { Index: { } index, Field: { } field } when index != 0x7F:
                output.Write([index]);
                Field(output, Pack(field.Tag), field, depth + 1);
                break;
            default:
                throw new ArgumentException($"No byte form for this {value.GetType().Name}.");
        }
    }

    private static void Element(ArrayBufferWriter<byte> output, TdfValue value, TdfType expected, int depth)
    {
        if (value.WireType != expected)
        {
            throw new ArgumentException($"A {value.WireType} where the list or map holds {expected}.");
        }

        Value(output, value, depth);
    }

    private static byte Kind(TdfType type) =>
        Enum.IsDefined(type) && type is not (TdfType.Generic or TdfType.Variable) ? (byte)type : throw new ArgumentException($"Wire type {(byte)type} has no byte form.");

    // The first byte holds "more follows", the sign and six bits; each further byte
    // "more follows" and seven bits, lowest first.
    private static void Number(ArrayBufferWriter<byte> output, long value)
    {
        // The smallest number is written as "minus zero".
        if (value == long.MinValue)
        {
            output.Write([(byte)0x40]);
            return;
        }

        var magnitude = (ulong)Math.Abs(value);
        var next = (byte)((value < 0 ? 0x40 : 0) | (int)(magnitude & 0x3F));
        for (magnitude >>= 6; magnitude != 0; magnitude >>= 7)
        {
            output.Write([(byte)(next | 0x80)]);
            next = (byte)(magnitude & 0x7F);
        }

        output.Write([next]);
    }
}
