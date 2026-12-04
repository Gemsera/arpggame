using System;

namespace Game.Core.Combat
{
    /// <summary>
    /// A life pool for ordinary code: a <see cref="LifeState"/> and the <see cref="LifeMath"/> rules around it. Death
    /// isn't an event: <see cref="TakeDamage"/> returns it as data for the caller to handle (spawn loot, play the
    /// effect, send it to clients), which maps to ECS events and the server the same way.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="LifeMath"/>, which clamps bad input in release builds, this always throws for it: NaN, infinite
    /// or negative maximums, and damage that isn't <see cref="DamageAmounts.IsValid"/>. Ordinary code gets told at once.
    /// </remarks>
    public sealed class LifePool
    {
        private LifeState _state;

        /// <summary>A full pool. Throws for a NaN, infinite or negative maximum.</summary>
        public LifePool(double maximum)
        {
            CheckMaximum(maximum);
            _state = LifeMath.Create(maximum);
        }

        /// <summary>The pool as plain data, e.g. to copy into an ECS component.</summary>
        public LifeState State => _state;

        internal ref LifeState StateRef => ref _state;

        public double Maximum => _state.Maximum;
        public double Current => _state.Current;
        public bool IsDead => _state.IsDead;

        /// <summary>Current life as a share of the maximum, 0 to 1.</summary>
        public double Fraction => _state.Fraction;

        /// <summary>
        /// Takes a hit's damage; see <see cref="LifeMath.TakeDamage"/>. Throws (changing nothing) for damage with a NaN,
        /// infinite or negative amount.
        /// </summary>
        public LifeDamageResult TakeDamage(in DamageAmounts damage, Ailment ailment = Ailment.None)
        {
            if (!damage.IsValid)
                throw new ArgumentException($"Damage must be finite and 0 or more for every type; got {damage}.", nameof(damage));
            return LifeMath.TakeDamage(ref _state, damage, ailment);
        }

        /// <summary>
        /// Changes the maximum, keeping the fraction of life; see <see cref="LifeMath.SetMaximum"/>. Throws (changing
        /// nothing) for a NaN, infinite or negative maximum.
        /// </summary>
        public void SetMaximum(double maximum)
        {
            CheckMaximum(maximum);
            LifeMath.SetMaximum(ref _state, maximum);
        }

        private static void CheckMaximum(double maximum)
        {
            if (!(maximum >= 0.0) || double.IsInfinity(maximum))
                throw new ArgumentOutOfRangeException(nameof(maximum), maximum, "Maximum life must be finite and 0 or more.");
        }

        public override string ToString() => _state.ToString();
    }
}
