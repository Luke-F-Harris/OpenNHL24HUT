using System.Globalization;
using System.Text;

namespace Hut.Blaze;

/// <summary>
/// A tree of tagged values as text for people (REQ-121): one value per line, with its
/// tag and kind. Captured text is data, so characters that could break a line or steer
/// a terminal are escaped.
/// </summary>
public static class TdfPrinter
{
    public static string Print(TdfStruct body)
    {
        var lines = new List<string>();
        foreach (var field in body.Fields)
        {
            Add(lines, 0, Escape(field.Tag), field.Value);
        }

        return lines.Count == 0 ? "(no fields)" : string.Join('\n', lines);
    }

    private static void Add(List<string> lines, int depth, string label, TdfValue value)
    {
        void Line(string text) => lines.Add($"{new string(' ', depth * 2)}{label} {text}");

        switch (value)
        {
            case TdfInteger integer:
                Line(Invariant($"integer {integer.Value}"));
                break;
            case TdfTime time:
                Line(Invariant($"time {time.Value}"));
                break;
            case TdfText text:
                Line($"text \"{Escape(text.Value)}\"");
                break;
            case TdfBlob blob:
                Line($"blob, {blob.Value.Length} bytes: {Convert.ToHexString(blob.Value)}");
                break;
            case TdfFloat single:
                Line(Invariant($"float {single.Value}"));
                break;
            case TdfObjectType type:
                Line($"object type {type.Component}/{type.Type}");
                break;
            case TdfObjectId id:
                Line(Invariant($"object id {id.Component}/{id.Type}/{id.Id}"));
                break;
            case TdfStruct message:
                Line("message");
                foreach (var field in message.Fields)
                {
                    Add(lines, depth + 1, Escape(field.Tag), field.Value);
                }

                break;
            case TdfList list:
                Line($"list of {list.ElementType}, {list.Items.Count}");
                for (var i = 0; i < list.Items.Count; i++)
                {
                    Add(lines, depth + 1, $"[{i}]", list.Items[i]);
                }

                break;
            case TdfMap map:
                Line($"map of {map.KeyType} to {map.ValueType}, {map.Entries.Count}");
                for (var i = 0; i < map.Entries.Count; i++)
                {
                    Add(lines, depth + 1, $"[{i}] key", map.Entries[i].Key);
                    Add(lines, depth + 1, $"[{i}] value", map.Entries[i].Value);
                }

                break;
            case TdfChoice { Index: { } index, Field: { } field }:
                Line($"choice {index}");
                Add(lines, depth + 1, Escape(field.Tag), field.Value);
                break;
            case TdfChoice:
                Line("choice, none set");
                break;
            case TdfGeneric { TypeId: { } typeId, Value: { } inner }:
                Line(Invariant($"generic, type id 0x{typeId:X8}"));
                Add(lines, depth + 1, "value", inner);
                break;
            case TdfGeneric:
                Line("generic, not set");
                break;
            case TdfVariable { TypeId: { } typeId, Value: { } inner }:
                Line(Invariant($"variable, type id 0x{typeId:X8}"));
                Add(lines, depth + 1, "value", inner);
                break;
            case TdfVariable:
                Line("variable, not set");
                break;
        }
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static string Escape(string text)
    {
        var shown = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c is '"' or '\\')
            {
                shown.Append('\\').Append(c);
            }
            else if (char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format
                or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
            {
                shown.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            }
            else
            {
                shown.Append(c);
            }
        }

        return shown.ToString();
    }
}
