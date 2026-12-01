using System.Globalization;
using Hut.Extract.Archive;

namespace Hut.Extract.Catalog;

/// <summary>Finds which player portrait assets the archive holds, by name only (nothing is unpacked).</summary>
public static class PortraitScan
{
    /// <summary>R-009, R-029: a portrait is the asset <c>ui/textures/common/playerportraits/p&lt;picture number&gt;</c>.</summary>
    public const string Prefix = "ui/textures/common/playerportraits/p";

    /// <summary>The picture number of an asset name, or null when the name is not a portrait.</summary>
    public static int? PictureNumber(string assetName) =>
        assetName.StartsWith(Prefix, StringComparison.Ordinal)
        && assetName.Length > Prefix.Length
        && assetName.Length - Prefix.Length <= 9
        && assetName.AsSpan(Prefix.Length).IndexOfAnyExceptInRange('0', '9') < 0
        && int.TryParse(assetName.AsSpan(Prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? n
            : null;

    /// <summary>The picture numbers of every portrait asset in the archive index (both layers).</summary>
    public static HashSet<int> Find(ArchiveIndex index)
    {
        var found = new HashSet<int>();
        foreach (var result in index.ReadBundles())
        {
            if (result.Bundle is not { } bundle)
            {
                continue;
            }

            foreach (var asset in bundle.Assets)
            {
                if (asset.Kind != AssetKind.Chunk && PictureNumber(asset.Name) is { } number)
                {
                    found.Add(number);
                }
            }
        }

        return found;
    }
}
