using System;
using Game.Core.Skills;
using Game.Core.Stats;

namespace Game.Core.Combat
{
    /// <summary>
    /// What a hit is made of, from the attacker's side: damage min and max per type, crit chance and multiplier,
    /// accuracy, whether it always hits (spells), and how many decimals each type's damage is rounded down to at the end.
    /// Plain numbers (blittable), so ECS components can hold them; <see cref="FromSkill"/> reads them from a compiled skill.
    /// </summary>
    public readonly struct AttackerHit
    {
        public double PhysicalMin { get; }
        public double PhysicalMax { get; }
        public double FireMin { get; }
        public double FireMax { get; }
        public double ColdMin { get; }
        public double ColdMax { get; }
        public double LightningMin { get; }
        public double LightningMax { get; }
        public double ChaosMin { get; }
        public double ChaosMax { get; }

        /// <summary>Crit chance in percent; clamped to 0..100 when rolled.</summary>
        public double CriticalChance { get; }

        /// <summary>Crit multiplier in percent (150 = ×1.5); below 0 counts as 0.</summary>
        public double CriticalMultiplier { get; }

        public double Accuracy { get; }

        /// <summary>True for hits that skip the accuracy roll (spells).</summary>
        public bool AlwaysHits { get; }

        private readonly byte _physicalDecimals, _fireDecimals, _coldDecimals, _lightningDecimals, _chaosDecimals;

        /// <param name="damageMin">Minimum damage per type, in <see cref="DamageType"/> order.</param>
        /// <param name="damageMax">Maximum damage per type.</param>
        /// <param name="decimals">Decimals each type's final damage is rounded down to, 0 to <see cref="StatFormula.MaxDecimals"/>.</param>
        public AttackerHit(in DamageAmounts damageMin, in DamageAmounts damageMax, double criticalChance, double criticalMultiplier,
                           double accuracy, bool alwaysHits, DamageDecimals decimals)
        {
            PhysicalMin = damageMin.Physical;
            PhysicalMax = damageMax.Physical;
            FireMin = damageMin.Fire;
            FireMax = damageMax.Fire;
            ColdMin = damageMin.Cold;
            ColdMax = damageMax.Cold;
            LightningMin = damageMin.Lightning;
            LightningMax = damageMax.Lightning;
            ChaosMin = damageMin.Chaos;
            ChaosMax = damageMax.Chaos;
            CriticalChance = criticalChance;
            CriticalMultiplier = criticalMultiplier;
            Accuracy = accuracy;
            AlwaysHits = alwaysHits;
            _physicalDecimals = decimals.Physical;
            _fireDecimals = decimals.Fire;
            _coldDecimals = decimals.Cold;
            _lightningDecimals = decimals.Lightning;
            _chaosDecimals = decimals.Chaos;
        }

        public DamageAmounts DamageMin => new DamageAmounts(PhysicalMin, FireMin, ColdMin, LightningMin, ChaosMin);
        public DamageAmounts DamageMax => new DamageAmounts(PhysicalMax, FireMax, ColdMax, LightningMax, ChaosMax);
        public DamageDecimals Decimals => new DamageDecimals(_physicalDecimals, _fireDecimals, _coldDecimals, _lightningDecimals, _chaosDecimals);

        /// <summary>
        /// The hit a usable compiled skill makes. Each type's rounding decimals are its added-damage stat's
        /// ("fire_damage"...), 0 for a type the registry doesn't have. Throws for an unusable skill.
        /// </summary>
        public static AttackerHit FromSkill(CompiledSkill skill)
        {
            if (skill == null)
                throw new ArgumentNullException(nameof(skill));
            if (!skill.Usable)
                throw new ArgumentException($"Skill '{skill.Skill.Id}' can't be used ({skill.UnusableReason}), so it makes no hit.", nameof(skill));

            var min = new DamageAmounts(skill.DamageMin(DamageType.Physical), skill.DamageMin(DamageType.Fire),
                                        skill.DamageMin(DamageType.Cold), skill.DamageMin(DamageType.Lightning),
                                        skill.DamageMin(DamageType.Chaos));
            var max = new DamageAmounts(skill.DamageMax(DamageType.Physical), skill.DamageMax(DamageType.Fire),
                                        skill.DamageMax(DamageType.Cold), skill.DamageMax(DamageType.Lightning),
                                        skill.DamageMax(DamageType.Chaos));
            return new AttackerHit(min, max, skill.CriticalChance, skill.CriticalMultiplier, skill.Accuracy, skill.AlwaysHits,
                                   DamageDecimals.From(skill.Stats.Registry));
        }
    }

    /// <summary>How many decimals each damage type is rounded down to at the end of a hit. Blittable.</summary>
    public readonly struct DamageDecimals
    {
        public byte Physical { get; }
        public byte Fire { get; }
        public byte Cold { get; }
        public byte Lightning { get; }
        public byte Chaos { get; }

        public DamageDecimals(int physical, int fire, int cold, int lightning, int chaos)
        {
            Physical = Check(physical, nameof(physical));
            Fire = Check(fire, nameof(fire));
            Cold = Check(cold, nameof(cold));
            Lightning = Check(lightning, nameof(lightning));
            Chaos = Check(chaos, nameof(chaos));
        }

        public int Get(DamageType type)
        {
            switch (type)
            {
                case DamageType.Physical: return Physical;
                case DamageType.Fire: return Fire;
                case DamageType.Cold: return Cold;
                case DamageType.Lightning: return Lightning;
                case DamageType.Chaos: return Chaos;
                default: return 0;
            }
        }

        /// <summary>Each type's added-damage stat's decimals ("physical_damage"...); 0 for a missing stat.</summary>
        public static DamageDecimals From(StatRegistry stats)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            return new DamageDecimals(Of(stats, DamageType.Physical), Of(stats, DamageType.Fire), Of(stats, DamageType.Cold),
                                      Of(stats, DamageType.Lightning), Of(stats, DamageType.Chaos));
        }

        private static int Of(StatRegistry stats, DamageType type)
            => stats.TryGetIndex(DamageTypes.AddedStatId(type), out int index) ? stats[index].Decimals : 0;

        private static byte Check(int decimals, string name)
        {
            if (decimals < 0 || decimals > StatFormula.MaxDecimals)
                throw new ArgumentOutOfRangeException(name, decimals, $"Decimals must be 0 to {StatFormula.MaxDecimals}.");
            return (byte)decimals;
        }
    }
}
