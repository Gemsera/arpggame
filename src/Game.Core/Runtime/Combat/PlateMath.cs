using System;
using System.Diagnostics;

namespace Game.Core.Combat
{
    /// <summary>What plates did with one hit. Blittable.</summary>
    public readonly struct PlateResult
    {
        /// <summary>Damage the front plate absorbed, per type (each type's share of the hit).</summary>
        public DamageAmounts Absorbed { get; }

        /// <summary>Damage left for life, per type.</summary>
        public DamageAmounts Remaining { get; }

        /// <summary>True if the hit broke a plate.</summary>
        public bool Broke { get; }

        internal PlateResult(in DamageAmounts absorbed, in DamageAmounts remaining, bool broke)
        {
            Absorbed = absorbed;
            Remaining = remaining;
            Broke = broke;
        }
    }

    /// <summary>
    /// Plate rules as pure functions over <see cref="PlateState"/>: no allocations, so they run in ECS systems and
    /// Burst-compiled jobs. <see cref="PlatePool"/> wraps them for ordinary code.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every hit that deals damage meets the front plate: it absorbs <see cref="PlateRules.AbsorbPercent"/> of the hit,
    /// at most <see cref="PlateRules.Strength"/>, taken from every damage type in proportion, and then breaks, whatever
    /// the hit's size. So plates are strong against big hits and weak against many small ones. A hit with no damage
    /// meets nothing. Plates regrow one at a time, one per <see cref="PlateRules.RegrowSeconds"/>. Hits only: damage over
    /// time never goes through here.
    /// </para>
    /// <para>
    /// Bad inputs (invalid damage, negative or NaN seconds) throw in DEBUG builds with constant messages and are
    /// compiled out of release builds, where they're clamped (bad damage reads as 0, bad seconds as 0).
    /// </para>
    /// </remarks>
    public static class PlateMath
    {
        /// <summary>Every plate intact. A maximum below 0 counts as 0.</summary>
        public static PlateState Create(int maximum)
        {
            int max = maximum > 0 ? maximum : 0;
            return new PlateState(max, max, 0.0);
        }

        /// <summary>
        /// Plates from stored values (a save, a network snapshot), made consistent: the maximum at least 0, intact clamped
        /// to 0..maximum, progress at least 0 (0 when every plate is intact).
        /// </summary>
        public static PlateState FromValues(int maximum, int intact, double regrowProgress)
        {
            int max = maximum > 0 ? maximum : 0;
            int cur = intact < 0 ? 0 : (intact > max ? max : intact);
            double progress = cur < max && regrowProgress > 0.0 && !double.IsInfinity(regrowProgress) ? regrowProgress : 0.0;
            return new PlateState(max, cur, progress);
        }

        /// <summary>
        /// The front plate meets a hit's damage (after mitigation): see the class remarks. Returns what it absorbed and
        /// what's left for life. No intact plate, or no damage, leaves the damage as it is.
        /// </summary>
        public static PlateResult Absorb(ref PlateState state, in DamageAmounts damage, in PlateRules rules)
        {
            CheckDamage(damage);
            DamageAmounts clean = damage.Cleaned();
            double total = clean.Total;
            if (state.Intact <= 0 || !(total > 0.0))
                return new PlateResult(DamageAmounts.Zero, clean, false);

            double absorb = total * Clamp01(rules.AbsorbPercent / 100.0);
            if (absorb > rules.Strength)
                absorb = rules.Strength > 0.0 ? rules.Strength : 0.0;
            double share = absorb / total; // 0..1

            var absorbed = new DamageAmounts(clean.Physical * share, clean.Fire * share, clean.Cold * share,
                                             clean.Lightning * share, clean.Chaos * share);
            var remaining = new DamageAmounts(clean.Physical - absorbed.Physical, clean.Fire - absorbed.Fire,
                                              clean.Cold - absorbed.Cold, clean.Lightning - absorbed.Lightning,
                                              clean.Chaos - absorbed.Chaos);

            // Breaking the first plate of a full set starts the regrow timer; otherwise it keeps running.
            double progress = state.IsFull ? 0.0 : state.RegrowProgress;
            state = new PlateState(state.Maximum, state.Intact - 1, progress);
            return new PlateResult(absorbed, remaining.Cleaned(), true);
        }

        /// <summary>
        /// Time passes: broken plates regrow one at a time, one per <see cref="PlateRules.RegrowSeconds"/>. Returns how
        /// many regrew. Does nothing when every plate is intact, or when regrow seconds is 0 (plates don't regrow).
        /// </summary>
        public static int Tick(ref PlateState state, double seconds, in PlateRules rules)
        {
            CheckSeconds(seconds);
            if (state.IsFull)
            {
                state = new PlateState(state.Maximum, state.Maximum, 0.0);
                return 0;
            }
            if (!(seconds > 0.0) || double.IsInfinity(seconds) || !(rules.RegrowSeconds > 0.0))
                return 0;

            double progress = state.RegrowProgress + seconds;
            int missing = state.Maximum - state.Intact;
            double steps = Math.Floor(progress / rules.RegrowSeconds); // no loop: a long pause costs the same as a frame
            if (steps >= missing)
            {
                state = new PlateState(state.Maximum, state.Maximum, 0.0);
                return missing;
            }
            int regrown = (int)steps;
            progress -= regrown * rules.RegrowSeconds;
            state = new PlateState(state.Maximum, state.Intact + regrown, progress > 0.0 ? progress : 0.0);
            return regrown;
        }

        /// <summary>
        /// Changes the number of plates and keeps the same share intact, rounded to the nearest plate (2 of 3 becomes 4
        /// of 6). From a maximum of 0 every plate is intact. Regrow progress carries on while plates are missing.
        /// A maximum below 0 counts as 0.
        /// </summary>
        public static void SetMaximum(ref PlateState state, int maximum)
        {
            int max = maximum > 0 ? maximum : 0;
            int intact = state.Maximum > 0
                ? (int)Math.Floor((double)state.Intact / state.Maximum * max + 0.5)
                : max;
            if (intact > max)
                intact = max;
            state = new PlateState(max, intact, intact >= max ? 0.0 : state.RegrowProgress);
        }

        private static double Clamp01(double v) => v > 0.0 ? (v < 1.0 ? v : 1.0) : 0.0;

        // --- DEBUG-only checks: compiled out of release builds (constant messages for Burst) ---

        [Conditional("DEBUG")]
        private static void CheckDamage(in DamageAmounts damage)
        {
            if (!damage.IsValid)
                throw new ArgumentException("Damage must be finite and 0 or more for every type.", nameof(damage));
        }

        [Conditional("DEBUG")]
        private static void CheckSeconds(double seconds)
        {
            if (!(seconds >= 0.0) || double.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), "Seconds must be finite and 0 or more.");
        }
    }
}
