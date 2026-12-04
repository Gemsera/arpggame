using System;
using Game.Core.Skills;
using Game.Core.Stats;

namespace Game.Core.Combat
{
    /// <summary>
    /// What a hit is resolved against: evasion, armour, and each elemental and chaos resistance with its maximum.
    /// Plain numbers (blittable), so ECS components can hold them; <see cref="From"/> reads them from compiled stats.
    /// </summary>
    /// <remarks>Physical has no resistance: armour covers it. Resistances can be negative.</remarks>
    public readonly struct DefenderDefences
    {
        public double Evasion { get; }
        public double Armour { get; }

        public double FireResistance { get; }
        public double ColdResistance { get; }
        public double LightningResistance { get; }
        public double ChaosResistance { get; }

        public double MaxFireResistance { get; }
        public double MaxColdResistance { get; }
        public double MaxLightningResistance { get; }
        public double MaxChaosResistance { get; }

        public DefenderDefences(double evasion, double armour,
                                double fireResistance, double coldResistance, double lightningResistance, double chaosResistance,
                                double maxFireResistance, double maxColdResistance, double maxLightningResistance, double maxChaosResistance)
        {
            Evasion = evasion;
            Armour = armour;
            FireResistance = fireResistance;
            ColdResistance = coldResistance;
            LightningResistance = lightningResistance;
            ChaosResistance = chaosResistance;
            MaxFireResistance = maxFireResistance;
            MaxColdResistance = maxColdResistance;
            MaxLightningResistance = maxLightningResistance;
            MaxChaosResistance = maxChaosResistance;
        }

        /// <summary>A type's resistance; 0 for physical.</summary>
        public double Resistance(DamageType type)
        {
            switch (type)
            {
                case DamageType.Fire: return FireResistance;
                case DamageType.Cold: return ColdResistance;
                case DamageType.Lightning: return LightningResistance;
                case DamageType.Chaos: return ChaosResistance;
                default: return 0.0;
            }
        }

        /// <summary>A type's maximum resistance; 0 for physical.</summary>
        public double MaxResistance(DamageType type)
        {
            switch (type)
            {
                case DamageType.Fire: return MaxFireResistance;
                case DamageType.Cold: return MaxColdResistance;
                case DamageType.Lightning: return MaxLightningResistance;
                case DamageType.Chaos: return MaxChaosResistance;
                default: return 0.0;
            }
        }

        /// <summary>
        /// Reads a character's or monster's defences from its compiled stats. <paramref name="indices"/> must come from the
        /// same registry; a stat it doesn't have reads as 0 (so a missing maximum caps that resistance at 0).
        /// </summary>
        public static DefenderDefences From(CompiledStats stats, in CombatStatIndices indices)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            return new DefenderDefences(
                Read(stats, indices.Evasion),
                Read(stats, indices.Armour),
                Read(stats, indices.Resistance(DamageType.Fire)),
                Read(stats, indices.Resistance(DamageType.Cold)),
                Read(stats, indices.Resistance(DamageType.Lightning)),
                Read(stats, indices.Resistance(DamageType.Chaos)),
                Read(stats, indices.MaxResistance(DamageType.Fire)),
                Read(stats, indices.MaxResistance(DamageType.Cold)),
                Read(stats, indices.MaxResistance(DamageType.Lightning)),
                Read(stats, indices.MaxResistance(DamageType.Chaos)));
        }

        private static double Read(CompiledStats stats, int index) => index >= 0 ? stats[index] : 0.0;
    }
}
