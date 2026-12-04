using System.Globalization;
using Hut.Blaze;

namespace Hut.Server;

/// <summary>
/// The text a game group's attribute holds a message in (R-039 section 3): the message's values in
/// tag order, comma separated and without names, numbers in decimal, text in quotes, a message
/// inside as {...} and a list inside as [...] (T-131, R-042 section 1: with a second closing bracket the
/// game drops the list). The game's readers take a value of exactly
/// <see cref="PieceLength"/> characters to go on in the attribute of the same name with _0, then _1
/// and so on (T-129, from the binary).
/// </summary>
public static class AttributeText
{
    /// <summary>The characters of one attribute's piece of a long value.</summary>
    public const int PieceLength = 257;

    /// <summary>The message's values; the outer message has no brackets.</summary>
    public static string Write(TdfStruct message) =>
        string.Join(',', message.Fields.OrderBy(f => f.Tag, StringComparer.Ordinal).Select(f => Form(f.Value)));

    /// <summary>The attributes that hold a value: its name, and _0 and so on for what does not fit.</summary>
    public static IReadOnlyList<(string Name, string Value)> Pieces(string name, string value) =>
    [
        .. Enumerable.Range(0, Math.Max(1, (value.Length + PieceLength - 1) / PieceLength))
            .Select(at => (
                at == 0 ? name : string.Create(CultureInfo.InvariantCulture, $"{name}_{at - 1}"),
                value.Substring(at * PieceLength, Math.Min(PieceLength, value.Length - (at * PieceLength))))),
    ];

    private static string Form(TdfValue value) => value switch
    {
        TdfInteger number => number.Value.ToString(CultureInfo.InvariantCulture),
        TdfText text => Quoted(text.Value),
        TdfStruct message => "{" + Write(message) + "}",
        TdfList list => "[" + string.Join(',', list.Items.Select(Form)) + "]",
        _ => throw new ArgumentException($"The attribute form of a {value.WireType} value is unknown."),
    };

    // How a quote or anything but plain characters is written is unknown, and the readers strip a
    // value's start from "<" on.
    private static string Quoted(string text) => text.All(c => c is >= ' ' and <= '~' and not '"' and not '<')
        ? "\"" + text + "\""
        : throw new ArgumentException("The attribute form of this text is unknown.");
}
