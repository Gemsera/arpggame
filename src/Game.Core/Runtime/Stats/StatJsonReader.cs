using System;
using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Core.Stats
{
    /// <summary>
    /// Pass 1 for stats: reads one stat file into raw records. Checks only the
    /// file's shape (objects, property names, value types); kind, stage, target
    /// and tag values are validated by <see cref="StatRegistryBuilder"/>.
    /// </summary>
    /// <remarks>
    /// File shape:
    /// <code>
    /// { "stats": [ { "id": "projectile_damage_increased_percent", "kind": "increased",
    ///                "stage": "offence", "target": "damage", "requires": ["projectile"] } ] }
    /// </code>
    /// "target" and "requires" are optional; "target" is one stat ID or an array of them
    /// (e.g. ["fire_damage", "cold_damage"]). "local" (true or false, default false) marks
    /// a stat that stays on its item; "global_target" names the character stat a local
    /// flat or range stat becomes, e.g.
    /// <c>{ "id": "local_armour", "kind": "flat", "stage": "defences", "local": true, "global_target": "armour" }</c>.
    /// "decimals" (a whole number, default 0) is how many decimals a flat or range stat's
    /// final value keeps, local (item properties) or global (compiled character stats);
    /// values are rounded down. "display_decimals" (a whole number, 0 to "decimals", default "decimals") is how
    /// many decimals displays show. "skill" (true or false, default false) marks a stat only skill data
    /// may grant, e.g. <c>{ "id": "damage_effectiveness", "kind": "flat", "stage": "offence", "skill": true }</c>.
    /// "description" (optional, a non-empty string) documents the stat for people: the dev sheet shows it on hover,
    /// and a data editor can later. The game ignores it.
    /// Each record's Source is "file:line", so builder errors point at the entry.
    /// </remarks>
    public static class StatJsonReader
    {
        private const string Domain = "Stat";

        /// <summary>Reads a whole file; throws one exception listing every error.</summary>
        public static IReadOnlyList<StatRecord> Read(string json, string source)
        {
            var errors = new List<string>();
            List<StatRecord> records = Read(json, source, errors);
            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);
            return records;
        }

        /// <summary>
        /// Reads what it can: bad entries are skipped and their errors added to
        /// <paramref name="errors"/>; good entries are returned. Invalid JSON returns none.
        /// </summary>
        public static List<StatRecord> Read(string json, string source, List<string> errors)
        {
            if (json == null)
                throw new ArgumentNullException(nameof(json));
            if (errors == null)
                throw new ArgumentNullException(nameof(errors));

            var records = new List<StatRecord>();

            if (!DataJson.TryParse(json, source, errors, out JToken root))
                return records;

            if (!(root is JObject rootObj))
            {
                errors.Add($"{DataJson.At(source, root)}: root must be an object with a 'stats' array.");
                return records;
            }

            foreach (JProperty p in rootObj.Properties())
            {
                if (p.Name != "stats")
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }

            if (!(rootObj["stats"] is JArray stats))
            {
                errors.Add($"{DataJson.At(source, rootObj)}: 'stats' must be an array.");
                return records;
            }

            foreach (JToken entry in stats)
            {
                StatRecord record = ReadEntry(entry, source, errors);
                if (record != null)
                    records.Add(record);
            }

            return records;
        }

        private static StatRecord ReadEntry(JToken entry, string source, List<string> errors)
        {
            string at = DataJson.At(source, entry);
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
                    case "requires":
                    case "local":
                    case "global_target":
                    case "decimals":
                    case "skill":
                    case "display_decimals":
                    case "description":
                        break;
                    default:
                        errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
                        break;
                }
            }

            string id = GetString(obj, "id", true, at, errors);
            string kind = GetString(obj, "kind", true, at, errors);
            string stage = GetString(obj, "stage", true, at, errors);
            List<string> targets = GetStringOrArray(obj, "target", at, errors);
            List<string> requires = GetStringArray(obj, "requires", at, errors);
            bool isLocal = GetBool(obj, "local", at, errors);
            string globalTarget = GetString(obj, "global_target", false, at, errors);
            int? decimals = GetInt(obj, "decimals", at, errors);
            bool isSkillStat = GetBool(obj, "skill", at, errors);
            int? displayDecimals = GetInt(obj, "display_decimals", at, errors);
            string description = GetString(obj, "description", false, at, errors);
            if (description != null && description.Trim().Length == 0)
                errors.Add($"{at}: 'description' must not be empty; leave it out instead.");

            return errors.Count == errorsBefore
                ? StatRecord.WithTargets(id, kind, stage, targets, requires, at, isLocal, globalTarget, decimals, isSkillStat,
                                         displayDecimals, description)
                : null;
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

        /// <summary>Optional whole number; null if absent. Its range is checked by the builder.</summary>
        private static int? GetInt(JObject obj, string name, string at, List<string> errors)
        {
            JToken t = obj[name];
            if (t == null || t.Type == JTokenType.Null)
                return null;
            if (t.Type != JTokenType.Integer || (long)t < int.MinValue || (long)t > int.MaxValue)
            {
                errors.Add($"{at}: '{name}' must be a whole number.");
                return null;
            }
            return (int)(long)t;
        }

        /// <summary>Optional true or false; false if absent.</summary>
        private static bool GetBool(JObject obj, string name, string at, List<string> errors)
        {
            JToken t = obj[name];
            if (t == null || t.Type == JTokenType.Null)
                return false;
            if (t.Type != JTokenType.Boolean)
            {
                errors.Add($"{at}: '{name}' must be true or false.");
                return false;
            }
            return (bool)t;
        }

        /// <summary>Optional string or array of strings; null if absent.</summary>
        private static List<string> GetStringOrArray(JObject obj, string name, string at, List<string> errors)
        {
            JToken t = obj[name];
            if (t == null || t.Type == JTokenType.Null)
                return null;
            if (t.Type == JTokenType.String)
                return new List<string> { (string)t };

            if (t is JArray array)
            {
                var values = new List<string>(array.Count);
                foreach (JToken item in array)
                {
                    if (item.Type != JTokenType.String)
                    {
                        values = null;
                        break;
                    }
                    values.Add((string)item);
                }
                if (values != null)
                    return values;
            }

            errors.Add($"{at}: '{name}' must be a string or an array of strings.");
            return null;
        }

        /// <summary>Optional array of strings; null if absent.</summary>
        private static List<string> GetStringArray(JObject obj, string name, string at, List<string> errors)
        {
            JToken t = obj[name];
            if (t == null || t.Type == JTokenType.Null)
                return null;

            if (!(t is JArray array))
            {
                errors.Add($"{at}: '{name}' must be an array of strings.");
                return null;
            }

            var values = new List<string>(array.Count);
            foreach (JToken item in array)
            {
                if (item.Type != JTokenType.String)
                {
                    errors.Add($"{at}: '{name}' must be an array of strings.");
                    return null;
                }
                values.Add((string)item);
            }
            return values;
        }
    }
}