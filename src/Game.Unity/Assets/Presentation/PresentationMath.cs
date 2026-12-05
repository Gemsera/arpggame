using System.Globalization;
using Game.Core.Combat;
using Game.Core.Skills;
using Game.Core.Stats;

namespace Game.Presentation
{
    /// <summary>
    /// The small decisions the combat presentation makes, kept out of the systems so they can be tested: when a monster's
    /// health bar shows, how amounts are written, which damage type a hit "looks like", how big a death effect plays.
    /// </summary>
    public static class PresentationMath
    {
        // Health.LifeFraction is quantized to 0.001; anything this close to 1 is full life.
        private const float FullLife = 1f - 0.0005f;

        /// <summary>
        /// Whether a monster shows a health bar: only once damaged (life below full, or a plate broken), and never when
        /// dead.
        /// </summary>
        public static bool ShowBar(float lifeFraction, int plates, int maxPlates, bool isDead)
        {
            if (isDead)
                return false;
            return lifeFraction < FullLife || plates < maxPlates;
        }

        /// <summary>
        /// An amount for display, rounded down like stat display: whole numbers from 10 up, one decimal below 10, no
        /// trailing ".0" (7 → "7", 7.39 → "7.3", 12.9 → "12"). Anything above 0 but below 0.1 shows "0.1", never "0";
        /// 0, negatives and non-finite values show "0".
        /// </summary>
        public static string FormatAmount(double value)
        {
            if (!(value > 0.0) || double.IsInfinity(value))
                return "0";
            if (value < 0.1)
                return "0.1";
            double rounded = StatFormula.RoundDown(value, value >= 10.0 ? 0 : 1);
            if (rounded < 0.1)
                rounded = 0.1; // e.g. 0.0999999 widened from a float
            return rounded.ToString(rounded >= 10.0 ? "0" : "0.#", CultureInfo.InvariantCulture);
        }

        /// <inheritdoc cref="FormatAmount(double)"/>
        public static string FormatAmount(float value) => FormatAmount(StatFormula.Widen(value));

        /// <summary>
        /// The main damage type of a hit as received (<see cref="Game.Combat.HitEventRpc"/>): Game.Core's rule,
        /// <see cref="DamageAmounts.MainType"/> (largest amount; a tie goes to the earlier type in DamageType order;
        /// nothing at all is physical). The server took the death's main type from the same float values with the same
        /// rule, so a killing hit's number colour and its death overlay always agree.
        /// </summary>
        /// <remarks>
        /// The floats are widened with a plain cast, not <see cref="StatFormula.Widen"/>: the server reads them back
        /// that way (Game.Combat.CombatEventMath.AsSent), and both sides must compare exactly the same numbers.
        /// </remarks>
        public static DamageType MainDamageType(float physical, float fire, float cold, float lightning, float chaos)
            => new DamageAmounts(physical, fire, cold, lightning, chaos).MainType;

        /// <summary>
        /// How much bigger a death effect plays for its overkill (<see cref="DeathInfo.OverkillFraction"/>, overkill /
        /// maximum life): <paramref name="minScale"/> at no overkill, growing in a straight line to
        /// <paramref name="maxScale"/> at <paramref name="fractionAtMax"/>, and no bigger after that. A
        /// <paramref name="fractionAtMax"/> not above 0 jumps straight to the maximum for any overkill. Bad input
        /// (negative or not finite) counts as no overkill.
        /// </summary>
        public static float OverkillScale(float overkillFraction, float minScale, float maxScale, float fractionAtMax)
        {
            float fraction = overkillFraction > 0f && !float.IsInfinity(overkillFraction) ? overkillFraction : 0f;
            float t;
            if (fraction <= 0f)
                t = 0f;
            else if (!(fractionAtMax > 0f))
                t = 1f;
            else
                t = fraction >= fractionAtMax ? 1f : fraction / fractionAtMax;
            return minScale + (maxScale - minScale) * t;
        }

        /// <summary>
        /// The respawn countdown text: "Respawning in 3", "in 2.4", "in 0.1" (rounded down like other amounts but never
        /// shown as 0 while time is left), then "Respawning…" once the time is up and the server's respawn is on its way.
        /// </summary>
        public static string RespawnText(float remainingSeconds)
            => remainingSeconds > 0f ? "Respawning in " + FormatAmount(remainingSeconds) : "Respawning…";

    }
}
