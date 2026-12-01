using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Game.Core.Data
{
    /// <summary>
    /// Loads files that are a plain list of ids, shaped like <c>{ "tags": ["a", "b"] }</c>
    /// (the property name varies by domain). Shared by tags, item tags and item classes.
    /// </summary>
    public static class IdListLoader
    {
        /// <param name="listProperty">The root property holding the list, e.g. "tags"; also used as the plural in messages.</param>
        /// <param name="noun">Singular name for messages, e.g. "tag" or "item class".</param>
        /// <param name="domain">Name for the exception message, e.g. "Tag" → "Tag data has 2 error(s)".</param>
        /// <param name="maxCount">Most ids allowed across all files.</param>
        /// <returns>All ids, sorted ordinally (their registry order).</returns>
        public static string[] Load(IEnumerable<DataFile> files, string listProperty, string noun, string domain,
                                    int maxCount = int.MaxValue)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var errors = new List<string>();
            var firstSource = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (DataFile file in sorted)
                ReadFile(file, listProperty, noun, errors, firstSource);

            if (firstSource.Count > maxCount)
                errors.Add($"{firstSource.Count} {listProperty} are defined; the limit is {maxCount}.");

            if (errors.Count > 0)
                throw new DataLoadException(domain, errors);

            var ids = new List<string>(firstSource.Keys);
            ids.Sort(string.CompareOrdinal);
            return ids.ToArray();
        }

        private static void ReadFile(DataFile file, string listProperty, string noun,
                                     List<string> errors, Dictionary<string, string> firstSource)
        {
            if (!DataJson.TryParse(file.Text, file.Path, errors, out JToken root))
                return;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(file.Path, root)}: root must be an object with a '{listProperty}' array.");
                return;
            }

            foreach (JProperty p in obj.Properties())
            {
                if (p.Name != listProperty)
                    errors.Add($"{DataJson.At(file.Path, p)}: unknown property '{p.Name}'.");
            }

            if (!(obj[listProperty] is JArray list))
            {
                errors.Add($"{DataJson.At(file.Path, obj)}: '{listProperty}' must be an array.");
                return;
            }

            foreach (JToken t in list)
            {
                string at = DataJson.At(file.Path, t);
                if (t.Type != JTokenType.String)
                {
                    errors.Add($"{at}: each {noun} must be a string.");
                    continue;
                }

                string id = (string)t;
                if (!DataIds.IsValid(id))
                    errors.Add($"{at}: invalid {noun} id '{id}' (use lowercase letters, digits and '_').");
                else if (firstSource.TryGetValue(id, out string first))
                    errors.Add($"{at}: duplicate {noun} '{id}' (first defined in {first}).");
                else
                    firstSource.Add(id, at);
            }
        }
    }
}