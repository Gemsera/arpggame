using System;
using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Core.Stats
{
    /// <summary>
    /// Loads the tag registry from tag files shaped like
    /// <c>{ "tags": ["attack", "spell", "projectile"] }</c>.
    /// Reports every error from every file in one <see cref="DataLoadException"/>.
    /// </summary>
    public static class TagDataLoader
    {
        private const string Domain = "Tag";

        public static TagRegistry Load(IEnumerable<DataFile> files)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var errors = new List<string>();
            var firstSource = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (DataFile file in sorted)
                ReadFile(file, errors, firstSource);

            if (firstSource.Count > TagSet.Capacity)
                errors.Add($"{firstSource.Count} tags are defined; the limit is {TagSet.Capacity}.");

            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);

            var ids = new List<string>(firstSource.Keys);
            ids.Sort(string.CompareOrdinal);
            return new TagRegistry(ids.ToArray());
        }

        private static void ReadFile(DataFile file, List<string> errors, Dictionary<string, string> firstSource)
        {
            if (!DataJson.TryParse(file.Text, file.Path, errors, out JToken root))
                return;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(file.Path, root)}: root must be an object with a 'tags' array.");
                return;
            }

            foreach (JProperty p in obj.Properties())
            {
                if (p.Name != "tags")
                    errors.Add($"{DataJson.At(file.Path, p)}: unknown property '{p.Name}'.");
            }

            if (!(obj["tags"] is JArray tags))
            {
                errors.Add($"{DataJson.At(file.Path, obj)}: 'tags' must be an array.");
                return;
            }

            foreach (JToken t in tags)
            {
                string at = DataJson.At(file.Path, t);
                if (t.Type != JTokenType.String)
                {
                    errors.Add($"{at}: each tag must be a string.");
                    continue;
                }

                string id = (string)t;
                if (!DataIds.IsValid(id))
                    errors.Add($"{at}: invalid tag id '{id}' (use lowercase letters, digits and '_').");
                else if (firstSource.TryGetValue(id, out string first))
                    errors.Add($"{at}: duplicate tag '{id}' (first defined in {first}).");
                else
                    firstSource.Add(id, at);
            }
        }
    }
}