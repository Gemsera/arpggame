using Game.Core.Skills;

namespace Game.Core.Combat
{
    /// <summary>An ailment a hit applied. Only <see cref="None"/> for now; ignite, chill, shock and the rest come later.</summary>
    public enum Ailment : byte
    {
        None = 0,
    }

    /// <summary>
    /// How something died: the killing hit's main damage type (the type that dealt the most of it), the ailment that
    /// hit applied, and the overkill (damage beyond the life that was left), also as a fraction of the maximum life.
    /// Effects read these: an elemental death effect from the type, bigger bursts from more overkill. Blittable.
    /// </summary>
    public readonly struct DeathInfo
    {
        public DamageType MainDamageType { get; }
        public Ailment Ailment { get; }

        /// <summary>The killing hit's damage beyond the life that was left; 0 or more.</summary>
        public double Overkill { get; }

        /// <summary>
        /// <see cref="Overkill"/> divided by the dead target's maximum life; 0 or more, and can be above 1. Lets effects
        /// scale the same way on a weak monster and a boss.
        /// </summary>
        public double OverkillFraction { get; }

        public DeathInfo(DamageType mainDamageType, Ailment ailment, double overkill, double overkillFraction = 0.0)
        {
            MainDamageType = mainDamageType;
            Ailment = ailment;
            Overkill = overkill > 0.0 ? overkill : 0.0;
            OverkillFraction = overkillFraction > 0.0 && !double.IsInfinity(overkillFraction) ? overkillFraction : 0.0;
        }

        /// <summary>
        /// Overkill as a fraction of the maximum life: overkill / maximum. 0 when either is not above 0 or not finite
        /// (a target with no life can't be overkilled by a measurable amount).
        /// </summary>
        public static double FractionOf(double overkill, double maximumLife)
        {
            if (!(overkill > 0.0) || !(maximumLife > 0.0) || double.IsInfinity(maximumLife))
                return 0.0;
            double fraction = overkill / maximumLife;
            return double.IsInfinity(fraction) ? 0.0 : fraction;
        }

        /// <summary>A copy with another main damage type, everything else kept.</summary>
        public DeathInfo WithMainDamageType(DamageType mainDamageType)
            => new DeathInfo(mainDamageType, Ailment, Overkill, OverkillFraction);

        public override string ToString() => $"{MainDamageType}, {Ailment}, overkill {Overkill} ({OverkillFraction:0.###} of max life)";
    }
}
