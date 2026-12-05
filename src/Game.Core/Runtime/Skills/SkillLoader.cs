using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using Newtonsoft.Json.Linq;

namespace Game.Core.Skills
{
    /// <summary>
    /// Loads skills from files shaped like
    /// <code>
    /// { "skills": [
    ///     { "id": "heavy_strike", "tags": ["attack", "melee", "physical"],
    ///       "delivery": { "type": "melee", "range": 1.8, "arc_degrees": 100 },
    ///       "weapon_tags": ["melee_weapon"],
    ///       "stats": [],
    ///       "levels": [ { "level": 1, "stats": [ { "stat": "damage_effectiveness", "value": 150 } ] } ] } ] }
    /// </code>
    /// "tags" are skill tags (data/tags) and must include exactly one of "attack" and "spell", which makes
    /// the skill an attack or a spell. "delivery" is an object with a "type" and that type's numbers (world units and
    /// seconds, each finite and above 0): melee has "range" and "arc_degrees" (at most 360), and optionally "max_targets"
    /// (a whole number, 1 or more, default 1: how many targets one swing hits, closest first); projectile has "speed",
    /// "radius" and "max_distance". The other type's numbers are refused. "weapon_tags" (attacks only,
    /// required for them) are item tags; the weapon needs at least one. "stats" (optional) are constant
    /// stats; "levels" is the level table, numbered 1, 2, 3... in order, each row with its own "stats".
    /// Stats use the usual grant shapes; local stats are refused, skill stats are allowed, and a stat
    /// may appear only once across the constant stats and any one row. "release_fraction" (optional, above 0, at most 1)
    /// is when in a use the skill releases (the projectile leaves, the swing lands), as a fraction of the use time;
    /// without it the combat rules' default ("skill_use.release_fraction") applies.
    /// Skills are in ordinal id order. No files give an empty registry. Reports every error from every file at once.
    /// </summary>
    public static class SkillLoader
    {
        private const string Domain = "Skill";
        public const string AttackTag = "attack";
        public const string SpellTag = "spell";

        private static readonly string[] SkillProperties = { "id", "tags", "delivery", "weapon_tags", "stats", "levels", "release_fraction" };
        private static readonly string[] LevelProperties = { "level", "stats" };
        private static readonly string[] MeleeProperties = { "type", "range", "arc_degrees", "max_targets" };
        private static readonly string[] ProjectileProperties = { "type", "speed", "radius", "max_distance" };

        public static SkillRegistry Load(IEnumerable<DataFile> files, StatRegistry stats, TagRegistry skillTags, TagRegistry itemTags)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            if (skillTags == null)
                throw new ArgumentNullException(nameof(skillTags));
            if (itemTags == null)
                throw new ArgumentNullException(nameof(itemTags));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var ctx = new Context
            {
                Stats = stats,
                SkillTags = skillTags,
                ItemTags = itemTags,
                Errors = new List<string>(),
                Parsed = new List<Parsed>(),
                FirstSource = new Dictionary<string, string>(StringComparer.Ordinal),
            };

            foreach (DataFile file in sorted)
                ReadFile(file, ctx);

            if (ctx.Errors.Count > 0)
                throw new DataLoadException(Domain, ctx.Errors);

            ctx.Parsed.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var skills = new SkillDefinition[ctx.Parsed.Count];
            for (int i = 0; i < skills.Length; i++)
            {
                Parsed p = ctx.Parsed[i];
                skills[i] = new SkillDefinition(i, p.Id, p.Tags, p.Kind, p.Shape, p.WeaponTags, p.Constant, p.Levels, p.ReleaseFraction);
            }
            return new SkillRegistry(skills);
        }

        private sealed class Context
        {
            public StatRegistry Stats;
            public TagRegistry SkillTags;
            public TagRegistry ItemTags;
            public List<string> Errors;
            public List<Parsed> Parsed;
            public Dictionary<string, string> FirstSource;
        }

        private sealed class Parsed
        {
            public string Id;
            public TagSet Tags;
            public SkillKind Kind;
            public DeliveryShape Shape;
            public TagSet WeaponTags;
            public StatGrant[] Constant;
            public SkillLevel[] Levels;
            public double ReleaseFraction;
        }

        private static void ReadFile(DataFile file, Context ctx)
        {
            List<string> errors = ctx.Errors;
            if (!DataJson.TryParse(file.Text, file.Path, errors, out JToken root))
                return;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(file.Path, root)}: root must be an object with a 'skills' array.");
                return;
            }

            foreach (JProperty p in obj.Properties())
            {
                if (p.Name != "skills")
                    errors.Add($"{DataJson.At(file.Path, p)}: unknown property '{p.Name}'.");
            }

            if (!(obj["skills"] is JArray skills))
            {
                errors.Add($"{DataJson.At(file.Path, obj)}: 'skills' must be an array.");
                return;
            }

            foreach (JToken entry in skills)
                ReadSkill(entry, file.Path, ctx);
        }

        private static void ReadSkill(JToken entry, string source, Context ctx)
        {
            List<string> errors = ctx.Errors;
            string at = DataJson.At(source, entry);
            if (!(entry is JObject obj))
            {
                errors.Add($"{at}: each skill must be an object with 'id', 'tags', 'delivery' and 'levels'.");
                return;
            }

            int errorsBefore = errors.Count;
            CheckProperties(obj, SkillProperties, source, errors);

            string id = null;
            JToken idToken = obj["id"];
            if (idToken == null || idToken.Type != JTokenType.String)
                errors.Add($"{at}: missing 'id' (a string).");
            else if (!DataIds.IsValid((string)idToken))
                errors.Add($"{at}: invalid skill id '{(string)idToken}' (use lowercase letters, digits and '_').");
            else if (ctx.FirstSource.TryGetValue((string)idToken, out string first))
                errors.Add($"{at}: duplicate skill '{(string)idToken}' (first defined in {first}).");
            else
            {
                id = (string)idToken;
                ctx.FirstSource.Add(id, at);
            }

            string name = $"skill '{id ?? "?"}'";
            TagSet tags = ReadTags(obj, "tags", ctx.SkillTags, "skill tag", required: true, at, name, errors);
            SkillKind? kind = ReadKind(tags, !tags.IsEmpty, ctx.SkillTags, at, name, errors);
            DeliveryShape shape = ReadDelivery(obj, source, at, name, errors);

            // Weapon tags are checked only once the kind is known; otherwise the tags error says it all.
            TagSet weaponTags = TagSet.Empty;
            bool hasWeaponTags = obj["weapon_tags"] != null && obj["weapon_tags"].Type != JTokenType.Null;
            if (kind == SkillKind.Spell && hasWeaponTags)
                errors.Add($"{at}: {name}: 'weapon_tags' are for attacks; a spell doesn't use a weapon.");
            else if (kind == SkillKind.Attack)
                weaponTags = ReadTags(obj, "weapon_tags", ctx.ItemTags, "item tag", required: true, at, name, errors);

            StatGrant[] constant = ReadGrants(obj["stats"], required: false, source, at, $"{name}: 'stats'", ctx);
            CheckNoRepeats(constant, null, at, name, ctx.Stats, errors);
            SkillLevel[] levels = ReadLevels(obj, source, at, name, constant, ctx);
            double releaseFraction = ReadReleaseFraction(obj["release_fraction"], at, name, errors);

            if (errors.Count == errorsBefore)
            {
                ctx.Parsed.Add(new Parsed
                {
                    Id = id, Tags = tags, Kind = kind.Value, Shape = shape, WeaponTags = weaponTags,
                    Constant = constant, Levels = levels, ReleaseFraction = releaseFraction,
                });
            }
        }

        /// <summary>Optional; 0 when absent (the combat rules' default applies), otherwise a number above 0, at most 1.</summary>
        private static double ReadReleaseFraction(JToken t, string at, string name, List<string> errors)
        {
            if (t == null || t.Type == JTokenType.Null)
                return 0.0;
            double value = t.Type == JTokenType.Integer || t.Type == JTokenType.Float ? (double)t : double.NaN;
            if (!(value > 0.0 && value <= 1.0))
            {
                errors.Add($"{at}: {name}: 'release_fraction' must be a number above 0 and at most 1 (leave it out to use the default).");
                return 0.0;
            }
            return value;
        }

        /// <summary>A non-empty array of tag ids from a registry, without repeats.</summary>
        private static TagSet ReadTags(JObject obj, string field, TagRegistry registry, string what, bool required,
                                       string at, string name, List<string> errors)
        {
            JToken t = obj[field];
            if (t == null || t.Type == JTokenType.Null)
            {
                if (required)
                    errors.Add($"{at}: {name}: missing '{field}' (a non-empty array of {what}s).");
                return TagSet.Empty;
            }
            if (!(t is JArray array) || array.Count == 0)
            {
                errors.Add($"{at}: {name}: '{field}' must be a non-empty array of {what}s.");
                return TagSet.Empty;
            }

            TagSet set = TagSet.Empty;
            foreach (JToken item in array)
            {
                if (item.Type != JTokenType.String)
                {
                    errors.Add($"{at}: {name}: '{field}' must be a non-empty array of {what}s.");
                    continue;
                }
                string tag = (string)item;
                if (!registry.TryGetIndex(tag, out int index))
                    errors.Add($"{at}: {name}: unknown {what} '{tag}' in '{field}'.");
                else if (set.Contains(index))
                    errors.Add($"{at}: {name}: {what} '{tag}' is listed twice in '{field}'.");
                else
                    set = set.With(index);
            }
            return set;
        }

        /// <summary>Attack or spell from the tags; null (and an error, if the tags were given) unless exactly one is there.</summary>
        private static SkillKind? ReadKind(TagSet tags, bool tagsGiven, TagRegistry skillTags, string at, string name,
                                           List<string> errors)
        {
            bool attack = skillTags.TryGetIndex(AttackTag, out int a) && tags.Contains(a);
            bool spell = skillTags.TryGetIndex(SpellTag, out int s) && tags.Contains(s);
            if (attack != spell)
                return attack ? SkillKind.Attack : SkillKind.Spell;
            if (tagsGiven)
                errors.Add($"{at}: {name}: 'tags' must include exactly one of '{AttackTag}' and '{SpellTag}'.");
            return null;
        }

        /// <summary>The delivery object: a type and exactly that type's numbers. A default shape (and errors) if it's bad.</summary>
        private static DeliveryShape ReadDelivery(JObject obj, string source, string at, string name, List<string> errors)
        {
            if (!(obj["delivery"] is JObject delivery))
            {
                errors.Add($"{at}: {name}: 'delivery' must be an object with a 'type' (\"melee\" or \"projectile\") and that type's numbers.");
                return default;
            }

            JToken typeToken = delivery["type"];
            string type = typeToken != null && typeToken.Type == JTokenType.String ? (string)typeToken : null;
            bool melee = type == "melee";
            if (!melee && type != "projectile")
            {
                errors.Add($"{at}: {name}: 'delivery.type' must be \"melee\" or \"projectile\".");
                return default;
            }

            string[] allowed = melee ? MeleeProperties : ProjectileProperties;
            string[] other = melee ? ProjectileProperties : MeleeProperties;
            int errorsBefore = errors.Count;
            foreach (JProperty p in delivery.Properties())
            {
                if (Array.IndexOf(allowed, p.Name) >= 0)
                    continue;
                errors.Add(Array.IndexOf(other, p.Name) >= 0
                    ? $"{DataJson.At(source, p)}: {name}: '{p.Name}' is for {(melee ? "projectile" : "melee")} delivery, not {type}."
                    : $"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }

            if (melee)
            {
                double range = DeliveryNumber(delivery, "range", at, name, errors);
                double arc = DeliveryNumber(delivery, "arc_degrees", at, name, errors);
                int maxTargets = MaxTargets(delivery["max_targets"], at, name, errors);
                if (errors.Count > errorsBefore)
                    return default;
                if (!(arc <= 360.0))
                {
                    errors.Add($"{at}: {name}: 'delivery.arc_degrees' must be at most 360.");
                    return default;
                }
                return DeliveryShape.Melee(range, arc, maxTargets);
            }

            double speed = DeliveryNumber(delivery, "speed", at, name, errors);
            double radius = DeliveryNumber(delivery, "radius", at, name, errors);
            double maxDistance = DeliveryNumber(delivery, "max_distance", at, name, errors);
            return errors.Count > errorsBefore ? default : DeliveryShape.Projectile(speed, radius, maxDistance);
        }

        /// <summary>Optional melee "max_targets": a whole number, 1 or more; 1 when absent.</summary>
        private static int MaxTargets(JToken t, string at, string name, List<string> errors)
        {
            if (t == null || t.Type == JTokenType.Null)
                return 1;
            if (t.Type == JTokenType.Integer)
            {
                long value = (long)t;
                if (value >= 1 && value <= int.MaxValue)
                    return (int)value;
            }
            errors.Add($"{at}: {name}: 'delivery.max_targets' must be a whole number, 1 or more (leave it out for 1).");
            return 1;
        }

        /// <summary>A required delivery number, finite and above 0; 0 (and an error) otherwise.</summary>
        private static double DeliveryNumber(JObject delivery, string field, string at, string name, List<string> errors)
        {
            JToken t = delivery[field];
            if (t == null || t.Type == JTokenType.Null)
            {
                errors.Add($"{at}: {name}: 'delivery' is missing '{field}'.");
                return 0.0;
            }
            double value = t.Type == JTokenType.Integer || t.Type == JTokenType.Float ? (double)t : double.NaN;
            if (!(value > 0.0) || double.IsInfinity(value))
            {
                errors.Add($"{at}: {name}: 'delivery.{field}' must be a finite number greater than 0.");
                return 0.0;
            }
            return value;
        }

        private static SkillLevel[] ReadLevels(JObject obj, string source, string at, string name, StatGrant[] constant,
                                               Context ctx)
        {
            List<string> errors = ctx.Errors;
            if (!(obj["levels"] is JArray array) || array.Count == 0)
            {
                errors.Add($"{at}: {name}: 'levels' must be a non-empty array of level rows.");
                return Array.Empty<SkillLevel>();
            }

            var levels = new List<SkillLevel>(array.Count);
            for (int i = 0; i < array.Count; i++)
            {
                JToken entry = array[i];
                string rowAt = DataJson.At(source, entry);
                int expected = i + 1;
                if (!(entry is JObject row))
                {
                    errors.Add($"{rowAt}: {name}: each level must be an object with 'level' and 'stats'.");
                    continue;
                }
                CheckProperties(row, LevelProperties, source, errors);

                JToken levelToken = row["level"];
                if (!(levelToken is JValue v && v.Value is long level))
                    errors.Add($"{rowAt}: {name}: level row {expected} is missing 'level' (a whole number).");
                else if (level != expected)
                    errors.Add($"{rowAt}: {name}: levels must be numbered 1, 2, 3... in order; expected {expected}, got {level}.");

                string rowName = $"{name}: level {expected}";
                StatGrant[] grants = ReadGrants(row["stats"], required: true, source, rowAt, rowName + ": 'stats'", ctx);
                CheckNoRepeats(constant, grants, rowAt, rowName, ctx.Stats, errors);
                levels.Add(new SkillLevel(expected, grants));
            }
            return levels.ToArray();
        }

        private static StatGrant[] ReadGrants(JToken t, bool required, string source, string at, string what, Context ctx)
        {
            if (t == null || t.Type == JTokenType.Null)
            {
                if (required)
                    ctx.Errors.Add($"{at}: {what} is missing (an array of grants, which may be empty).");
                return Array.Empty<StatGrant>();
            }
            if (!(t is JArray array))
            {
                ctx.Errors.Add($"{at}: {what} must be an array of grants.");
                return Array.Empty<StatGrant>();
            }
            // Skill data is where skill stats belong; local stats stay on items.
            return StatGrantReader.ReadArray(array, source, ctx.Stats, ctx.Errors, allowLocal: false, allowSkill: true).ToArray();
        }

        /// <summary>A stat may appear once across the constant stats and one row (or once in the constant stats).</summary>
        private static void CheckNoRepeats(StatGrant[] constant, StatGrant[] row, string at, string name, StatRegistry stats,
                                           List<string> errors)
        {
            var seen = new HashSet<int>();
            var reported = new HashSet<int>();
            foreach (StatGrant g in constant)
            {
                if (!seen.Add(g.StatIndex) && row == null && reported.Add(g.StatIndex))
                    errors.Add($"{at}: {name}: '{stats[g.StatIndex].Id}' is listed twice in 'stats'.");
            }
            if (row == null)
                return;

            var inRow = new HashSet<int>();
            foreach (StatGrant g in row)
            {
                string id = stats[g.StatIndex].Id;
                if (!inRow.Add(g.StatIndex))
                {
                    if (reported.Add(g.StatIndex))
                        errors.Add($"{at}: {name}: '{id}' is listed twice in this level.");
                }
                else if (seen.Contains(g.StatIndex) && reported.Add(g.StatIndex))
                {
                    errors.Add($"{at}: {name}: '{id}' is in both the constant 'stats' and this level.");
                }
            }
        }

        private static void CheckProperties(JObject obj, string[] allowed, string source, List<string> errors)
        {
            foreach (JProperty p in obj.Properties())
            {
                if (Array.IndexOf(allowed, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }
        }
    }
}
