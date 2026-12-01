using System;
using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Core.Items
{
    /// <summary>
    /// Mod categories and how many mods of each an item may hold (e.g. resistance: 3).
    /// A mod counts toward every category it lists. Indices follow ordinal id order.
    /// </summary>
    public sealed class ModCategoryRegistry
    {
        private readonly IdRegistry _ids;
        private readonly int[] _caps;

        internal ModCategoryRegistry(IReadOnlyList<string> sortedIds, int[] caps)
        {
            _ids = new IdRegistry("mod category", sortedIds);
            _caps = caps;
        }

        public int Count => _ids.Count;

        public IReadOnlyList<string> All => _ids.All;

        public string this[int index] => _ids[index];

        /// <summary>Most mods of this category one item may hold (1 or higher).</summary>
        public int Cap(int index) => _caps[index];

        public bool TryGetIndex(string id, out int index) => _ids.TryGetIndex(id, out index);

        public int GetIndex(string id) => _ids.GetIndex(id);
    }

    /// <summary>
    /// Loads mod categories from files shaped like
    /// <c>{ "categories": { "resistance": 3, "speed": 2 } }</c>.
    /// Reports every error from every file at once.
    /// </summary>
    public static class ModCategoryLoader
    {
        private const string Domain = "Mod category";

        public static ModCategoryRegistry Load(IEnumerable<DataFile> files)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var errors = new List<string>();
            var caps = new Dictionary<string, int>(StringComparer.Ordinal);
            var firstSource = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (DataFile file in sorted)
                ReadFile(file, errors, caps, firstSource);

            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);

            var ids = new List<string>(caps.Keys);
            ids.Sort(string.CompareOrdinal);
            var capArray = new int[ids.Count];
            for (int i = 0; i < ids.Count; i++)
                capArray[i] = caps[ids[i]];
            return new ModCategoryRegistry(ids, capArray);
        }

        private static void ReadFile(DataFile file, List<string> errors,
                                     Dictionary<string, int> caps, Dictionary<string, string> firstSource)
        {
            if (!DataJson.TryParse(file.Text, file.Path, errors, out JToken root))
                return;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(file.Path, root)}: root must be an object with a 'categories' object.");
                return;
            }

            foreach (JProperty p in obj.Properties())
            {
                if (p.Name != "categories")
                    errors.Add($"{DataJson.At(file.Path, p)}: unknown property '{p.Name}'.");
            }

            if (!(obj["categories"] is JObject categories))
            {
                errors.Add($"{DataJson.At(file.Path, obj)}: 'categories' must be an object of category: cap.");
                return;
            }

            foreach (JProperty p in categories.Properties())
            {
                string at = DataJson.At(file.Path, p);
                string id = p.Name;

                if (!DataIds.IsValid(id))
                {
                    errors.Add($"{at}: invalid mod category id '{id}' (use lowercase letters, digits and '_').");
                    continue;
                }
                if (firstSource.TryGetValue(id, out string first))
                {
                    errors.Add($"{at}: duplicate mod category '{id}' (first defined in {first}).");
                    continue;
                }
                if (p.Value.Type != JTokenType.Integer || (long)p.Value < 1 || (long)p.Value > int.MaxValue)
                {
                    errors.Add($"{at}: mod category '{id}': cap must be a whole number, 1 or higher.");
                    continue;
                }

                firstSource.Add(id, at);
                caps.Add(id, (int)(long)p.Value);
            }
        }
    }
}