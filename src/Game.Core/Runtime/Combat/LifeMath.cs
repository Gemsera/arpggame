using System;
using System.Diagnostics;

namespace Game.Core.Combat
{
    /// <summary>
    /// What happened when damage reached a life pool. <see cref="Died"/> is true exactly once per pool: on the hit that
    /// killed it. Damage to a pool that was already dead takes nothing and says so (<see cref="WasAlreadyDead"/>).
    /// Blittable.
    /// </summary>
    public readonly struct LifeDamageResult
    {
        /// <summary>Life actually lost: the damage, or the life that was left if the damage was more.</summary>
        public double Taken { get; }

        /// <summary>True for the hit that killed the pool, never again after.</summary>
        public bool Died { get; }

        /// <summary>True if the pool was already dead; nothing was taken.</summary>
        public bool WasAlreadyDead { get; }

        /// <summary>How it died; only meaningful when <see cref="Died"/> is true (default otherwise).</summary>
        public DeathInfo Death { get; }

        internal LifeDamageResult(double taken, bool died, bool wasAlreadyDead, DeathInfo death)
        {
            Taken = taken;
            Died = died;
            WasAlreadyDead = wasAlreadyDead;
            Death = death;
        }
    }

    /// <summary>
    /// Life pool rules as pure functions over <see cref="LifeState"/>: numbers in, numbers out, no allocations, so they
    /// can run inside ECS systems and Burst-compiled jobs. <see cref="LifePool"/> wraps them for ordinary code.
    /// </summary>
    /// <remarks>
    /// Bad inputs (NaN, infinite or negative maximums, invalid damage) throw in DEBUG builds, which the Unity editor and
    /// development builds are, so they're caught during development; the checks are compiled out of release builds,
    /// where bad inputs are clamped instead (damage and maximums below 0 or NaN count as 0). The messages are constant
    /// strings, which Burst accepts.
    /// </remarks>
    public static class LifeMath
    {
        /// <summary>
        /// Life left at or below this counts as none, so a hit that leaves 1e-12 life after double rounding kills
        /// instead of leaving an unkillable sliver. The same tolerance stat rounding uses.
        /// </summary>
        public const double DeathEpsilon = 1e-9;

        /// <summary>A full, living pool. A maximum below 0 (or NaN) counts as 0.</summary>
        public static LifeState Create(double maximum)
        {
            CheckMaximum(maximum);
            double max = Clean(maximum);
            return new LifeState(max, max, false);
        }

        /// <summary>
        /// A pool from stored values (a save, a network snapshot), made consistent: the maximum as in
        /// <see cref="Create"/>, current clamped to 0..maximum, and a dead pool at 0.
        /// </summary>
        public static LifeState FromValues(double maximum, double current, bool isDead)
        {
            CheckMaximum(maximum);
            CheckCurrent(current);
            double max = Clean(maximum);
            if (isDead)
                return new LifeState(max, 0.0, true);
            double cur = Clean(current);
            return new LifeState(max, cur > max ? max : cur, false);
        }

        /// <summary>
        /// Takes a hit's damage (after mitigation and plates) from life. If life runs out it dies: current goes to 0
        /// and the result carries the <see cref="DeathInfo"/> (the damage's main type, the ailment, the overkill, and the
        /// overkill as a fraction of the maximum life).
        /// A hit with no damage changes nothing and can't kill. A dead pool takes nothing.
        /// </summary>
        public static LifeDamageResult TakeDamage(ref LifeState state, in DamageAmounts damage, Ailment ailment)
        {
            CheckDamage(damage);
            if (state.IsDead)
                return new LifeDamageResult(0.0, false, true, default);

            double total = damage.Total;
            if (!(total > 0.0))
                return new LifeDamageResult(0.0, false, false, default);

            double left = state.Current - total;
            if (left > DeathEpsilon)
            {
                state = new LifeState(state.Maximum, left, false);
                return new LifeDamageResult(total, false, false, default);
            }

            double taken = state.Current;
            double overkill = total - taken;
            var death = new DeathInfo(damage.MainType, ailment, overkill, DeathInfo.FractionOf(overkill, state.Maximum));
            state = new LifeState(state.Maximum, 0.0, true);
            return new LifeDamageResult(taken, true, false, death);
        }

        /// <summary>
        /// Changes the maximum and keeps the same fraction of life (half life stays half life), so gaining or losing an
        /// aura never kills or heals. A pool whose old maximum was 0 becomes full. A dead pool stays dead at 0.
        /// A maximum below 0 (or NaN) counts as 0.
        /// </summary>
        public static void SetMaximum(ref LifeState state, double maximum)
        {
            CheckMaximum(maximum);
            double max = Clean(maximum);
            if (max == state.Maximum)
                return; // nothing to scale; avoids drifting current life by a rounding step
            if (state.IsDead)
            {
                state = new LifeState(max, 0.0, true);
                return;
            }
            double current = state.Maximum > 0.0 ? state.Current / state.Maximum * max : max;
            if (current > max)
                current = max; // rounding can't push it over
            state = new LifeState(max, current, false);
        }

        private static double Clean(double value) => value > 0.0 && value < double.PositiveInfinity ? value : 0.0;

        // --- DEBUG-only checks: compiled out of release builds (constant messages for Burst) ---

        [Conditional("DEBUG")]
        private static void CheckMaximum(double maximum)
        {
            if (!(maximum >= 0.0) || double.IsInfinity(maximum))
                throw new ArgumentOutOfRangeException(nameof(maximum), "Maximum life must be finite and 0 or more.");
        }

        [Conditional("DEBUG")]
        private static void CheckCurrent(double current)
        {
            if (!(current >= 0.0) || double.IsInfinity(current))
                throw new ArgumentOutOfRangeException(nameof(current), "Current life must be finite and 0 or more.");
        }

        [Conditional("DEBUG")]
        private static void CheckDamage(in DamageAmounts damage)
        {
            if (!damage.IsValid)
                throw new ArgumentException("Damage must be finite and 0 or more for every type.", nameof(damage));
        }
    }
}
