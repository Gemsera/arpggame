using System;
using System.Collections.Generic;
using System.IO;
using Game.Core.Data;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Core.Stats
{
    /// <summary>
    /// Pass 1 for stats: reads one stat file into raw records. Checks only the
    /// file's shape (objects, property names, string types); kind, stage and
    /// target values are validated by <see cref="StatRegistryBuilder"/>.
    /// </summary>
    /// <remarks>
    /// File shape:
    /// <code>
    /// { "stats": [ { "id": "life_increased_percent", "kind": "increased",
    ///                "stage": "defences", "target": "life" } ] }
    /// </code>
    /// Each record's Source is "file:line", so builder errors point at the entry.
    /// </remarks>
    public static class StatJsonReader
    {
        private const string Domain = "Stat";

        public static IReadOnlyList<StatRecord> Read(string json, string source)
        {
            if (json == null)
                throw new ArgumentNullException(nameof(json));

            JToken root;
            try
            {
                root = Parse(json);
            }
            catch (JsonReaderException e)
            {
                throw new DataLoadException(Domain, new[] { $"{source}: invalid JSON: {e.Message}" });
            }

            var errors = new List<string>();
            var records = new List<StatRecord>();

            if (!(root is JObject rootObj))
            {
                errors.Add($"{At(source, root)}: root must be an object with a 'stats' array.");
                throw new DataLoadException(Domain, errors);
            }

            foreach (JProperty p in rootObj.Properties())
            {
                if (p.Name != "stats")
                    errors.Add($"{At(source, p)}: unknown property '{p.Name}'.");
            }

            if (!(rootObj["stats"] is JArray stats))
            {
                errors.Add($"{At(source, rootObj)}: 'stats' must be an array.");
                throw new DataLoadException(Domain, errors);
            }

            foreach (JToken entry in stats)
            {
                StatRecord record = ReadEntry(entry, source, errors);
                if (record != null)
                    records.Add(record);
            }

            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);
            return records;
        }

        private static StatRecord ReadEntry(JToken entry, string source, List<string> errors)
        {
            string at = At(source, entry);
            if (!(entry is JObject obj))
            {
                errors.Add($"{at}: each stat must be an object.");
                return null;
            }

            int errorsBefore = errors.Count;
            foreach (JProperty p in obj.Properties())
            {
                switch (p.Name)
                {
                    case "id":
                    case "kind":
                    case "stage":
                    case "target":
                        break;
                    default:
                        errors.Add($"{At(source, p)}: unknown property '{p.Name}'.");
                        break;
                }
            }

            string id = GetString(obj, "id", true, at, errors);
            string kind = GetString(obj, "kind", true, at, errors);
            string stage = GetString(obj, "stage", true, at, errors);
            string target = GetString(obj, "target", false, at, errors);

            return errors.Count == errorsBefore ? new StatRecord(id, kind, stage, target, at) : null;
        }

        private static string GetString(JObject obj, string name, bool required, string at, List<string> errors)
        {
            JToken t = obj[name];
            if (t == null || t.Type == JTokenType.Null)
            {
                if (required)
                    errors.Add($"{at}: missing '{name}'.");
                return null;
            }
            if (t.Type != JTokenType.String)
            {
                errors.Add($"{at}: '{name}' must be a string.");
                return null;
            }
            return (string)t;
        }

        private static JToken Parse(string json)
        {
            // DateParseHandling.None keeps date-like strings as plain strings.
            using (var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None })
            {
                // Explicit settings: with none, a leading comment is returned as the root.
                var settings = new JsonLoadSettings
                {
                    CommentHandling = CommentHandling.Ignore,
                    LineInfoHandling = LineInfoHandling.Load,
                };
                JToken root = JToken.ReadFrom(reader, settings);
                while (reader.Read())
                {
                    if (reader.TokenType != JsonToken.Comment)
                        throw new JsonReaderException($"Unexpected content after the root value at line {reader.LineNumber}.");
                }
                return root;
            }
        }

        private static string At(string source, JToken token)
        {
            return token is IJsonLineInfo info && info.HasLineInfo()
                ? $"{source}:{info.LineNumber}"
                : source;
        }
    }
}