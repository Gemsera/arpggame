using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using Newtonsoft.Json.Linq;

namespace Game.Core.Items
{
    /// <summary>
    /// Loads mods from files shaped like <c>{ "mods": [ ... ] }</c>. Each mod:
    /// <code>
    /// { "id": "flat_life", "group": "flat_life", "tags": ["life", "defence"], "categories": ["life"],
    ///   "sources": ["forge", "drop"],
    ///   "spawn": [ { "tag": "ring", "weight": 1000 } ],
    ///   "tiers": [ { "level": 1, "weight": 1000, "grants": [ { "stat": "maximum_life", "roll": [10, 19] } ] } ] }
    /// </code>
    /// "group" defaults to the mod's id; "tags", "categories" and "spawn" are optional; a tier's
    /// "weight" defaults to 1. Tiers are listed lowest item level first. Grants are one of
    /// <c>{"stat", "roll": [from, to]}</c>, <c>{"stat", "value": v}</c> (fixed), or for range stats
    /// <c>{"stat", "min": [from, to], "max": [from, to]}</c>. Reports every error at once.
    /// </summary>
    public static class ModLoader
    {
        private const string Domain = "Mod";

        private static readonly string[] ModProperties = { "id", "group", "tags", "categories", "sources", "spawn", "tiers" };
        private static readonly string[] TierProperties = { "level", "weight", "grants" };
        private static readonly string[] RollProperties = { "stat", "roll", "value", "min", "max" };
        private static readonly string[] SpawnProperties = { "tag", "weight" };

        public static ModRegistry Load(IEnumerable<DataFile> files, TagRegistry modTags, ModCategoryRegistry categories,
                                       TagRegistry itemTags, StatRegistry stats)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (modTags == null)
                throw new ArgumentNullException(nameof(modTags));
            if (categories == null)
                throw new ArgumentNullException(nameof(categories));
            if (itemTags == null)
                throw new ArgumentNullException(nameof(itemTags));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            var ctx = new Context
            {
                ModTags = modTags,
                Categories = categories,
                ItemTags = itemTags,
                Stats = stats,
            };

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
            foreach (DataFile file in sorted)
                ReadFile(file, ctx);

            if (ctx.Errors.Count > 0)
                throw new DataLoadException(Domain, ctx.Errors);

            var groupIds = new List<string>();
            foreach (Parsed p in ctx.Parsed)
            {
                if (!groupIds.Contains(p.Group))
                    groupIds.Add(p.Group);
            }
            groupIds.Sort(string.CompareOrdinal);
            var groups = new IdRegistry("mod group", groupIds);

            ctx.Parsed.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var mods = new ModDefinition[ctx.Parsed.Count];
            for (int i = 0; i < mods.Length; i++)
            {
                Parsed p = ctx.Parsed[i];
                mods[i] = new ModDefinition(i, p.Id, groups.GetIndex(p.Group), p.Tags, p.Categories,
                                            p.Sources, p.Spawn, p.Tiers);
            }
            return new ModRegistry(mods, groups, stats);
        }

        private sealed class Context
        {
            public TagRegistry ModTags;
            public ModCategoryRegistry Categories;
            public TagRegistry ItemTags;
            public StatRegistry Stats;
            public readonly List<string> Errors = new List<string>();
            public readonly List<Parsed> Parsed = new List<Parsed>();
            public readonly Dictionary<string, string> FirstSource = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        private sealed class Parsed
        {
            public string Id;
            public string Group;
            public TagSet Tags;
            public int[] Categories;
            public ModSources Sources;
            public SpawnWeight[] Spawn;
            public ModTier[] Tiers;
        }

        private static void ReadFile(DataFile file, Context ctx)
        {
            if (!DataJson.TryParse(file.Text, file.Path, ctx.Errors, out JToken root))
                return;

            if (!(root is JObject obj))
            {
                ctx.Errors.Add($"{DataJson.At(file.Path, root)}: root must be an object with a 'mods' array.");
                return;
            }

            foreach (JProperty p in obj.Properties())
            {
                if (p.Name != "mods")
                    ctx.Errors.Add($"{DataJson.At(file.Path, p)}: unknown property '{p.Name}'.");
            }

            if (!(obj["mods"] is JArray mods))
            {
                ctx.Errors.Add($"{DataJson.At(file.Path, obj)}: 'mods' must be an array.");
                return;
            }

            foreach (JToken entry in mods)
            {
                Parsed p = ReadMod(entry, file.Path, ctx);
                if (p != null)
                    ctx.Parsed.Add(p);
            }
        }

        private static Parsed ReadMod(JToken entry, string source, Context ctx)
        {
            List<string> errors = ctx.Errors;
            string at = DataJson.At(source, entry);
            if (!(entry is JObject obj))
            {
                errors.Add($"{at}: each mod must be an object.");
                return null;
            }

            int errorsBefore = errors.Count;
            CheckProperties(obj, source, errors, ModProperties);

            string id = ReadId(obj, at, ctx);
            string group = ReadGroup(obj, at, id, errors);
            TagSet tags = ReadTagSet(obj, "tags", "mod tag", ctx.ModTags, at, errors);
            int[] categories = ReadCategories(obj, at, ctx.Categories, errors);
            ModSources sources = ReadSources(obj, at, errors);
            SpawnWeight[] spawn = ReadSpawn(obj, source, at, ctx.ItemTags, errors);
            ModTier[] tiers = ReadTiers(obj, source, at, ctx.Stats, errors);

            if (errors.Count > errorsBefore)
                return null;

            return new Parsed
            {
                Id = id,
                Group = group,
                Tags = tags,
                Categories = categories,
                Sources = sources,
                Spawn = spawn,
                Tiers = tiers,
            };
        }

        private static string ReadId(JObject obj, string at, Context ctx)
        {
            JToken t = obj["id"];
            if (t == null || t.Type != JTokenType.String)
            {
                ctx.Errors.Add($"{at}: missing 'id' (a string).");
                return null;
            }

            string id = (string)t;
            if (!DataIds.IsValid(id))
            {
                ctx.Errors.Add($"{at}: invalid mod id '{id}' (use lowercase letters, digits and '_').");
                return null;
            }
            if (ctx.FirstSource.TryGetValue(id, out string first))
            {
                ctx.Errors.Add($"{at}: duplicate mod '{id}' (first defined in {first}).");
                return null;
            }
            ctx.FirstSource.Add(id, at);
            return id;
        }

        private static string ReadGroup(JObject obj, string at, string id, List<string> errors)
        {
            JToken t = obj["group"];
            if (t == null || t.Type == JTokenType.Null)
                return id;
            if (t.Type != JTokenType.String || !DataIds.IsValid((string)t))
            {
                errors.Add($"{at}: 'group' must be a valid id (lowercase letters, digits and '_').");
                return null;
            }
            return (string)t;
        }

        private static TagSet ReadTagSet(JObject obj, string name, string noun, TagRegistry registry,
                                         string at, List<string> errors)
        {
            TagSet set = TagSet.Empty;
            foreach (string tag in ReadStringList(obj, name, at, errors))
            {
                if (!registry.TryGetIndex(tag, out int index))
                    errors.Add($"{at}: unknown {noun} '{tag}'.");
                else if (set.Contains(index))
                    errors.Add($"{at}: {noun} '{tag}' is listed twice.");
                else
                    set = set.With(index);
            }
            return set;
        }

        private static int[] ReadCategories(JObject obj, string at, ModCategoryRegistry categories, List<string> errors)
        {
            var result = new List<int>();
            foreach (string id in ReadStringList(obj, "categories", at, errors))
            {
                if (!categories.TryGetIndex(id, out int index))
                    errors.Add($"{at}: unknown mod category '{id}'.");
                else if (result.Contains(index))
                    errors.Add($"{at}: mod category '{id}' is listed twice.");
                else
                    result.Add(index);
            }
            return result.ToArray();
        }

        private static ModSources ReadSources(JObject obj, string at, List<string> errors)
        {
            if (obj["sources"] == null)
            {
                errors.Add($"{at}: missing 'sources' (forge, drop, sear).");
                return ModSources.None;
            }

            ModSources sources = ModSources.None;
            foreach (string s in ReadStringList(obj, "sources", at, errors))
            {
                ModSources flag;
                switch (s)
                {
                    case "forge": flag = ModSources.Forge; break;
                    case "drop": flag = ModSources.Drop; break;
                    case "sear": flag = ModSources.Sear; break;
                    default:
                        errors.Add($"{at}: unknown source '{s}' (forge, drop, sear).");
                        continue;
                }
                if ((sources & flag) != 0)
                    errors.Add($"{at}: source '{s}' is listed twice.");
                sources |= flag;
            }

            if (sources == ModSources.None && obj["sources"] is JArray array && array.Count == 0)
                errors.Add($"{at}: 'sources' needs at least one of forge, drop, sear.");
            return sources;
        }

        private static SpawnWeight[] ReadSpawn(JObject obj, string source, string at, TagRegistry itemTags, List<string> errors)
        {
            JToken t = obj["spawn"];
            if (t == null || t.Type == JTokenType.Null)
                return Array.Empty<SpawnWeight>();
            if (!(t is JArray array))
            {
                errors.Add($"{at}: 'spawn' must be an array of {{ \"tag\", \"weight\" }}.");
                return Array.Empty<SpawnWeight>();
            }

            var result = new List<SpawnWeight>();
            var seen = new List<int>();
            foreach (JToken item in array)
            {
                string itemAt = DataJson.At(source, item);
                if (!(item is JObject rule))
                {
                    errors.Add($"{itemAt}: each spawn rule must be an object with 'tag' and 'weight'.");
                    continue;
                }
                CheckProperties(rule, source, errors, SpawnProperties);

                JToken tagToken = rule["tag"];
                if (tagToken == null || tagToken.Type != JTokenType.String)
                {
                    errors.Add($"{itemAt}: spawn rule is missing 'tag' (a string).");
                    continue;
                }
                string tag = (string)tagToken;
                if (!itemTags.TryGetIndex(tag, out int tagIndex))
                {
                    errors.Add($"{itemAt}: unknown item tag '{tag}'.");
                    continue;
                }
                if (seen.Contains(tagIndex))
                {
                    errors.Add($"{itemAt}: item tag '{tag}' has more than one spawn rule.");
                    continue;
                }

                int? weight = ReadInt(rule, "weight", 0, itemAt, errors, required: true);
                if (weight == null)
                    continue;

                seen.Add(tagIndex);
                result.Add(new SpawnWeight(tagIndex, weight.Value));
            }
            return result.ToArray();
        }

        private static ModTier[] ReadTiers(JObject obj, string source, string at, StatRegistry stats, List<string> errors)
        {
            if (!(obj["tiers"] is JArray array) || array.Count == 0)
            {
                errors.Add($"{at}: 'tiers' must be a non-empty array.");
                return Array.Empty<ModTier>();
            }

            var tiers = new List<ModTier>();
            int previousLevel = 0;
            foreach (JToken item in array)
            {
                string tierAt = DataJson.At(source, item);
                if (!(item is JObject tier))
                {
                    errors.Add($"{tierAt}: each tier must be an object.");
                    continue;
                }

                int errorsBefore = errors.Count;
                CheckProperties(tier, source, errors, TierProperties);
                int? level = ReadInt(tier, "level", 1, tierAt, errors, required: true);
                int? weight = ReadInt(tier, "weight", 0, tierAt, errors, required: false);
                List<StatRoll> rolls = ReadRolls(tier, source, tierAt, stats, errors);

                if (level.HasValue)
                {
                    if (level.Value < previousLevel)
                        errors.Add($"{tierAt}: tiers must be listed lowest level first (level {level.Value} comes after {previousLevel}).");
                    previousLevel = Math.Max(previousLevel, level.Value);
                }

                if (errors.Count == errorsBefore)
                    tiers.Add(new ModTier(level.Value, weight ?? 1, rolls));
            }
            return tiers.ToArray();
        }

        private static List<StatRoll> ReadRolls(JObject tier, string source, string tierAt, StatRegistry stats, List<string> errors)
        {
            var rolls = new List<StatRoll>();
            if (!(tier["grants"] is JArray array) || array.Count == 0)
            {
                errors.Add($"{tierAt}: 'grants' must be a non-empty array.");
                return rolls;
            }

            foreach (JToken item in array)
            {
                StatRoll? roll = ReadRoll(item, source, stats, errors);
                if (roll.HasValue)
                    rolls.Add(roll.Value);
            }
            return rolls;
        }

        private static StatRoll? ReadRoll(JToken item, string source, StatRegistry stats, List<string> errors)
        {
            string at = DataJson.At(source, item);
            if (!(item is JObject obj))
            {
                errors.Add($"{at}: each grant must be an object.");
                return null;
            }

            if (obj["per"] != null)
            {
                errors.Add($"{at}: 'per' isn't supported in mod grants yet.");
                return null;
            }

            int errorsBefore = errors.Count;
            CheckProperties(obj, source, errors, RollProperties);

            JToken statToken = obj["stat"];
            if (statToken == null || statToken.Type != JTokenType.String)
            {
                errors.Add($"{at}: missing 'stat' (a string).");
                return null;
            }
            string statId = (string)statToken;
            if (!stats.TryGetIndex(statId, out int statIndex))
            {
                errors.Add($"{at}: unknown stat '{statId}'.");
                return null;
            }
            if (stats[statIndex].IsSkillStat)
            {
                errors.Add($"{at}: '{statId}' is a skill stat; only skill data can grant it.");
                return null;
            }
            if (errors.Count > errorsBefore)
                return null;

            bool hasRoll = obj["roll"] != null, hasValue = obj["value"] != null;
            bool hasMin = obj["min"] != null, hasMax = obj["max"] != null;

            if (stats[statIndex].Kind == StatKind.Range)
            {
                if (hasRoll || hasValue || !hasMin || !hasMax)
                {
                    errors.Add($"{at}: '{statId}' is a range; give 'min' and 'max' as [from, to] rolls.");
                    return null;
                }
                float[] low = ReadBounds(obj, "min", at, errors);
                float[] high = ReadBounds(obj, "max", at, errors);
                if (low == null || high == null)
                    return null;
                if (low[1] > high[0])
                {
                    errors.Add($"{at}: '{statId}': the min roll ({low[0]}-{low[1]}) must stay at or below the max roll ({high[0]}-{high[1]}).");
                    return null;
                }
                return StatRoll.Range(statIndex, low[0], low[1], high[0], high[1]);
            }

            if (hasMin || hasMax)
            {
                errors.Add($"{at}: '{statId}' isn't a range; use 'roll' or 'value'.");
                return null;
            }
            if (hasRoll == hasValue)
            {
                errors.Add($"{at}: give exactly one of 'roll' [from, to] or 'value'.");
                return null;
            }
            if (hasValue)
            {
                float? value = ReadNumber(obj["value"]);
                if (value == null)
                {
                    errors.Add($"{at}: 'value' must be a finite number.");
                    return null;
                }
                return StatRoll.Value(statIndex, value.Value, value.Value);
            }

            float[] bounds = ReadBounds(obj, "roll", at, errors);
            return bounds == null ? (StatRoll?)null : StatRoll.Value(statIndex, bounds[0], bounds[1]);
        }

        /// <summary>Reads [from, to] with from ≤ to; null (with an error) otherwise.</summary>
        private static float[] ReadBounds(JObject obj, string name, string at, List<string> errors)
        {
            if (obj[name] is JArray array && array.Count == 2)
            {
                float? from = ReadNumber(array[0]);
                float? to = ReadNumber(array[1]);
                if (from.HasValue && to.HasValue)
                {
                    if (from.Value > to.Value)
                    {
                        errors.Add($"{at}: '{name}' [{from.Value}, {to.Value}] goes from high to low.");
                        return null;
                    }
                    return new[] { from.Value, to.Value };
                }
            }
            errors.Add($"{at}: '{name}' must be [from, to], two finite numbers.");
            return null;
        }

        private static float? ReadNumber(JToken t)
        {
            if (t == null || (t.Type != JTokenType.Integer && t.Type != JTokenType.Float))
                return null;
            float f = (float)(double)t;
            return float.IsNaN(f) || float.IsInfinity(f) ? (float?)null : f;
        }

        private static int? ReadInt(JObject obj, string name, int min, string at, List<string> errors, bool required)
        {
            JToken t = obj[name];
            if (t == null || t.Type == JTokenType.Null)
            {
                if (required)
                    errors.Add($"{at}: missing '{name}'.");
                return null;
            }
            if (t.Type != JTokenType.Integer || (long)t < min || (long)t > int.MaxValue)
            {
                errors.Add($"{at}: '{name}' must be a whole number, {min} or higher.");
                return null;
            }
            return (int)(long)t;
        }

        /// <summary>Optional array of strings; empty if absent. Adds an error for any other shape.</summary>
        private static List<string> ReadStringList(JObject obj, string name, string at, List<string> errors)
        {
            var result = new List<string>();
            JToken t = obj[name];
            if (t == null || t.Type == JTokenType.Null)
                return result;

            if (t is JArray array)
            {
                bool ok = true;
                foreach (JToken item in array)
                {
                    if (item.Type == JTokenType.String)
                        result.Add((string)item);
                    else
                        ok = false;
                }
                if (ok)
                    return result;
            }

            errors.Add($"{at}: '{name}' must be an array of strings.");
            result.Clear();
            return result;
        }

        private static void CheckProperties(JObject obj, string source, List<string> errors, string[] allowed)
        {
            foreach (JProperty p in obj.Properties())
            {
                if (Array.IndexOf(allowed, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }
        }
    }
}