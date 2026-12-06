using System.Text.Json;
using Hut.Core.Packs;

namespace Hut.Core.Config;

public sealed partial record HutConfig
{
    private static PackConfig ParsePacks(JsonElement? section)
    {
        var fallback = PackConfig.Default;
        var pool = section is { } s ? Section(s, "card_pool", "packs.card_pool") : null;
        var first = Number(pool, "first_team", fallback.FirstTeam, "packs.card_pool.first_team");
        var last = Number(pool, "last_team", fallback.LastTeam, "packs.card_pool.last_team");
        if (first > last)
        {
            throw new ConfigException("packs.card_pool.first_team must not be above packs.card_pool.last_team.");
        }

        var portrait = pool is { } p && p.TryGetProperty("require_portrait", out _)
            ? Flag(pool, "require_portrait", "packs.card_pool.require_portrait")
            : fallback.RequirePortrait;
        var bands = ParseBands(section, fallback.Bands);
        return new PackConfig(first, last, portrait, bands, ParseDefinitions(section, bands, fallback.Packs));
    }

    private static IReadOnlyList<RatingBand> ParseBands(JsonElement? section, IReadOnlyList<RatingBand> fallback)
    {
        const string Label = "packs.rating_bands";
        if (section is not { } s || !s.TryGetProperty("rating_bands", out var list))
        {
            return fallback;
        }

        var bands = new List<RatingBand>();
        foreach (var item in Require(list, JsonValueKind.Array, Label).EnumerateArray())
        {
            var band = Require(item, JsonValueKind.Object, $"each entry of {Label}");
            var name = Filled(band, "name", $"{Label}: name", 64);
            var from = Needed(band, "overall_min", $"{Label}.{name}.overall_min", 0, 99);
            var value = Needed(band, "quick_sell", $"{Label}.{name}.quick_sell", 0, PackConfig.LargestQuickSell);
            if (bands.Any(b => b.Name == name))
            {
                throw new ConfigException($"{Label}: '{name}' is named twice.");
            }

            if (bands.Count == 0 ? from != 0 : from <= bands[^1].OverallMin)
            {
                throw new ConfigException(
                    $"{Label}: the first band starts at overall_min 0 and each further one higher than the one before.");
            }

            bands.Add(new RatingBand(name, from, value));
        }

        return bands.Count > 0 ? bands : throw new ConfigException($"{Label} needs at least one band.");
    }

    private static IReadOnlyList<PackDefinition> ParseDefinitions(
        JsonElement? section, IReadOnlyList<RatingBand> bands, IReadOnlyList<PackDefinition> fallback)
    {
        const string Label = "packs.definitions";
        var packs = new List<PackDefinition>();
        if (section is not { } s || !s.TryGetProperty("definitions", out var list))
        {
            packs.AddRange(fallback);
        }
        else
        {
            foreach (var item in Require(list, JsonValueKind.Array, Label).EnumerateArray())
            {
                var pack = Require(item, JsonValueKind.Object, $"each entry of {Label}");
                var id = Needed(pack, "id", $"{Label}: id", 1, int.MaxValue);
                var where = $"{Label} {id}";
                if (packs.Any(d => d.Id == id))
                {
                    throw new ConfigException($"{where} is defined twice.");
                }

                // REQ-114: no section of points packs, and no price but coins.
                var part = Filled(pack, "section", $"{where}: section", 64) switch
                {
                    "essentials" => PackSection.Essentials,
                    "special" => PackSection.Special,
                    _ => throw new ConfigException($"{where}: section must be \"essentials\" or \"special\"."),
                };
                packs.Add(new PackDefinition(
                    id,
                    Filled(pack, "name", $"{where}: name", 64),
                    Filled(pack, "description", $"{where}: description", 256),
                    Filled(pack, "art", $"{where}: art", 64),
                    part,
                    Needed(pack, "price", $"{where}: price", 1, PackConfig.LargestPrice),
                    ParseGroups(pack, where)));
            }
        }

        if (packs.Count == 0)
        {
            throw new ConfigException($"{Label} needs at least one pack.");
        }

        foreach (var pack in packs)
        {
            var unknown = pack.Cards.SelectMany(g => g.Odds).FirstOrDefault(o => bands.All(b => b.Name != o.Band));
            if (unknown is not null)
            {
                throw new ConfigException($"{Label} {pack.Id}: '{unknown.Band}' is no band of packs.rating_bands.");
            }
        }

        return packs;
    }

    private static IReadOnlyList<PackCards> ParseGroups(JsonElement pack, string where)
    {
        if (!pack.TryGetProperty("cards", out var list))
        {
            throw new ConfigException($"{where}: cards is missing.");
        }

        var groups = new List<PackCards>();
        foreach (var item in Require(list, JsonValueKind.Array, $"{where}: cards").EnumerateArray())
        {
            var group = Require(item, JsonValueKind.Object, $"{where}: each entry of cards");
            var count = Needed(group, "count", $"{where}: cards.count", 1, PackConfig.MostCards);
            if (Section(group, "odds", $"{where}: cards.odds") is not { } entries)
            {
                throw new ConfigException($"{where}: cards.odds is missing.");
            }

            var odds = new List<BandOdds>();
            foreach (var entry in entries.EnumerateObject())
            {
                var weight = Needed(entries, entry.Name, $"{where}: odds.{entry.Name}", 0, PackConfig.LargestWeight);
                if (odds.Any(o => o.Band == entry.Name))
                {
                    throw new ConfigException($"{where}: odds names '{entry.Name}' twice.");
                }

                odds.Add(new BandOdds(entry.Name, weight));
            }

            groups.Add(odds.Any(o => o.Weight > 0)
                ? new PackCards(count, odds)
                : throw new ConfigException($"{where}: odds needs at least one weight above 0."));
        }

        var total = groups.Sum(g => g.Count);
        return total is > 0 and <= PackConfig.MostCards
            ? groups
            : throw new ConfigException($"{where} must hold 1 to {PackConfig.MostCards} cards.");
    }

    // A whole number that must be given.
    private static int Needed(JsonElement section, string key, string label, int least, int most) =>
        section.TryGetProperty(key, out _)
            ? Bounded(section, key, 0, label, least, most)
            : throw new ConfigException($"{label} is missing.");

    // A text that must be given and not be empty.
    private static string Filled(JsonElement section, string key, string label, int longest)
    {
        var text = Text(section, key, "", label);
        return !string.IsNullOrWhiteSpace(text) && text.Length <= longest
            ? text
            : throw new ConfigException($"{label} must hold 1 to {longest} characters.");
    }
}
