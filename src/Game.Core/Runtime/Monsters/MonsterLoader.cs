using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Skills;
using Game.Core.Stats;
using Newtonsoft.Json.Linq;

namespace Game.Core.Monsters
{
    /// <summary>
    /// Loads monster types from files shaped like
    /// <code>
    /// { "monsters": [
    ///     { "id": "zombie",
    ///       "stats": [ { "stat": "maximum_life", "value": 60, "scale": "life" }, { "stat": "cold_resistance", "value": 20 } ],
    ///       "attack": { "weapon_tags": ["melee_weapon"], "damage": { "physical": [4, 7] },
    ///                   "attack_speed": 1.2, "critical_chance": 5 },
    ///       "skills": [ { "skill": "heavy_strike", "level": 1 } ],
    ///       "aggro_radius": 12, "deaggro_radius": 30, "body_radius": 0.6, "gib_set": "flesh" } ] }
    /// </code>
    /// "stats" (optional) are grants; each may "scale" by a level table column. Local and skill stats are refused.
    /// "attack" (optional) is the base its attack skills use instead of a weapon: "weapon_tags" are the item tags it
    /// counts as having; "damage" maps damage types (physical, fire, cold, lightning, chaos) to [min, max], at least one
    /// dealing damage; "attack_speed" is greater than 0 and "critical_chance" 0 or more. Its damage scales by the level
    /// table's damage column. "skills" (optional) are skills at a level the skill has, each once; an attack skill
    /// needs an "attack" with one of the skill's weapon tags. "aggro_radius" (optional, world units, finite and above 0)
    /// is how close a player must come before the monster notices them; without it the monster never does (a training
    /// dummy). How close it attacks from is its skill's reach, not a monster number. "deaggro_radius" (optional, world
    /// units, finite, at least the aggro radius, only with an aggro radius) is how far a target can get before the
    /// monster gives up; without it the combat rules' default applies (aggro radius × "deaggro_multiplier").
    /// "body_radius" (optional, world units, finite, above 0) is the radius of its body, what hits test against; without
    /// it the combat rules' "bodies.default_radius" applies. "gib_set"
    /// (optional) names one of
    /// data/death_effects' gib sets, which picks the material burst it dies with; without it the monster uses the
    /// default gib set (-1 when there's no death effect table).
    /// Monsters need a level table (data/monster_levels). Monsters are in ordinal id order. No files give an empty
    /// registry. Reports every error from every file at once.
    /// </summary>
    public static class MonsterLoader
    {
        private const string Domain = "Monster";

        private static readonly string[] MonsterProperties = { "id", "stats", "attack", "skills", "aggro_radius", "deaggro_radius", "body_radius", "gib_set" };
        private static readonly string[] AttackProperties = { "weapon_tags", "damage", "attack_speed", "critical_chance" };
        private static readonly string[] SkillProperties = { "skill", "level" };

        /// <summary>Loads without death effects: a monster may not name a gib set, and gets -1.</summary>
        public static MonsterRegistry Load(IEnumerable<DataFile> files, StatRegistry stats, SkillRegistry skills,
                                           TagRegistry itemTags, MonsterLevelTable levels)
            => Load(files, stats, skills, itemTags, levels, DeathEffectTable.Empty);

        public static MonsterRegistry Load(IEnumerable<DataFile> files, StatRegistry stats, SkillRegistry skills,
                                           TagRegistry itemTags, MonsterLevelTable levels, DeathEffectTable deathEffects)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            if (skills == null)
                throw new ArgumentNullException(nameof(skills));
            if (itemTags == null)
                throw new ArgumentNullException(nameof(itemTags));
            if (levels == null)
                throw new ArgumentNullException(nameof(levels));
            if (deathEffects == null)
                throw new ArgumentNullException(nameof(deathEffects));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var ctx = new Context
            {
                Stats = stats,
                Skills = skills,
                ItemTags = itemTags,
                Levels = levels,
                DeathEffects = deathEffects,
                Errors = new List<string>(),
                Parsed = new List<Parsed>(),
                FirstSource = new Dictionary<string, string>(StringComparer.Ordinal),
            };

            foreach (DataFile file in sorted)
                ReadFile(file, ctx);

            if (ctx.FirstSource.Count > 0 && levels.IsEmpty)
                ctx.Errors.Add("Monsters need a monster level table (data/monster_levels), and there isn't one.");

            if (ctx.Errors.Count > 0)
                throw new DataLoadException(Domain, ctx.Errors);

            ctx.Parsed.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var monsters = new MonsterDefinition[ctx.Parsed.Count];
            for (int i = 0; i < monsters.Length; i++)
            {
                Parsed p = ctx.Parsed[i];
                monsters[i] = new MonsterDefinition(i, p.Id, p.Grants, p.Attack, p.Skills, p.AggroRadius, p.GibSet, p.DeaggroRadius,
                                                     p.BodyRadius);
            }
            return new MonsterRegistry(monsters);
        }

        private sealed class Context
        {
            public StatRegistry Stats;
            public SkillRegistry Skills;
            public TagRegistry ItemTags;
            public MonsterLevelTable Levels;
            public DeathEffectTable DeathEffects;
            public List<string> Errors;
            public List<Parsed> Parsed;
            public Dictionary<string, string> FirstSource;
        }

        private sealed class Parsed
        {
            public string Id;
            public MonsterGrant[] Grants;
            public MonsterAttack Attack;
            public MonsterSkill[] Skills;
            public double AggroRadius;
            public double DeaggroRadius;
            public double BodyRadius;
            public int GibSet;
        }

        private static void ReadFile(DataFile file, Context ctx)
        {
            List<string> errors = ctx.Errors;
            if (!DataJson.TryParse(file.Text, file.Path, errors, out JToken root))
                return;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(file.Path, root)}: root must be an object with a 'monsters' array.");
                return;
            }
            MonsterData.CheckProperties(obj, new[] { "monsters" }, file.Path, errors);

            if (!(obj["monsters"] is JArray monsters))
            {
                errors.Add($"{DataJson.At(file.Path, obj)}: 'monsters' must be an array.");
                return;
            }

            foreach (JToken entry in monsters)
                ReadMonster(entry, file.Path, ctx);
        }

        private static void ReadMonster(JToken entry, string source, Context ctx)
        {
            List<string> errors = ctx.Errors;
            string at = DataJson.At(source, entry);
            if (!(entry is JObject obj))
            {
                errors.Add($"{at}: each monster must be an object with an 'id'.");
                return;
            }

            int errorsBefore = errors.Count;
            MonsterData.CheckProperties(obj, MonsterProperties, source, errors);

            string id = null;
            JToken idToken = obj["id"];
            if (idToken == null || idToken.Type != JTokenType.String)
                errors.Add($"{at}: missing 'id' (a string).");
            else if (!DataIds.IsValid((string)idToken))
                errors.Add($"{at}: invalid monster id '{(string)idToken}' (use lowercase letters, digits and '_').");
            else if (ctx.FirstSource.TryGetValue((string)idToken, out string first))
                errors.Add($"{at}: duplicate monster '{(string)idToken}' (first defined in {first}).");
            else
            {
                id = (string)idToken;
                ctx.FirstSource.Add(id, at);
            }
            string name = $"monster '{id ?? "?"}'";

            MonsterGrant[] grants = Array.Empty<MonsterGrant>();
            JToken statsToken = obj["stats"];
            if (statsToken != null && statsToken.Type != JTokenType.Null)
            {
                if (statsToken is JArray statsArray)
                    grants = MonsterGrant.ReadArray(statsArray, source, ctx.Stats, ctx.Levels, errors).ToArray();
                else
                    errors.Add($"{at}: {name}: 'stats' must be an array of grants.");
            }

            JToken attackToken = obj["attack"];
            bool hasAttack = attackToken != null && attackToken.Type != JTokenType.Null;
            MonsterAttack attack = hasAttack ? ReadAttack(attackToken, source, name, ctx) : null;

            MonsterSkill[] skills = ReadSkills(obj["skills"], source, at, name, hasAttack, attack, ctx);
            JToken aggroToken = obj["aggro_radius"];
            int errorsBeforeAggro = errors.Count;
            double aggroRadius = ReadAggroRadius(aggroToken, at, name, errors);
            bool hasAggroToken = aggroToken != null && aggroToken.Type != JTokenType.Null;
            bool aggroOk = errors.Count == errorsBeforeAggro;
            double deaggroRadius = ReadDeaggroRadius(obj["deaggro_radius"], at, name, hasAggroToken, aggroOk, aggroRadius, errors);
            double bodyRadius = ReadBodyRadius(obj["body_radius"], at, name, errors);
            int gibSet = ReadGibSet(obj["gib_set"], at, name, ctx.DeathEffects, errors);

            if (errors.Count == errorsBefore)
                ctx.Parsed.Add(new Parsed
                {
                    Id = id, Grants = grants, Attack = attack, Skills = skills,
                    AggroRadius = aggroRadius, DeaggroRadius = deaggroRadius, BodyRadius = bodyRadius, GibSet = gibSet,
                });
        }

        /// <summary>Optional; the table's default when absent. Must name one of the table's gib sets.</summary>
        private static int ReadGibSet(JToken t, string at, string name, DeathEffectTable table, List<string> errors)
        {
            if (t == null || t.Type == JTokenType.Null)
                return table.DefaultGibSet;
            if (t.Type != JTokenType.String)
            {
                errors.Add($"{at}: {name}: 'gib_set' must be a gib set id.");
                return -1;
            }
            string id = (string)t;
            if (table.IsEmpty)
            {
                errors.Add($"{at}: {name}: 'gib_set' is '{id}', but there's no death effect table (data/death_effects).");
                return -1;
            }
            if (!table.TryGetGibSet(id, out int index))
            {
                errors.Add($"{at}: {name}: unknown gib set '{id}' (gib sets: {string.Join(", ", table.GibSets)}).");
                return -1;
            }
            return index;
        }

        /// <summary>Optional; 0 when absent (never notices anyone), otherwise a finite number above 0.</summary>
        private static double ReadAggroRadius(JToken t, string at, string name, List<string> errors)
        {
            if (t == null || t.Type == JTokenType.Null)
                return 0.0;
            if (!MonsterData.TryGetNumber(t, out double radius) || !(radius > 0.0))
            {
                errors.Add($"{at}: {name}: 'aggro_radius' must be a finite number greater than 0 (leave it out for a monster that never notices anyone).");
                return 0.0;
            }
            return radius;
        }

        /// <summary>
        /// Optional; 0 when absent (the combat rules' default leash applies). Otherwise a finite number above 0, only on a
        /// monster with an aggro radius, and at least that radius. A bad aggro radius is reported on its own, without a
        /// second error here.
        /// </summary>
        private static double ReadDeaggroRadius(JToken t, string at, string name, bool hasAggro, bool aggroOk, double aggroRadius,
                                                List<string> errors)
        {
            if (t == null || t.Type == JTokenType.Null)
                return 0.0;
            if (!MonsterData.TryGetNumber(t, out double radius) || !(radius > 0.0))
            {
                errors.Add($"{at}: {name}: 'deaggro_radius' must be a finite number greater than 0.");
                return 0.0;
            }
            if (!hasAggro)
            {
                errors.Add($"{at}: {name}: 'deaggro_radius' needs an 'aggro_radius' (a monster that never notices anyone never drops a target).");
                return 0.0;
            }
            if (aggroOk && radius < aggroRadius)
            {
                errors.Add($"{at}: {name}: 'deaggro_radius' ({radius}) must be at least its 'aggro_radius' ({aggroRadius}).");
                return 0.0;
            }
            return radius;
        }

        /// <summary>Optional; 0 when absent (the combat rules' default applies), otherwise a finite number above 0.</summary>
        private static double ReadBodyRadius(JToken t, string at, string name, List<string> errors)
        {
            if (t == null || t.Type == JTokenType.Null)
                return 0.0;
            if (!MonsterData.TryGetNumber(t, out double radius) || !(radius > 0.0))
            {
                errors.Add($"{at}: {name}: 'body_radius' must be a finite number greater than 0 (leave it out for the default).");
                return 0.0;
            }
            return radius;
        }

        private static MonsterAttack ReadAttack(JToken token, string source, string name, Context ctx)
        {
            List<string> errors = ctx.Errors;
            string at = DataJson.At(source, token);
            if (!(token is JObject obj))
            {
                errors.Add($"{at}: {name}: 'attack' must be an object with 'weapon_tags', 'damage', 'attack_speed' and 'critical_chance'.");
                return null;
            }
            int errorsBefore = errors.Count;
            MonsterData.CheckProperties(obj, AttackProperties, source, errors);

            TagSet tags = ReadItemTags(obj, at, name, ctx);

            int types = DamageTypes.All.Count;
            var min = new double[types];
            var max = new double[types];
            if (!(obj["damage"] is JObject damage) || !damage.HasValues)
            {
                errors.Add($"{at}: {name}: 'attack' needs 'damage', a non-empty object of damage type → [min, max].");
            }
            else
            {
                bool dealsDamage = false;
                foreach (JProperty p in damage.Properties())
                {
                    string pAt = DataJson.At(source, p);
                    if (!TryParseDamageType(p.Name, out DamageType type))
                    {
                        errors.Add($"{pAt}: {name}: unknown damage type '{p.Name}' ({DamageTypeNames()}).");
                        continue;
                    }
                    if (!(p.Value is JArray pair) || pair.Count != 2
                        || !MonsterData.TryGetNumber(pair[0], out double lo) || !MonsterData.TryGetNumber(pair[1], out double hi)
                        || lo < 0.0 || hi < lo)
                    {
                        errors.Add($"{pAt}: {name}: '{p.Name}' damage must be [min, max] with 0 <= min <= max.");
                        continue;
                    }
                    min[(int)type] = lo;
                    max[(int)type] = hi;
                    dealsDamage |= hi > 0.0;
                }
                if (!dealsDamage && errors.Count == errorsBefore)
                    errors.Add($"{at}: {name}: the attack's 'damage' must deal some damage (a max above 0).");
            }

            double speed = ReadNumber(obj, "attack_speed", mustBePositive: true, at, name, errors);
            double crit = ReadNumber(obj, "critical_chance", mustBePositive: false, at, name, errors);

            return errors.Count == errorsBefore ? new MonsterAttack(tags, min, max, speed, crit) : null;
        }

        private static TagSet ReadItemTags(JObject obj, string at, string name, Context ctx)
        {
            List<string> errors = ctx.Errors;
            if (!(obj["weapon_tags"] is JArray array) || array.Count == 0)
            {
                errors.Add($"{at}: {name}: 'attack' needs 'weapon_tags', a non-empty array of item tags.");
                return TagSet.Empty;
            }
            TagSet set = TagSet.Empty;
            foreach (JToken t in array)
            {
                if (t.Type != JTokenType.String)
                {
                    errors.Add($"{at}: {name}: 'weapon_tags' must be a non-empty array of item tags.");
                    continue;
                }
                string tag = (string)t;
                if (!ctx.ItemTags.TryGetIndex(tag, out int index))
                    errors.Add($"{at}: {name}: unknown item tag '{tag}' in 'weapon_tags'.");
                else if (set.Contains(index))
                    errors.Add($"{at}: {name}: item tag '{tag}' is listed twice in 'weapon_tags'.");
                else
                    set = set.With(index);
            }
            return set;
        }

        private static double ReadNumber(JObject obj, string field, bool mustBePositive, string at, string name, List<string> errors)
        {
            string rule = mustBePositive ? "greater than 0" : "0 or more";
            JToken t = obj[field];
            if (!MonsterData.TryGetNumber(t, out double value) || (mustBePositive ? !(value > 0.0) : value < 0.0))
            {
                errors.Add($"{at}: {name}: the attack's '{field}' must be a finite number {rule}.");
                return 0.0;
            }
            return value;
        }

        private static MonsterSkill[] ReadSkills(JToken token, string source, string at, string name, bool hasAttack,
                                                 MonsterAttack attack, Context ctx)
        {
            List<string> errors = ctx.Errors;
            if (token == null || token.Type == JTokenType.Null)
                return Array.Empty<MonsterSkill>();
            if (!(token is JArray array))
            {
                errors.Add($"{at}: {name}: 'skills' must be an array of {{ \"skill\", \"level\" }} objects.");
                return Array.Empty<MonsterSkill>();
            }

            var skills = new List<MonsterSkill>(array.Count);
            var seen = new HashSet<int>();
            foreach (JToken entry in array)
            {
                string eAt = DataJson.At(source, entry);
                if (!(entry is JObject obj))
                {
                    errors.Add($"{eAt}: {name}: each skill must be an object with 'skill' and 'level'.");
                    continue;
                }
                MonsterData.CheckProperties(obj, SkillProperties, source, errors);

                JToken skillToken = obj["skill"];
                if (skillToken == null || skillToken.Type != JTokenType.String)
                {
                    errors.Add($"{eAt}: {name}: missing 'skill' (a skill id).");
                    continue;
                }
                string skillId = (string)skillToken;
                if (!ctx.Skills.TryGetIndex(skillId, out int skillIndex))
                {
                    errors.Add($"{eAt}: {name}: unknown skill '{skillId}'.");
                    continue;
                }
                SkillDefinition skill = ctx.Skills[skillIndex];
                if (!seen.Add(skillIndex))
                {
                    errors.Add($"{eAt}: {name}: skill '{skillId}' is listed twice.");
                    continue;
                }

                JToken levelToken = obj["level"];
                if (!(levelToken is JValue v && v.Value is long level))
                {
                    errors.Add($"{eAt}: {name}: skill '{skillId}' is missing 'level' (a whole number).");
                    continue;
                }
                if (level < 1 || level > skill.MaxLevel)
                {
                    errors.Add($"{eAt}: {name}: skill '{skillId}' has levels 1 to {skill.MaxLevel}; {level} isn't one of them.");
                    continue;
                }

                if (skill.Kind == SkillKind.Attack)
                {
                    if (!hasAttack)
                    {
                        errors.Add($"{eAt}: {name}: '{skillId}' is an attack, but the monster has no 'attack'.");
                        continue;
                    }
                    if (attack != null && !skill.CanUseWeapon(attack.ItemTags))
                    {
                        errors.Add($"{eAt}: {name}: '{skillId}' needs one of its weapon tags, and the monster's attack has none of them.");
                        continue;
                    }
                }
                skills.Add(new MonsterSkill(skill, (int)level));
            }
            return skills.ToArray();
        }

        private static bool TryParseDamageType(string name, out DamageType type)
        {
            foreach (DamageType t in DamageTypes.All)
            {
                if (string.Equals(Name(t), name, StringComparison.Ordinal))
                {
                    type = t;
                    return true;
                }
            }
            type = default;
            return false;
        }

        private static string Name(DamageType type) => type.ToString().ToLowerInvariant();

        private static string DamageTypeNames()
        {
            var names = new List<string>();
            foreach (DamageType t in DamageTypes.All)
                names.Add(Name(t));
            return string.Join(", ", names);
        }
    }
}
