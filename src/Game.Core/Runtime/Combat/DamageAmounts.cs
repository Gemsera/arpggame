using Game.Core.Skills;

namespace Game.Core.Combat
{
    /// <summary>
    /// An amount of damage per type, for one hit after mitigation: what plates and then life take. Blittable (five
    /// doubles, no array), so ECS components and Burst-compiled code can hold and pass it as is.
    /// </summary>
    /// <remarks>
    /// Negative and NaN amounts are stored as 0: damage is never healing, and a bad number never spreads into life.
    /// </remarks>
    public readonly struct DamageAmounts
    {
        public double Physical { get; }
        public double Fire { get; }
        public double Cold { get; }
        public double Lightning { get; }
        public double Chaos { get; }

        public DamageAmounts(double physical, double fire, double cold, double lightning, double chaos)
        {
            Physical = Clean(physical);
            Fire = Clean(fire);
            Cold = Clean(cold);
            Lightning = Clean(lightning);
            Chaos = Clean(chaos);
        }

        /// <summary>No damage.</summary>
        public static DamageAmounts Zero => default;

        /// <summary>Only one type of damage.</summary>
        public static DamageAmounts Of(DamageType type, double amount) => Zero.With(type, amount);

        /// <summary>The amount of one type.</summary>
        public double Get(DamageType type)
        {
            switch (type)
            {
                case DamageType.Physical: return Physical;
                case DamageType.Fire: return Fire;
                case DamageType.Cold: return Cold;
                case DamageType.Lightning: return Lightning;
                case DamageType.Chaos: return Chaos;
                default: return 0.0;
            }
        }

        /// <summary>A copy with one type's amount replaced.</summary>
        public DamageAmounts With(DamageType type, double amount)
        {
            switch (type)
            {
                case DamageType.Physical: return new DamageAmounts(amount, Fire, Cold, Lightning, Chaos);
                case DamageType.Fire: return new DamageAmounts(Physical, amount, Cold, Lightning, Chaos);
                case DamageType.Cold: return new DamageAmounts(Physical, Fire, amount, Lightning, Chaos);
                case DamageType.Lightning: return new DamageAmounts(Physical, Fire, Cold, amount, Chaos);
                case DamageType.Chaos: return new DamageAmounts(Physical, Fire, Cold, Lightning, amount);
                default: return this;
            }
        }

        /// <summary>All types together.</summary>
        public double Total => Physical + Fire + Cold + Lightning + Chaos;

        /// <summary>True if no type has any damage.</summary>
        public bool IsZero => Total <= 0.0;

        /// <summary>
        /// The type with the most damage. A tie goes to the first type in <see cref="DamageType"/> order (physical
        /// before fire...); no damage at all gives physical.
        /// </summary>
        public DamageType MainType
        {
            get
            {
                DamageType main = DamageType.Physical;
                double best = Physical;
                if (Fire > best) { main = DamageType.Fire; best = Fire; }
                if (Cold > best) { main = DamageType.Cold; best = Cold; }
                if (Lightning > best) { main = DamageType.Lightning; best = Lightning; }
                if (Chaos > best) { main = DamageType.Chaos; }
                return main;
            }
        }

        // NaN fails the comparison, so it becomes 0 too.
        private static double Clean(double value) => value > 0.0 ? value : 0.0;

        public override string ToString()
            => $"physical {Physical}, fire {Fire}, cold {Cold}, lightning {Lightning}, chaos {Chaos}";
    }
}
