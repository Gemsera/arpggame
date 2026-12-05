using System;
using System.Globalization;
using Game.Core.Skills;
using Game.Core.Stats;

namespace Game.Presentation
{
    /// <summary>
    /// The small decisions the combat presentation makes, kept out of the systems so they can be tested: when a monster's
    /// health bar shows, how amounts are written, which damage type a hit "looks like".
    /// </summary>
    public static class PresentationMath
    {
        /// <summary>The damage types in their fixed order, which also breaks ties in <see cref="MainDamageType"/>.</summary>
        public static readonly DamageType[] DamageTypeOrder =
            { DamageType.Physical, DamageType.Fire, DamageType.Cold, DamageType.Lightning, DamageType.Chaos };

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
        /// The damage type with the largest amount; ties go to the type that comes first in <see cref="DamageTypeOrder"/>
        /// (physical, fire, cold, lightning, chaos). All zero (or not finite) gives physical.
        /// </summary>
        public static DamageType MainDamageType(float physical, float fire, float cold, float lightning, float chaos)
        {
            Span<float> amounts = stackalloc float[] { physical, fire, cold, lightning, chaos };
            int best = 0;
            float bestAmount = Clean(amounts[0]);
            for (int i = 1; i < amounts.Length; i++)
            {
                float a = Clean(amounts[i]);
                if (a > bestAmount) // strictly greater: an equal amount keeps the earlier type
                {
                    best = i;
                    bestAmount = a;
                }
            }
            return DamageTypeOrder[best];
        }

        /// <summary>
        /// The respawn countdown text: "Respawning in 3", "in 2.4", "in 0.1" (rounded down like other amounts but never
        /// shown as 0 while time is left), then "Respawning…" once the time is up and the server's respawn is on its way.
        /// </summary>
        public static string RespawnText(float remainingSeconds)
            => remainingSeconds > 0f ? "Respawning in " + FormatAmount(remainingSeconds) : "Respawning…";

        private static float Clean(float f) => f > 0f && !float.IsInfinity(f) ? f : 0f;
    }
}
