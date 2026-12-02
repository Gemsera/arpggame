using System;
using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Core.Items
{
    /// <summary>
    /// Loads item classes from files shaped like
    /// <code>{ "classes": [ { "id": "ring", "size": [1, 1] }, { "id": "body_armour", "size": [2, 3] } ] }</code>
    /// "size" is the default [width, height] for the class's bases, and must fit the inventory
    /// grid (not checked when no inventory file is loaded). Reports every error from every file at once.
    /// </summary>
    public static class ItemClassLoader
    {
        private const string Domain = "Item class";

        private static readonly string[] ClassProperties = { "id", "size" };

        public static ItemClassRegistry Load(IEnumerable<DataFile> files, InventorySettings inventory)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (inventory == null)
                throw new ArgumentNullException(nameof(inventory));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var errors = new List<string>();
            var parsed = new List<(string Id, ItemSize Size)>();
            var firstSource = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (DataFile file in sorted)
                ReadFile(file, inventory, errors, parsed, firstSource);

            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);

            parsed.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var classes = new ItemClassDefinition[parsed.Count];
            for (int i = 0; i < classes.Length; i++)
                classes[i] = new ItemClassDefinition(i, parsed[i].Id, parsed[i].Size);
            return new ItemClassRegistry(classes);
        }

        private static void ReadFile(DataFile file, InventorySettings inventory, List<string> errors,
                                     List<(string, ItemSize)> parsed, Dictionary<string, string> firstSource)
        {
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
                ReadClass(entry, file.Path, inventory, errors, parsed, firstSource);
        }

        private static void ReadClass(JToken entry, string source, InventorySettings inventory, List<string> errors,
                                      List<(string, ItemSize)> parsed, Dictionary<string, string> firstSource)
        {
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

            if (errors.Count == errorsBefore)
                parsed.Add((id, size));
        }
    }
}
