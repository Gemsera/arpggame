using System;
using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Core.Combat
{
    /// <summary>
    /// The tuning numbers of hit resolution, from data: the accuracy-against-evasion curve and its limits, the armour
    /// curve and its cap, and the resistance floor; plus the shared monster AI numbers (<see cref="MonsterAI"/>), the
    /// skill use defaults (<see cref="SkillUse"/>), the body defaults (<see cref="Bodies"/>) and the player rules
    /// (<see cref="Player"/>).
    /// Blittable, so pure hit code can take it by <c>in</c>.
    /// </summary>
    /// <remarks>
    /// Hit chance (percent) = accuracy × <see cref="AccuracyFactor"/> × 100 / (accuracy + (evasion ×
    /// <see cref="EvasionFactor"/>) ^ <see cref="EvasionExponent"/>), clamped to <see cref="HitChanceMin"/> ..
    /// <see cref="HitChanceMax"/>. Armour's physical reduction (percent) = armour × 100 / (armour +
    /// <see cref="ArmourDamageFactor"/> × hit), capped at <see cref="ArmourMaxReduction"/>. A resistance is clamped
    /// between <see cref="ResistanceFloor"/> and its own maximum stat. The shapes are PoE's; the numbers are placeholders.
    /// </remarks>
    public readonly struct CombatRules
    {
        /// <summary>Lowest hit chance in percent, 0 to <see cref="HitChanceMax"/>.</summary>
        public double HitChanceMin { get; }

        /// <summary>Highest hit chance in percent, <see cref="HitChanceMin"/> to 100.</summary>
        public double HitChanceMax { get; }

        public double AccuracyFactor { get; }
        public double EvasionFactor { get; }
        public double EvasionExponent { get; }

        /// <summary>How much a bigger hit weakens armour: the 5 in armour / (armour + 5 × hit).</summary>
        public double ArmourDamageFactor { get; }

        /// <summary>The most armour can reduce physical damage, in percent, 0 to 100.</summary>
        public double ArmourMaxReduction { get; }

        /// <summary>The lowest any resistance can go, in percent; 0 or below.</summary>
        public double ResistanceFloor { get; }

        /// <summary>
        /// Monster AI numbers shared by every monster (the default leash, how close monsters approach). Always set when
        /// loaded from data; empty when the rules were built in code without them.
        /// </summary>
        public MonsterAIRules MonsterAI { get; }

        /// <summary>
        /// Skill use defaults shared by every skill (when a skill releases if its data doesn't say). Always set when
        /// loaded from data; empty when the rules were built in code without them.
        /// </summary>
        public SkillUseRules SkillUse { get; }

        /// <summary>
        /// Body defaults (the radius of a body whose data gives none). Always set when loaded from data; empty when the
        /// rules were built in code without them.
        /// </summary>
        public BodyRules Bodies { get; }

        /// <summary>
        /// Player rules (the respawn delay). Always set when loaded from data; empty when the rules were built in code
        /// without them.
        /// </summary>
        public PlayerRules Player { get; }

        /// <summary>
        /// Loot rules (drop spacing, pick-up range). Always set when loaded from data; empty when the rules were built in
        /// code without them.
        /// </summary>
        public LootRules Loot { get; }

        /// <summary>True for <c>default(CombatRules)</c>: no combat file was loaded.</summary>
        public bool IsEmpty => !(AccuracyFactor > 0.0);

        /// <summary>Throws for out-of-range values (see each property), naming every bad one.</summary>
        public CombatRules(double hitChanceMin, double hitChanceMax, double accuracyFactor, double evasionFactor,
                           double evasionExponent, double armourDamageFactor, double armourMaxReduction, double resistanceFloor,
                           MonsterAIRules monsterAI = default, SkillUseRules skillUse = default, BodyRules bodies = default,
                           PlayerRules player = default, LootRules loot = default)
        {
            var problems = new List<string>();
            problems.AddRange(HitChanceProblems(hitChanceMin, hitChanceMax, accuracyFactor, evasionFactor, evasionExponent));
            problems.AddRange(ArmourProblems(armourDamageFactor, armourMaxReduction));
            problems.AddRange(ResistanceProblems(resistanceFloor));
            if (problems.Count > 0)
                throw new ArgumentException(string.Join(" ", problems));

            HitChanceMin = hitChanceMin;
            HitChanceMax = hitChanceMax;
            AccuracyFactor = accuracyFactor;
            EvasionFactor = evasionFactor;
            EvasionExponent = evasionExponent;
            ArmourDamageFactor = armourDamageFactor;
            ArmourMaxReduction = armourMaxReduction;
            ResistanceFloor = resistanceFloor;
            MonsterAI = monsterAI;
            SkillUse = skillUse;
            Bodies = bodies;
            Player = player;
            Loot = loot;
        }

        /// <summary>What's wrong with each bad "hit_chance" value, in order; empty when all are usable.</summary>
        internal static List<string> HitChanceProblems(double hitChanceMin, double hitChanceMax, double accuracyFactor,
                                                       double evasionFactor, double evasionExponent)
        {
            var problems = new List<string>();
            bool minUsable = InRange(hitChanceMin, 0.0, 100.0);
            if (!minUsable)
                problems.Add($"Hit chance min must be 0 to 100; got {hitChanceMin}.");
            // With a bad min, max is only checked against 0 to 100, so one bad number isn't reported twice.
            if (minUsable ? !InRange(hitChanceMax, hitChanceMin, 100.0) : !InRange(hitChanceMax, 0.0, 100.0))
                problems.Add(minUsable
                    ? $"Hit chance max must be between the min ({hitChanceMin}) and 100; got {hitChanceMax}."
                    : $"Hit chance max must be 0 to 100; got {hitChanceMax}.");
            if (!Positive(accuracyFactor))
                problems.Add($"Accuracy factor must be a finite number greater than 0; got {accuracyFactor}.");
            if (!Positive(evasionFactor))
                problems.Add($"Evasion factor must be a finite number greater than 0; got {evasionFactor}.");
            if (!Positive(evasionExponent))
                problems.Add($"Evasion exponent must be a finite number greater than 0; got {evasionExponent}.");
            return problems;
        }

        /// <summary>What's wrong with each bad "armour" value, in order; empty when both are usable.</summary>
        internal static List<string> ArmourProblems(double armourDamageFactor, double armourMaxReduction)
        {
            var problems = new List<string>();
            if (!Positive(armourDamageFactor))
                problems.Add($"Armour damage factor must be a finite number greater than 0; got {armourDamageFactor}.");
            if (!InRange(armourMaxReduction, 0.0, 100.0))
                problems.Add($"Armour max reduction must be 0 to 100; got {armourMaxReduction}.");
            return problems;
        }

        /// <summary>What's wrong with the "resistance" floor; empty when it's usable.</summary>
        internal static List<string> ResistanceProblems(double resistanceFloor)
        {
            var problems = new List<string>();
            if (!(resistanceFloor <= 0.0) || double.IsInfinity(resistanceFloor))
                problems.Add($"Resistance floor must be a finite number 0 or below; got {resistanceFloor}.");
            return problems;
        }

        private static bool InRange(double v, double min, double max) => v >= min && v <= max;

        private static bool Positive(double v) => v > 0.0 && !double.IsInfinity(v);
    }

    /// <summary>
    /// Monster AI numbers shared by every monster, from the combat rules file's "monster_ai" section. Blittable.
    /// </summary>
    /// <remarks>
    /// A monster drops its target once the target is farther than its leash: its own "deaggro_radius" from monster data,
    /// or else its aggro radius × <see cref="DeaggroMultiplier"/>. A chasing monster stops at its skill's reach ×
    /// <see cref="ApproachFraction"/>, a little inside the reach, so the in-range check stays true while it stands still.
    /// The numbers are placeholders.
    /// </remarks>
    public readonly struct MonsterAIRules
    {
        /// <summary>The default leash as a multiple of the aggro radius; 1 or more, so a leash is never shorter than the aggro radius.</summary>
        public double DeaggroMultiplier { get; }

        /// <summary>Where a chasing monster stops, as a fraction of its reach: above 0, at most 1.</summary>
        public double ApproachFraction { get; }

        /// <summary>True for <c>default(MonsterAIRules)</c>.</summary>
        public bool IsEmpty => !(DeaggroMultiplier > 0.0);

        /// <summary>Throws for out-of-range values (see each property), naming every bad one.</summary>
        public MonsterAIRules(double deaggroMultiplier, double approachFraction)
        {
            List<string> problems = Problems(deaggroMultiplier, approachFraction);
            if (problems.Count > 0)
                throw new ArgumentException(string.Join(" ", problems));

            DeaggroMultiplier = deaggroMultiplier;
            ApproachFraction = approachFraction;
        }

        /// <summary>What's wrong with each bad value, in order; empty when both are usable.</summary>
        internal static List<string> Problems(double deaggroMultiplier, double approachFraction)
        {
            var problems = new List<string>(2);
            if (!(deaggroMultiplier >= 1.0) || double.IsInfinity(deaggroMultiplier))
                problems.Add($"Deaggro multiplier must be a finite number 1 or more (a leash is never shorter than the aggro radius); got {deaggroMultiplier}.");
            if (!(approachFraction > 0.0 && approachFraction <= 1.0))
                problems.Add($"Approach fraction must be above 0 and at most 1; got {approachFraction}.");
            return problems;
        }
    }

    /// <summary>
    /// Skill use defaults from the combat rules file's "skill_use" section. Blittable.
    /// </summary>
    /// <remarks>
    /// A skill releases (its projectile leaves, its swing lands) at its use time × its release fraction: the skill's own
    /// "release_fraction" from skill data, or else <see cref="ReleaseFraction"/>. The number is a placeholder.
    /// </remarks>
    public readonly struct SkillUseRules
    {
        /// <summary>The default release point as a fraction of the use time: above 0, at most 1.</summary>
        public double ReleaseFraction { get; }

        /// <summary>True for <c>default(SkillUseRules)</c>.</summary>
        public bool IsEmpty => !(ReleaseFraction > 0.0);

        /// <summary>Throws for an out-of-range value.</summary>
        public SkillUseRules(double releaseFraction)
        {
            string error = Check(releaseFraction);
            if (error != null)
                throw new ArgumentException(error);
            ReleaseFraction = releaseFraction;
        }

        /// <summary>Null if the value is usable, otherwise what's wrong with it.</summary>
        internal static string Check(double releaseFraction)
            => releaseFraction > 0.0 && releaseFraction <= 1.0
                ? null
                : $"Release fraction must be above 0 and at most 1; got {releaseFraction}.";
    }

    /// <summary>
    /// Body defaults from the combat rules file's "bodies" section. Blittable.
    /// </summary>
    /// <remarks>
    /// Every player and monster has a body: a circle on the ground that hits test against. Its radius comes from data
    /// ("body_radius" in monster data or the character base), or else <see cref="DefaultRadius"/>. The number is a
    /// placeholder.
    /// </remarks>
    public readonly struct BodyRules
    {
        /// <summary>The radius of a body whose data gives none, in world units: finite and above 0.</summary>
        public double DefaultRadius { get; }

        /// <summary>True for <c>default(BodyRules)</c>.</summary>
        public bool IsEmpty => !(DefaultRadius > 0.0);

        /// <summary>Throws for an out-of-range value.</summary>
        public BodyRules(double defaultRadius)
        {
            string error = Check(defaultRadius);
            if (error != null)
                throw new ArgumentException(error);
            DefaultRadius = defaultRadius;
        }

        /// <summary>
        /// A body's radius: <paramref name="ownRadius"/> when data gives one (above 0), otherwise the default; 0 when
        /// neither is there (rules built in code), which still hits as a point.
        /// </summary>
        public double RadiusOr(double ownRadius)
            => ownRadius > 0.0 && !double.IsInfinity(ownRadius) ? ownRadius : (IsEmpty ? 0.0 : DefaultRadius);

        /// <summary>Null if the value is usable, otherwise what's wrong with it.</summary>
        internal static string Check(double defaultRadius)
            => defaultRadius > 0.0 && !double.IsInfinity(defaultRadius)
                ? null
                : $"Default body radius must be a finite number greater than 0; got {defaultRadius}.";
    }

    /// <summary>
    /// Player rules from the combat rules file's "player" section. Blittable.
    /// </summary>
    /// <remarks>
    /// A dead player respawns at the spawner with full life and plates after <see cref="RespawnSeconds"/>. The number is
    /// a placeholder.
    /// </remarks>
    public readonly struct PlayerRules
    {
        /// <summary>Seconds from a player's death to its respawn: finite, 0 or more (0 respawns on the next tick).</summary>
        public double RespawnSeconds { get; }

        /// <summary>True when set from data or code (false for <c>default(PlayerRules)</c>).</summary>
        public bool IsSet { get; }

        /// <summary>Throws for an out-of-range value.</summary>
        public PlayerRules(double respawnSeconds)
        {
            string error = Check(respawnSeconds);
            if (error != null)
                throw new ArgumentException(error);
            RespawnSeconds = respawnSeconds;
            IsSet = true;
        }

        /// <summary>Null if the value is usable, otherwise what's wrong with it.</summary>
        internal static string Check(double respawnSeconds)
            => respawnSeconds >= 0.0 && !double.IsInfinity(respawnSeconds)
                ? null
                : $"Respawn seconds must be a finite number, 0 or more; got {respawnSeconds}.";
    }

    /// <summary>
    /// Loot rules from the combat rules file's "loot" section. Blittable.
    /// </summary>
    /// <remarks>
    /// A death's drops land on a spiral around it, no two closer than <see cref="DropSpacing"/>
    /// (<see cref="Game.Core.Loot.DropScatter"/>). A player can pick up a ground item within <see cref="PickupRange"/>,
    /// measured on the ground (X and Z only, so height differences don't count). The numbers are placeholders.
    /// </remarks>
    public readonly struct LootRules
    {
        /// <summary>The closest two drops of one death land, in world units; finite and above 0.</summary>
        public double DropSpacing { get; }

        /// <summary>How far from a ground item (on the ground) a player can pick it up, in world units; finite and above 0.</summary>
        public double PickupRange { get; }

        /// <summary>True when set from data or code (false for <c>default(LootRules)</c>).</summary>
        public bool IsSet { get; }

        /// <summary>Throws for out-of-range values, naming every bad one.</summary>
        public LootRules(double dropSpacing, double pickupRange)
        {
            List<string> problems = Problems(dropSpacing, pickupRange);
            if (problems.Count > 0)
                throw new ArgumentException(string.Join(" ", problems));
            DropSpacing = dropSpacing;
            PickupRange = pickupRange;
            IsSet = true;
        }

        /// <summary>What's wrong with each bad value, in order; empty when both are usable.</summary>
        internal static List<string> Problems(double dropSpacing, double pickupRange)
        {
            var problems = new List<string>(2);
            if (!(dropSpacing > 0.0) || double.IsInfinity(dropSpacing))
                problems.Add($"Drop spacing must be a finite number greater than 0; got {dropSpacing}.");
            if (!(pickupRange > 0.0) || double.IsInfinity(pickupRange))
                problems.Add($"Pick-up range must be a finite number greater than 0; got {pickupRange}.");
            return problems;
        }
    }

    /// <summary>
    /// Loads <see cref="CombatRules"/> from the one file in the combat folder:
    /// <code>
    /// { "hit_chance": { "min": 5, "max": 100, "accuracy_factor": 1.25, "evasion_factor": 0.2, "evasion_exponent": 0.9 },
    ///   "armour": { "damage_factor": 5, "max_reduction": 90 },
    ///   "resistance": { "floor": -200 },
    ///   "monster_ai": { "deaggro_multiplier": 2, "approach_fraction": 0.9 },
    ///   "skill_use": { "release_fraction": 0.5 },
    ///   "bodies": { "default_radius": 0.5 },
    ///   "player": { "respawn_seconds": 3 },
    ///   "loot": { "drop_spacing": 0.8, "pickup_range": 2.5 } }
    /// </code>
    /// Every key is required. No file gives empty rules (<see cref="CombatRules.IsEmpty"/>); more than one is an error.
    /// Reports every error at once.
    /// </summary>
    public static class CombatRulesLoader
    {
        private const string Domain = "Combat rules";

        private static readonly string[] RootProperties = { "hit_chance", "armour", "resistance", "monster_ai", "skill_use", "bodies", "player", "loot" };
        private static readonly string[] HitChanceProperties = { "min", "max", "accuracy_factor", "evasion_factor", "evasion_exponent" };
        private static readonly string[] ArmourProperties = { "damage_factor", "max_reduction" };
        private static readonly string[] ResistanceProperties = { "floor" };
        private static readonly string[] MonsterAIProperties = { "deaggro_multiplier", "approach_fraction" };
        private static readonly string[] SkillUseProperties = { "release_fraction" };
        private static readonly string[] BodiesProperties = { "default_radius" };
        private static readonly string[] PlayerProperties = { "respawn_seconds" };
        private static readonly string[] LootProperties = { "drop_spacing", "pickup_range" };

        public static CombatRules Load(IEnumerable<DataFile> files)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));

            var list = new List<DataFile>(files);
            if (list.Count == 0)
                return default;

            var errors = new List<string>();
            if (list.Count > 1)
            {
                list.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
                var paths = new List<string>();
                foreach (DataFile f in list)
                    paths.Add(f.Path);
                errors.Add($"Expected one combat rules file, found {list.Count}: {string.Join(", ", paths)}.");
                throw new DataLoadException(Domain, errors);
            }

            CombatRules rules = ReadFile(list[0], errors);
            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);
            return rules;
        }

        private static CombatRules ReadFile(DataFile file, List<string> errors)
        {
            string source = file.Path;
            if (!DataJson.TryParse(file.Text, source, errors, out JToken root))
                return default;
            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(source, root)}: root must be an object with 'hit_chance', 'armour', 'resistance', 'monster_ai', 'skill_use', 'bodies', 'player' and 'loot'.");
                return default;
            }
            CheckProperties(obj, RootProperties, source, errors);

            JObject hit = Section(obj, "hit_chance", HitChanceProperties, source, errors);
            JObject armour = Section(obj, "armour", ArmourProperties, source, errors);
            JObject resistance = Section(obj, "resistance", ResistanceProperties, source, errors);
            JObject monsterAI = Section(obj, "monster_ai", MonsterAIProperties, source, errors);
            JObject skillUse = Section(obj, "skill_use", SkillUseProperties, source, errors);
            JObject bodies = Section(obj, "bodies", BodiesProperties, source, errors);
            JObject player = Section(obj, "player", PlayerProperties, source, errors);
            JObject loot = Section(obj, "loot", LootProperties, source, errors);

            double min = Number(hit, "hit_chance", "min", source, errors);
            double max = Number(hit, "hit_chance", "max", source, errors);
            double accuracy = Number(hit, "hit_chance", "accuracy_factor", source, errors);
            double evasion = Number(hit, "hit_chance", "evasion_factor", source, errors);
            double exponent = Number(hit, "hit_chance", "evasion_exponent", source, errors);
            double damageFactor = Number(armour, "armour", "damage_factor", source, errors);
            double maxReduction = Number(armour, "armour", "max_reduction", source, errors);
            double floor = Number(resistance, "resistance", "floor", source, errors);
            double deaggro = Number(monsterAI, "monster_ai", "deaggro_multiplier", source, errors);
            double approach = Number(monsterAI, "monster_ai", "approach_fraction", source, errors);
            double release = Number(skillUse, "skill_use", "release_fraction", source, errors);
            double defaultRadius = Number(bodies, "bodies", "default_radius", source, errors);
            double respawnSeconds = Number(player, "player", "respawn_seconds", source, errors);
            double dropSpacing = Number(loot, "loot", "drop_spacing", source, errors);
            double pickupRange = Number(loot, "loot", "pickup_range", source, errors);
            if (errors.Count > 0)
                return default;

            int before = errors.Count;
            AddAll(errors, source, hit, CombatRules.HitChanceProblems(min, max, accuracy, evasion, exponent));
            AddAll(errors, source, armour, CombatRules.ArmourProblems(damageFactor, maxReduction));
            AddAll(errors, source, resistance, CombatRules.ResistanceProblems(floor));
            AddAll(errors, source, monsterAI, MonsterAIRules.Problems(deaggro, approach));
            bool rangeErrors = errors.Count > before;
            string skillUseError = SkillUseRules.Check(release);
            if (skillUseError != null)
                errors.Add($"{DataJson.At(source, skillUse)}: {skillUseError}");
            string bodiesError = BodyRules.Check(defaultRadius);
            if (bodiesError != null)
                errors.Add($"{DataJson.At(source, bodies)}: {bodiesError}");
            string playerError = PlayerRules.Check(respawnSeconds);
            if (playerError != null)
                errors.Add($"{DataJson.At(source, player)}: {playerError}");
            List<string> lootProblems = LootRules.Problems(dropSpacing, pickupRange);
            AddAll(errors, source, loot, lootProblems);
            if (rangeErrors || skillUseError != null || bodiesError != null || playerError != null || lootProblems.Count > 0)
                return default;

            return new CombatRules(min, max, accuracy, evasion, exponent, damageFactor, maxReduction, floor,
                                   new MonsterAIRules(deaggro, approach), new SkillUseRules(release),
                                   new BodyRules(defaultRadius), new PlayerRules(respawnSeconds),
                                   new LootRules(dropSpacing, pickupRange));
        }

        /// <summary>Adds each problem with the location of the section it's about.</summary>
        private static void AddAll(List<string> errors, string source, JObject section, List<string> problems)
        {
            foreach (string problem in problems)
                errors.Add($"{DataJson.At(source, section)}: {problem}");
        }

        private static JObject Section(JObject root, string name, string[] allowed, string source, List<string> errors)
        {
            if (!(root[name] is JObject section))
            {
                errors.Add($"{DataJson.At(source, root)}: '{name}' must be an object with {string.Join(", ", allowed)}.");
                return null;
            }
            CheckProperties(section, allowed, source, errors);
            return section;
        }

        private static double Number(JObject section, string sectionName, string field, string source, List<string> errors)
        {
            if (section == null)
                return 0.0; // the missing section is already reported
            JToken t = section[field];
            if (t == null || (t.Type != JTokenType.Integer && t.Type != JTokenType.Float))
            {
                errors.Add($"{DataJson.At(source, section)}: '{sectionName}.{field}' must be a number.");
                return 0.0;
            }
            double value = (double)t;
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                errors.Add($"{DataJson.At(source, t)}: '{sectionName}.{field}' must be finite.");
                return 0.0;
            }
            return value;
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
