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
    /// hit applied, and the overkill (damage beyond the life that was left). Effects read these: an elemental death
    /// effect from the type, bigger bursts from more overkill. Blittable.
    /// </summary>
    public readonly struct DeathInfo
    {
        public DamageType MainDamageType { get; }
        public Ailment Ailment { get; }

        /// <summary>The killing hit's damage beyond the life that was left; 0 or more.</summary>
        public double Overkill { get; }

        public DeathInfo(DamageType mainDamageType, Ailment ailment, double overkill)
        {
            MainDamageType = mainDamageType;
            Ailment = ailment;
            Overkill = overkill > 0.0 ? overkill : 0.0;
        }

        public override string ToString() => $"{MainDamageType}, {Ailment}, overkill {Overkill}";
    }
}
