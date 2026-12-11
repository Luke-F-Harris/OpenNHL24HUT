using System.Text.Json;
using Hut.Core.Packs;
using Hut.Core.Starter;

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
        var types = ParseCardTypes(section, fallback.CardTypes);
        return new PackConfig(first, last, portrait, bands, ParseDefinitions(section, bands, types, fallback.Packs))
        {
            CardTypes = types,
        };
    }

    private static IReadOnlyList<CardType> ParseCardTypes(JsonElement? section, IReadOnlyList<CardType> fallback)
    {
        const string Label = "packs.card_types";
        if (section is not { } s || !s.TryGetProperty("card_types", out var list))
        {
            return fallback;
        }

        var types = new List<CardType>();
        foreach (var item in Require(list, JsonValueKind.Array, Label).EnumerateArray())
        {
            var type = Require(item, JsonValueKind.Object, $"each entry of {Label}");
            var id = Needed(type, "id", $"{Label}: id", 0, byte.MaxValue);
            var where = $"{Label} {id}";
            var name = Filled(type, "name", $"{where}: name", CardType.LongestName);
            var least = Needed(type, "overall_min", $"{where}: overall_min", 0, StarterSquad.HighestRating);
            var most = Needed(type, "overall_max", $"{where}: overall_max", 0, StarterSquad.HighestRating);
            if (types.Any(t => t.Id == id))
            {
                throw new ConfigException($"{where} is defined twice.");
            }

            if (least > most)
            {
                throw new ConfigException($"{where}: overall_min must not be above overall_max.");
            }

            types.Add(new CardType(id, name, least, most));
        }

        return types.Any(t => t.Id == CardType.Base)
            ? types
            : throw new ConfigException($"{Label} needs the type 0, the ordinary card.");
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
        JsonElement? section,
        IReadOnlyList<RatingBand> bands,
        IReadOnlyList<CardType> types,
        IReadOnlyList<PackDefinition> fallback)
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
                // A reward pack (T-162) is never sold, so its price is 0.
                var rewardOnly = pack.TryGetProperty("reward_only", out _) && Flag(pack, "reward_only", $"{where}: reward_only");
                var groups = ParseGroups(pack, where);
                ChoiceRules? choice = null;
                if (Section(pack, "choice", $"{where}: choice") is { } rules)
                {
                    var cards = groups.Sum(g => g.Count);
                    choice = new ChoiceRules(Needed(rules, "picks", $"{where}: choice.picks", 1, cards - 1));
                }

                packs.Add(new PackDefinition(
                    id,
                    Filled(pack, "name", $"{where}: name", 64),
                    Filled(pack, "description", $"{where}: description", 256),
                    Filled(pack, "art", $"{where}: art", 64),
                    part,
                    rewardOnly ? 0 : Needed(pack, "price", $"{where}: price", 1, PackConfig.LargestPrice),
                    groups,
                    choice,
                    rewardOnly));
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

        foreach (var pack in packs)
        {
            var unknown = pack.Cards.FirstOrDefault(g => g.TypeId is { } id && types.All(t => t.Id != id));
            if (unknown is not null)
            {
                throw new ConfigException(
                    $"{Label} {pack.Id}: card type {unknown.TypeId} is no type of packs.card_types.");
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
            int? Optional(string key, int most) =>
                group.TryGetProperty(key, out _) ? Needed(group, key, $"{where}: cards.{key}", 0, most) : null;
            var typeId = Optional("type", byte.MaxValue);
            var from = Optional("overall_min", StarterSquad.HighestRating);
            var to = Optional("overall_max", StarterSquad.HighestRating);
            if (from > to)
            {
                throw new ConfigException($"{where}: cards.overall_min must not be above cards.overall_max.");
            }

            var ranged = typeId is not null || from is not null || to is not null;
            var odds = new List<BandOdds>();
            if (Section(group, "odds", $"{where}: cards.odds") is { } entries)
            {
                foreach (var entry in entries.EnumerateObject())
                {
                    var weight = Needed(entries, entry.Name, $"{where}: odds.{entry.Name}", 0, PackConfig.LargestWeight);
                    if (odds.Any(o => o.Band == entry.Name))
                    {
                        throw new ConfigException($"{where}: odds names '{entry.Name}' twice.");
                    }

                    odds.Add(new BandOdds(entry.Name, weight));
                }
            }
            else if (!ranged)
            {
                throw new ConfigException($"{where}: cards.odds is missing.");
            }

            // Odds may be left out only by a group that names a type or a rating range.
            if (odds.Count > 0 || !ranged)
            {
                if (!odds.Any(o => o.Weight > 0))
                {
                    throw new ConfigException($"{where}: odds needs at least one weight above 0.");
                }
            }

            groups.Add(new PackCards(count, odds, typeId, from, to));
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
