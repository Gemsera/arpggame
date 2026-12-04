using Game.Core.Skills;

namespace Game.Core.Combat
{
    /// <summary>
    /// An amount of damage per type, for one hit after mitigation: what plates and then life take. Blittable (five
    /// doubles, no array), so ECS components and Burst-compiled code can hold and pass it as is.
    /// </summary>
    /// <remarks>
    /// A plain carrier: it stores what it's given, so code at the edges can check it (<see cref="IsValid"/>;
    /// <see cref="LifePool"/> throws for invalid damage). <see cref="Total"/>, <see cref="MainType"/> and
    /// <see cref="IsZero"/> read negative and NaN amounts as 0, so damage is never healing and a bad number never
    /// spreads into life even where nothing checks it.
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
            Physical = physical;
            Fire = fire;
            Cold = cold;
            Lightning = lightning;
            Chaos = chaos;
        }

        /// <summary>No damage.</summary>
        public static DamageAmounts Zero => default;

        /// <summary>Only one type of damage.</summary>
        public static DamageAmounts Of(DamageType type, double amount) => Zero.With(type, amount);

        /// <summary>The amount of one type, as stored.</summary>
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

        /// <summary>
        /// True if every type is finite and 0 or more. Infinite damage is invalid here even though
        /// <see cref="LifeMath"/> would kill with it: nothing legitimate produces it.
        /// </summary>
        public bool IsValid => Ok(Physical) && Ok(Fire) && Ok(Cold) && Ok(Lightning) && Ok(Chaos);

        /// <summary>A copy with negative and NaN amounts as 0.</summary>
        public DamageAmounts Cleaned() => new DamageAmounts(Clean(Physical), Clean(Fire), Clean(Cold), Clean(Lightning), Clean(Chaos));

        /// <summary>All types together; negative and NaN amounts count as 0.</summary>
        public double Total => Clean(Physical) + Clean(Fire) + Clean(Cold) + Clean(Lightning) + Clean(Chaos);

        /// <summary>True if no type has any damage.</summary>
        public bool IsZero => Total <= 0.0;

        /// <summary>
        /// The type with the most damage. A tie goes to the first type in <see cref="DamageType"/> order (physical
        /// before fire...); no damage at all gives physical. Negative and NaN amounts count as 0.
        /// </summary>
        public DamageType MainType
        {
            get
            {
                DamageType main = DamageType.Physical;
                double best = Clean(Physical);
                if (Clean(Fire) > best) { main = DamageType.Fire; best = Clean(Fire); }
                if (Clean(Cold) > best) { main = DamageType.Cold; best = Clean(Cold); }
                if (Clean(Lightning) > best) { main = DamageType.Lightning; best = Clean(Lightning); }
                if (Clean(Chaos) > best) { main = DamageType.Chaos; }
                return main;
            }
        }

        // NaN fails the comparison, so it becomes 0 too.
        private static double Clean(double value) => value > 0.0 ? value : 0.0;

        private static bool Ok(double value) => value >= 0.0 && value < double.PositiveInfinity;

        public override string ToString()
            => $"physical {Physical}, fire {Fire}, cold {Cold}, lightning {Lightning}, chaos {Chaos}";
    }
}
