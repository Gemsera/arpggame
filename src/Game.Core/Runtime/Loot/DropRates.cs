using System;
using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Core.Loot
{
    /// <summary>Rarity of the monster that dropped the loot (unique = bosses).</summary>
    public enum MonsterRarity : byte
    {
        Normal,
        Magic,
        Rare,
        Unique,
    }

    /// <summary>Drop numbers for one monster rarity.</summary>
    public sealed class MonsterDropRates
    {
        /// <summary>Expected items per kill before bonuses (1.5 = one item plus a 50% chance of another).</summary>
        public float Items { get; }

        /// <summary>Weights by mod count: index 0 is 0 mods (normal), 1 is 1 mod, and so on.</summary>
        public IReadOnlyList<int> ModCountWeights { get; }

        internal MonsterDropRates(float items, int[] modCountWeights)
        {
            Items = items;
            ModCountWeights = modCountWeights;
        }
    }

    /// <summary>
    /// Loot drop numbers loaded from data: per monster rarity, plus the mod cap weights
    /// for dropped items and the caps on quantity and rarity bonuses.
    /// </summary>
    public sealed class DropRates
    {
        private readonly MonsterDropRates[] _byRarity;

        /// <summary>Weights by mod cap for dropped items (index = cap). Never rolled below the mod count.</summary>
        public IReadOnlyList<int> ModCapWeights { get; }

        /// <summary>Highest quantity bonus (in %) that counts.</summary>
        public int MaxQuantityBonus { get; }

        /// <summary>Highest rarity bonus (in %) that counts.</summary>
        public int MaxRarityBonus { get; }

        /// <summary>True when no drop-rate file was loaded; rolling loot then throws.</summary>
        public bool IsEmpty => _byRarity == null;

        internal static readonly DropRates Empty = new DropRates(null, Array.Empty<int>(), 0, 0);

        internal DropRates(MonsterDropRates[] byRarity, int[] modCapWeights, int maxQuantityBonus, int maxRarityBonus)
        {
            _byRarity = byRarity;
            ModCapWeights = modCapWeights;
            MaxQuantityBonus = maxQuantityBonus;
            MaxRarityBonus = maxRarityBonus;
        }

        public MonsterDropRates For(MonsterRarity rarity)
        {
            if (_byRarity == null)
                throw new InvalidOperationException("No drop rates were loaded.");
            return _byRarity[(int)rarity];
        }
    }

    /// <summary>
    /// Loads drop rates from the one file in the drop-rates folder:
    /// <code>
    /// { "monster_rarities": {
    ///     "normal": { "items": 0.15, "mod_counts": [400, 500, 80, 15, 5] },
    ///     "magic": { ... }, "rare": { ... }, "unique": { ... } },
    ///   "mod_caps": [0, 0, 0, 300, 400, 200, 100],
    ///   "max_quantity_bonus": 200,
    ///   "max_rarity_bonus": 300 }
    /// </code>
    /// All four monster rarities are required. No file gives empty drop rates; more than one is an error.
    /// </summary>
    public static class DropRatesLoader
    {
        private const string Domain = "Drop rate";

        private static readonly string[] RootProperties = { "monster_rarities", "mod_caps", "max_quantity_bonus", "max_rarity_bonus" };
        private static readonly string[] RarityProperties = { "items", "mod_counts" };
        private static readonly string[] RarityNames = { "normal", "magic", "rare", "unique" };

        public static DropRates Load(IEnumerable<DataFile> files)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));

            var list = new List<DataFile>(files);
            if (list.Count == 0)
                return DropRates.Empty;

            var errors = new List<string>();
            if (list.Count > 1)
            {
                list.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
                var paths = new List<string>();
                foreach (DataFile f in list)
                    paths.Add(f.Path);
                errors.Add($"Expected one drop-rate file, found {list.Count}: {string.Join(", ", paths)}.");
                throw new DataLoadException(Domain, errors);
            }

            DropRates rates = ReadFile(list[0], errors);
            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);
            return rates;
        }

        private static DropRates ReadFile(DataFile file, List<string> errors)
        {
            string source = file.Path;
            if (!DataJson.TryParse(file.Text, source, errors, out JToken root))
                return null;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(source, root)}: root must be an object.");
                return null;
            }
            string at = DataJson.At(source, obj);
            CheckProperties(obj, source, RootProperties, errors);

            var byRarity = new MonsterDropRates[RarityNames.Length];
            if (obj["monster_rarities"] is JObject rarities)
            {
                foreach (JProperty p in rarities.Properties())
                {
                    if (Array.IndexOf(RarityNames, p.Name) < 0)
                        errors.Add($"{DataJson.At(source, p)}: unknown monster rarity '{p.Name}' (normal, magic, rare, unique).");
                }
                for (int r = 0; r < RarityNames.Length; r++)
                {
                    JToken entry = rarities[RarityNames[r]];
                    if (entry == null)
                        errors.Add($"{DataJson.At(source, rarities)}: missing monster rarity '{RarityNames[r]}'.");
                    else
                        byRarity[r] = ReadRarity(entry, RarityNames[r], source, errors);
                }
            }
            else
            {
                errors.Add($"{at}: 'monster_rarities' must be an object with normal, magic, rare and unique.");
            }

            int[] modCaps = ReadWeights(obj, "mod_caps", at, errors);
            int maxQuantity = ReadNonNegativeInt(obj, "max_quantity_bonus", at, errors);
            int maxRarity = ReadNonNegativeInt(obj, "max_rarity_bonus", at, errors);

            return new DropRates(byRarity, modCaps, maxQuantity, maxRarity);
        }

        private static MonsterDropRates ReadRarity(JToken entry, string name, string source, List<string> errors)
        {
            string at = DataJson.At(source, entry);
            if (!(entry is JObject obj))
            {
                errors.Add($"{at}: '{name}' must be an object with 'items' and 'mod_counts'.");
                return null;
            }
            CheckProperties(obj, source, RarityProperties, errors);

            float items = 0f;
            JToken t = obj["items"];
            if (t == null || (t.Type != JTokenType.Integer && t.Type != JTokenType.Float)
                || !((float)(double)t >= 0f) || float.IsInfinity((float)(double)t))
                errors.Add($"{at}: '{name}': 'items' must be a number, 0 or higher.");
            else
                items = (float)(double)t;

            int[] modCounts = ReadWeights(obj, "mod_counts", at, errors, $"'{name}': ");
            return new MonsterDropRates(items, modCounts);
        }

        /// <summary>A non-empty array of whole numbers ≥ 0 with at least one above 0.</summary>
        private static int[] ReadWeights(JObject obj, string name, string at, List<string> errors, string prefix = "")
        {
            if (obj[name] is JArray array && array.Count > 0)
            {
                var weights = new int[array.Count];
                bool ok = true, anyPositive = false;
                for (int i = 0; i < array.Count; i++)
                {
                    JToken w = array[i];
                    if (w.Type != JTokenType.Integer || (long)w < 0 || (long)w > int.MaxValue)
                    {
                        ok = false;
                        break;
                    }
                    weights[i] = (int)(long)w;
                    anyPositive |= weights[i] > 0;
                }
                if (ok && anyPositive)
                    return weights;
            }
            errors.Add($"{at}: {prefix}'{name}' must be a non-empty array of whole numbers (0 or higher), at least one above 0.");
            return Array.Empty<int>();
        }

        private static int ReadNonNegativeInt(JObject obj, string name, string at, List<string> errors)
        {
            JToken t = obj[name];
            if (t == null || t.Type != JTokenType.Integer || (long)t < 0 || (long)t > int.MaxValue)
            {
                errors.Add($"{at}: '{name}' must be a whole number, 0 or higher.");
                return 0;
            }
            return (int)(long)t;
        }

        private static void CheckProperties(JObject obj, string source, string[] allowed, List<string> errors)
        {
            foreach (JProperty p in obj.Properties())
            {
                if (Array.IndexOf(allowed, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }
        }
    }
}