using System;

namespace Game.Core.Combat
{
    /// <summary>What a hit's damage did to a target: what plates absorbed, and what life took (and whether it died). Blittable.</summary>
    public readonly struct DamageTakenResult
    {
        /// <summary>What plates did; nothing absorbed when the target has no plates or none intact.</summary>
        public PlateResult Plates { get; }

        /// <summary>What life did, death included.</summary>
        public LifeDamageResult Life { get; }

        internal DamageTakenResult(in PlateResult plates, in LifeDamageResult life)
        {
            Plates = plates;
            Life = life;
        }
    }

    /// <summary>
    /// The damage-taken path, the same for every target: after mitigation, plates (if the target has them) and then life.
    /// Hits only; damage over time will skip plates.
    /// </summary>
    public static class DamageTaken
    {
        /// <summary>
        /// Pure version for plain structs: the front plate meets the damage if <paramref name="hasPlates"/>, the rest goes
        /// to life. A dead target takes nothing, and its plates aren't touched.
        /// </summary>
        public static DamageTakenResult Apply(ref LifeState life, ref PlateState plates, in PlateRules plateRules, bool hasPlates,
                                              in DamageAmounts damage, Ailment ailment)
        {
            if (life.IsDead)
                return new DamageTakenResult(new PlateResult(DamageAmounts.Zero, damage.Cleaned(), false),
                                             LifeMath.TakeDamage(ref life, damage, ailment));

            PlateResult plateResult = hasPlates
                ? PlateMath.Absorb(ref plates, damage, plateRules)
                : new PlateResult(DamageAmounts.Zero, damage.Cleaned(), false);
            LifeDamageResult lifeResult = LifeMath.TakeDamage(ref life, plateResult.Remaining, ailment);
            return new DamageTakenResult(plateResult, lifeResult);
        }

        /// <summary>
        /// Ordinary-code version: the target's plates (if any), then its life. Throws for invalid damage (NaN, infinite or
        /// negative), changing nothing.
        /// </summary>
        public static DamageTakenResult Apply(ICombatant target, in DamageAmounts damage, Ailment ailment = Ailment.None)
        {
            if (target == null)
                throw new ArgumentNullException(nameof(target));
            PlatePool.CheckDamage(damage);

            LifePool life = target.Life;
            PlatePool plates = target.Plates;
            if (plates == null)
            {
                PlateState none = default;
                return Apply(ref life.StateRef, ref none, default, false, damage, ailment);
            }
            return Apply(ref life.StateRef, ref plates.StateRef, plates.Rules, true, damage, ailment);
        }
    }
}
