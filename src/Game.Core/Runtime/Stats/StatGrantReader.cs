using System;
using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Core.Stats
{
    /// <summary>
    /// Reads stat grants and checks them against a built <see cref="StatRegistry"/>,
    /// using the same rules as <see cref="StatCollection"/> so applying them never fails.
    /// </summary>
    /// <remarks>
    /// Grant shapes:
    /// <code>
    /// { "stat": "maximum_life", "value": 50 }
    /// { "stat": "physical_damage", "min": 2, "max": 5 }
    /// { "stat": "maximum_life", "value": 1, "per": { "stat": "strength", "amount": 2 } }
    /// </code>
    /// Range stats take min and max; every other kind takes value. A per grant reads a flat
    /// stat from an earlier stage and can't add to a flag or a range. Local stats (item
    /// values) never take part in a per grant, and only arrays read for items accept them.
    /// Skill stats (<see cref="StatDefinition.IsSkillStat"/>) are accepted only by arrays read for
    /// skills, as a granted stat or as a per stat.
    /// </remarks>
    public static class StatGrantReader
    {
        /// <summary>
        /// Reads a file shaped <c>{ "grants": [ ... ] }</c>. Bad grants are skipped and their
        /// errors added to <paramref name="errors"/>; good grants are returned. Grants files go
        /// into a character's stats, so local stats are refused.
        /// </summary>
        public static List<StatGrant> ReadFile(string json, string source, StatRegistry stats, List<string> errors)
        {
            if (json == null)
                throw new ArgumentNullException(nameof(json));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            if (errors == null)
                throw new ArgumentNullException(nameof(errors));

            if (!DataJson.TryParse(json, source, errors, out JToken root))
                return new List<StatGrant>();

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(source, root)}: root must be an object with a 'grants' array.");
                return new List<StatGrant>();
            }

            foreach (JProperty p in obj.Properties())
            {
                if (p.Name != "grants")
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }

            if (!(obj["grants"] is JArray grants))
            {
                errors.Add($"{DataJson.At(source, obj)}: 'grants' must be an array.");
                return new List<StatGrant>();
            }

            return ReadArray(grants, source, stats, errors, allowLocal: false);
        }

        /// <summary>
        /// Reads an array of grants (for data rows that embed one, like passives and item implicits).
        /// <paramref name="allowLocal"/> is true only for grants that belong to an item;
        /// <paramref name="allowSkill"/> only for grants that belong to a skill.
        /// </summary>
        internal static List<StatGrant> ReadArray(JArray array, string source, StatRegistry stats, List<string> errors,
                                                  bool allowLocal, bool allowSkill = false)
        {
            var result = new List<StatGrant>(array.Count);
            foreach (JToken token in array)
            {
                StatGrant? grant = ReadGrant(token, source, stats, allowLocal, allowSkill, errors, NoExtraProperties);
                if (grant.HasValue)
                    result.Add(grant.Value);
            }
            return result;
        }

        /// <summary>
        /// Reads one grant, for readers that put their own keys on a grant object (a monster grant's "scale").
        /// <paramref name="extraProperties"/> are allowed on the object and ignored here; the caller reads them.
        /// Returns null (with errors added) for a bad grant.
        /// </summary>
        internal static StatGrant? ReadOne(JToken token, string source, StatRegistry stats, List<string> errors,
                                           bool allowLocal, bool allowSkill, params string[] extraProperties)
        {
            if (token == null)
                throw new ArgumentNullException(nameof(token));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            if (errors == null)
                throw new ArgumentNullException(nameof(errors));
            return ReadGrant(token, source, stats, allowLocal, allowSkill, errors, extraProperties ?? NoExtraProperties);
        }

        private static readonly string[] NoExtraProperties = Array.Empty<string>();
        private static readonly string[] GrantProperties = { "stat", "value", "min", "max", "per" };

        private static StatGrant? ReadGrant(JToken token, string source, StatRegistry stats, bool allowLocal,
                                            bool allowSkill, List<string> errors, string[] extraProperties)
        {
            string at = DataJson.At(source, token);
            if (!(token is JObject obj))
            {
                errors.Add($"{at}: each grant must be an object.");
                return null;
            }

            int errorsBefore = errors.Count;
            if (extraProperties.Length == 0)
                CheckProperties(obj, source, errors, GrantProperties);
            else
            {
                var allowed = new string[GrantProperties.Length + extraProperties.Length];
                GrantProperties.CopyTo(allowed, 0);
                extraProperties.CopyTo(allowed, GrantProperties.Length);
                CheckProperties(obj, source, errors, allowed);
            }

            StatDefinition def = GetStat(obj, "stat", at, stats, errors);
            float? value = GetNumber(obj, "value", at, errors);
            float? min = GetNumber(obj, "min", at, errors);
            float? max = GetNumber(obj, "max", at, errors);
            JToken perToken = obj["per"];
            bool hasPer = perToken != null && perToken.Type != JTokenType.Null;

            if (errors.Count > errorsBefore || def == null)
                return null;

            string id = def.Id;

            if (def.IsLocal && !allowLocal)
            {
                errors.Add($"{at}: '{id}' is a local stat; only items can grant it.");
                return null;
            }

            if (def.IsSkillStat && !allowSkill)
            {
                errors.Add($"{at}: '{id}' is a skill stat; only skill data can grant it.");
                return null;
            }

            if (def.Kind == StatKind.Range)
            {
                if (value.HasValue || hasPer)
                {
                    errors.Add($"{at}: '{id}' is a range; give 'min' and 'max' (no 'value' or 'per').");
                    return null;
                }
                if (!min.HasValue || !max.HasValue)
                {
                    errors.Add($"{at}: '{id}' is a range; it needs both 'min' and 'max'.");
                    return null;
                }
                if (min.Value > max.Value)
                {
                    errors.Add($"{at}: '{id}': min {min.Value} is greater than max {max.Value}.");
                    return null;
                }
                return StatGrant.Range(def.Index, min.Value, max.Value);
            }

            if (min.HasValue || max.HasValue)
            {
                errors.Add($"{at}: '{id}' isn't a range; use 'value', not 'min'/'max'.");
                return null;
            }
            if (!value.HasValue)
            {
                errors.Add($"{at}: missing 'value'.");
                return null;
            }
            if (!hasPer)
                return StatGrant.Plain(def.Index, value.Value);

            return ReadPer(perToken, def, value.Value, source, stats, allowSkill, errors);
        }

        private static StatGrant? ReadPer(JToken perToken, StatDefinition target, float value,
                                          string source, StatRegistry stats, bool allowSkill, List<string> errors)
        {
            string at = DataJson.At(source, perToken);
            if (!(perToken is JObject per))
            {
                errors.Add($"{at}: 'per' must be an object with 'stat' and 'amount'.");
                return null;
            }

            int errorsBefore = errors.Count;
            CheckProperties(per, source, errors, "stat", "amount");
            StatDefinition perStat = GetStat(per, "stat", at, stats, errors);
            float? amount = GetNumber(per, "amount", at, errors);
            if (errors.Count > errorsBefore || perStat == null)
                return null;

            if (!amount.HasValue)
                errors.Add($"{at}: 'per' is missing 'amount'.");
            else if (amount.Value <= 0f)
                errors.Add($"{at}: 'per' amount must be greater than 0.");
            if (target.Kind == StatKind.Flag || target.Kind == StatKind.Range)
                errors.Add($"{at}: per grants can't add to '{target.Id}' ({target.Kind}).");
            if (perStat.Kind != StatKind.Flat)
                errors.Add($"{at}: per stat '{perStat.Id}' must be a flat stat.");
            if (target.IsLocal || perStat.IsLocal)
                errors.Add($"{at}: per grants can't use local stats (item values don't depend on the character).");
            if (perStat.IsSkillStat && !allowSkill)
                errors.Add($"{at}: per stat '{perStat.Id}' is a skill stat; only skill data can use it.");
            if (perStat.Stage >= target.Stage)
                errors.Add($"{at}: per stat '{perStat.Id}' ({perStat.Stage}) must be in a stage before '{target.Id}' ({target.Stage}).");

            if (errors.Count > errorsBefore)
                return null;
            return StatGrant.Per(target.Index, value, perStat.Index, amount.Value);
        }

        private static void CheckProperties(JObject obj, string source, List<string> errors, params string[] allowed)
        {
            foreach (JProperty p in obj.Properties())
            {
                if (Array.IndexOf(allowed, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }
        }

        private static StatDefinition GetStat(JObject obj, string name, string at, StatRegistry stats, List<string> errors)
        {
            JToken t = obj[name];
            if (t == null || t.Type == JTokenType.Null)
            {
                errors.Add($"{at}: missing '{name}'.");
                return null;
            }
            if (t.Type != JTokenType.String)
            {
                errors.Add($"{at}: '{name}' must be a string.");
                return null;
            }
            string id = (string)t;
            if (!stats.TryGetIndex(id, out int index))
            {
                errors.Add($"{at}: unknown stat '{id}'.");
                return null;
            }
            return stats[index];
        }

        private static float? GetNumber(JObject obj, string name, string at, List<string> errors)
        {
            JToken t = obj[name];
            if (t == null || t.Type == JTokenType.Null)
                return null;
            if (t.Type != JTokenType.Integer && t.Type != JTokenType.Float)
            {
                errors.Add($"{at}: '{name}' must be a number.");
                return null;
            }
            float f = (float)(double)t;
            if (float.IsNaN(f) || float.IsInfinity(f))
            {
                errors.Add($"{at}: '{name}' must be a finite number.");
                return null;
            }
            return f;
        }
    }
}