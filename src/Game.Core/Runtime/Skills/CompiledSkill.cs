using Game.Core.Stats;

namespace Game.Core.Skills
{
    /// <summary>Why a compiled skill can't be used.</summary>
    public enum SkillUnusableReason : byte
    {
        /// <summary>The skill can be used.</summary>
        None,

        /// <summary>An attack with nothing in the main hand (unarmed attacks come later).</summary>
        NoWeapon,

        /// <summary>An attack whose main-hand weapon is inactive (its requirements aren't met).</summary>
        WeaponInactive,

        /// <summary>An attack whose main-hand weapon has none of the skill's weapon tags.</summary>
        WrongWeapon,

        /// <summary>A spell without a cast time above 0.</summary>
        NoCastTime,
    }

    /// <summary>
    /// A skill's final numbers for one character and weapon, from <see cref="SkillCompiler"/>. Recompiled when
    /// gear, passives, skills or levels change, never per hit; hit resolution reads it and rolls the dice.
    /// </summary>
    public sealed class CompiledSkill
    {
        private readonly double[] _damageMin;
        private readonly double[] _damageMax;

        public SkillDefinition Skill { get; }
        public int Level { get; }

        public SkillUnusableReason UnusableReason { get; }
        public bool Usable => UnusableReason == SkillUnusableReason.None;

        /// <summary>The tags the skill was compiled under: its own, plus the weapon's skill tags for attacks.</summary>
        public TagSet Tags { get; }

        /// <summary>Damage effectiveness in percent (100 if the skill doesn't set it).</summary>
        public double DamageEffectiveness { get; }

        /// <summary>Chance to crit, in percent. Not clamped: hit resolution clamps it to 0-100.</summary>
        public double CriticalChance { get; }

        /// <summary>Damage multiplier on a crit, in percent (150 = 1.5 times).</summary>
        public double CriticalMultiplier { get; }

        /// <summary>Attacks or casts per second.</summary>
        public double UsesPerSecond { get; }

        /// <summary>Accuracy rating against evasion; attacks only (0 for spells).</summary>
        public double Accuracy { get; }

        /// <summary>True for spells: they can't be evaded.</summary>
        public bool AlwaysHits { get; }

        /// <summary>
        /// How the skill reaches its targets in the world. The skill's shape from data for now; stats that change range,
        /// arc or projectile speed will change it here, so the world always reads it from the compiled skill.
        /// </summary>
        public DeliveryShape Shape { get; }

        /// <summary>The compiled skill stats (everything the skill's collection compiled to); null when unusable.</summary>
        public CompiledStats Stats { get; }

        internal CompiledSkill(SkillDefinition skill, int level, SkillUnusableReason reason, TagSet tags,
                               double[] damageMin, double[] damageMax, double damageEffectiveness,
                               double criticalChance, double criticalMultiplier, double usesPerSecond, double accuracy,
                               bool alwaysHits, CompiledStats stats)
        {
            Skill = skill;
            Level = level;
            UnusableReason = reason;
            Tags = tags;
            _damageMin = damageMin ?? new double[DamageTypes.All.Count];
            _damageMax = damageMax ?? new double[DamageTypes.All.Count];
            DamageEffectiveness = damageEffectiveness;
            CriticalChance = criticalChance;
            CriticalMultiplier = criticalMultiplier;
            UsesPerSecond = usesPerSecond;
            Accuracy = accuracy;
            AlwaysHits = alwaysHits;
            Shape = skill.Shape;
            Stats = stats;
        }

        internal static CompiledSkill Unusable(SkillDefinition skill, int level, SkillUnusableReason reason, TagSet tags)
            => new CompiledSkill(skill, level, reason, tags, null, null, 0, 0, 0, 0, 0, skill.Kind == SkillKind.Spell, null);

        /// <summary>The smallest hit of this damage type (0 for a type the skill doesn't deal).</summary>
        public double DamageMin(DamageType type) => _damageMin[(int)type];

        /// <summary>The largest hit of this damage type.</summary>
        public double DamageMax(DamageType type) => _damageMax[(int)type];

        /// <summary>True if the skill deals any damage of this type.</summary>
        public bool Deals(DamageType type) => _damageMax[(int)type] > 0.0;

        public override string ToString()
            => Usable ? $"{Skill.Id} {Level}" : $"{Skill.Id} {Level} (unusable: {UnusableReason})";
    }
}
