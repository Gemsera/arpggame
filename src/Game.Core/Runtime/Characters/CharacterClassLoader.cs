using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using Newtonsoft.Json.Linq;

namespace Game.Core.Characters
{
    /// <summary>
    /// Loads character classes from files shaped like
    /// <code>
    /// { "classes": [ { "id": "warrior", "grants": [ { "stat": "strength", "value": 12 } ] },
    ///                { "id": "witch" } ] }
    /// </code>
    /// "grants" (optional) uses the same grant shapes as the character base (see
    /// <see cref="StatGrantReader"/>); local stats are refused. Classes are in ordinal id order.
    /// No files give an empty registry. Reports every error from every file at once.
    /// </summary>
    public static class CharacterClassLoader
    {
        private const string Domain = "Character class";

        private static readonly string[] ClassProperties = { "id", "grants" };

        public static CharacterClassRegistry Load(IEnumerable<DataFile> files, StatRegistry stats)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var errors = new List<string>();
            var parsed = new List<Parsed>();
            var firstSource = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (DataFile file in sorted)
                ReadFile(file, stats, errors, parsed, firstSource);

            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);

            parsed.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var classes = new CharacterClassDefinition[parsed.Count];
            for (int i = 0; i < classes.Length; i++)
                classes[i] = new CharacterClassDefinition(i, parsed[i].Id, parsed[i].Grants);
            return new CharacterClassRegistry(classes);
        }

        private sealed class Parsed
        {
            public string Id;
            public StatGrant[] Grants;
        }

        private static void ReadFile(DataFile file, StatRegistry stats, List<string> errors, List<Parsed> parsed,
                                     Dictionary<string, string> firstSource)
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
                ReadClass(entry, file.Path, stats, errors, parsed, firstSource);
        }

        private static void ReadClass(JToken entry, string source, StatRegistry stats, List<string> errors,
                                      List<Parsed> parsed, Dictionary<string, string> firstSource)
        {
            string at = DataJson.At(source, entry);
            if (!(entry is JObject obj))
            {
                errors.Add($"{at}: each character class must be an object with an 'id'.");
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
                errors.Add($"{at}: invalid character class id '{(string)idToken}' (use lowercase letters, digits and '_').");
            else if (firstSource.TryGetValue((string)idToken, out string first))
                errors.Add($"{at}: duplicate character class '{(string)idToken}' (first defined in {first}).");
            else
            {
                id = (string)idToken;
                firstSource.Add(id, at);
            }

            StatGrant[] grants = ReadGrants(obj, source, at, id ?? "?", stats, errors);

            if (errors.Count == errorsBefore)
                parsed.Add(new Parsed { Id = id, Grants = grants });
        }

        private static StatGrant[] ReadGrants(JObject obj, string source, string at, string name, StatRegistry stats,
                                              List<string> errors)
        {
            JToken t = obj["grants"];
            if (t == null || t.Type == JTokenType.Null)
                return Array.Empty<StatGrant>();

            if (!(t is JArray array))
            {
                errors.Add($"{at}: character class '{name}': 'grants' must be an array of grants.");
                return Array.Empty<StatGrant>();
            }

            // Class grants go into the character's stats, like the character base: no local stats.
            return StatGrantReader.ReadArray(array, source, stats, errors, allowLocal: false).ToArray();
        }
    }
}
