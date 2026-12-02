using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using Newtonsoft.Json.Linq;

namespace Game.Core.Items
{
    /// <summary>
    /// Loads item classes from files shaped like
    /// <code>
    /// { "classes": [ { "id": "ring", "size": [1, 1] },
    ///                { "id": "body_armour", "size": [2, 3], "properties": ["local_armour", "local_evasion_rating"] } ] }
    /// </code>
    /// "size" is the default [width, height] for the class's bases, and must fit the inventory
    /// grid (not checked when no inventory file is loaded). "properties" (optional) lists the
    /// local flat or range stats the class's bases may set as base properties.
    /// Reports every error from every file at once.
    /// </summary>
    public static class ItemClassLoader
    {
        private const string Domain = "Item class";

        private static readonly string[] ClassProperties = { "id", "size", "properties" };

        public static ItemClassRegistry Load(IEnumerable<DataFile> files, InventorySettings inventory, StatRegistry stats)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (inventory == null)
                throw new ArgumentNullException(nameof(inventory));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var errors = new List<string>();
            var parsed = new List<Parsed>();
            var firstSource = new Dictionary<string, string>(StringComparer.Ordinal);
            var ctx = new Context { Inventory = inventory, Stats = stats, Errors = errors, Parsed = parsed, FirstSource = firstSource };

            foreach (DataFile file in sorted)
                ReadFile(file, ctx);

            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);

            parsed.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var classes = new ItemClassDefinition[parsed.Count];
            for (int i = 0; i < classes.Length; i++)
                classes[i] = new ItemClassDefinition(i, parsed[i].Id, parsed[i].Size, parsed[i].PropertyStats);
            return new ItemClassRegistry(classes);
        }

        private sealed class Context
        {
            public InventorySettings Inventory;
            public StatRegistry Stats;
            public List<string> Errors;
            public List<Parsed> Parsed;
            public Dictionary<string, string> FirstSource;
        }

        private sealed class Parsed
        {
            public string Id;
            public ItemSize Size;
            public int[] PropertyStats;
        }

        private static void ReadFile(DataFile file, Context ctx)
        {
            List<string> errors = ctx.Errors;
            if (!DataJson.TryParse(file.Text, file.Path, errors, out JToken root))
                return;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(file.Path, root)}: root must be an object with a 'classes' array.");
                return;
            }

            foreach (JProperty p in obj.Properties())
            {
                if (p.Name != "classes")
                    errors.Add($"{DataJson.At(file.Path, p)}: unknown property '{p.Name}'.");
            }

            if (!(obj["classes"] is JArray classes))
            {
                errors.Add($"{DataJson.At(file.Path, obj)}: 'classes' must be an array.");
                return;
            }

            foreach (JToken entry in classes)
                ReadClass(entry, file.Path, ctx);
        }

        private static void ReadClass(JToken entry, string source, Context ctx)
        {
            List<string> errors = ctx.Errors;
            InventorySettings inventory = ctx.Inventory;
            Dictionary<string, string> firstSource = ctx.FirstSource;
            string at = DataJson.At(source, entry);
            if (!(entry is JObject obj))
            {
                errors.Add($"{at}: each item class must be an object with 'id' and 'size'.");
                return;
            }

            int errorsBefore = errors.Count;
            foreach (JProperty p in obj.Properties())
            {
                if (Array.IndexOf(ClassProperties, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }

            string id = null;
            JToken idToken = obj["id"];
            if (idToken == null || idToken.Type != JTokenType.String)
                errors.Add($"{at}: missing 'id' (a string).");
            else if (!DataIds.IsValid((string)idToken))
                errors.Add($"{at}: invalid item class id '{(string)idToken}' (use lowercase letters, digits and '_').");
            else if (firstSource.TryGetValue((string)idToken, out string first))
                errors.Add($"{at}: duplicate item class '{(string)idToken}' (first defined in {first}).");
            else
            {
                id = (string)idToken;
                firstSource.Add(id, at);
            }

            string name = id ?? "?";
            if (!ItemSizeJson.TryRead(obj["size"], out ItemSize size))
                errors.Add($"{at}: item class '{name}': 'size' must be [width, height], two whole numbers 1 or higher.");
            else if (!inventory.Fits(size))
                errors.Add($"{at}: item class '{name}': size {size} doesn't fit the {inventory.GridWidth}x{inventory.GridHeight} inventory.");

            int[] propertyStats = ReadPropertyStats(obj, at, name, ctx.Stats, errors);

            if (errors.Count == errorsBefore)
                ctx.Parsed.Add(new Parsed { Id = id, Size = size, PropertyStats = propertyStats });
        }

        /// <summary>Optional list of local flat or range stat ids; sorted stat indices.</summary>
        private static int[] ReadPropertyStats(JObject obj, string at, string name, StatRegistry stats, List<string> errors)
        {
            JToken t = obj["properties"];
            if (t == null || t.Type == JTokenType.Null)
                return Array.Empty<int>();
            if (!(t is JArray array))
            {
                errors.Add($"{at}: item class '{name}': 'properties' must be an array of stat ids.");
                return Array.Empty<int>();
            }

            var result = new List<int>(array.Count);
            foreach (JToken item in array)
            {
                if (item.Type != JTokenType.String)
                {
                    errors.Add($"{at}: item class '{name}': 'properties' must be an array of stat ids.");
                    continue;
                }

                string statId = (string)item;
                if (!stats.TryGetIndex(statId, out int index))
                    errors.Add($"{at}: item class '{name}': unknown stat '{statId}' in properties.");
                else if (!IsPropertyStat(stats[index]))
                    errors.Add($"{at}: item class '{name}': '{statId}' can't be a base property (it must be a local flat or range stat).");
                else if (result.Contains(index))
                    errors.Add($"{at}: item class '{name}': '{statId}' is listed twice in properties.");
                else
                    result.Add(index);
            }
            result.Sort();
            return result.ToArray();
        }

        /// <summary>Base properties are base values of local flat or range stats.</summary>
        internal static bool IsPropertyStat(StatDefinition def)
            => def.IsLocal && (def.Kind == StatKind.Flat || def.Kind == StatKind.Range);
    }
}
