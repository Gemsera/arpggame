namespace Game.Core.Combat
{
    /// <summary>
    /// A life pool for ordinary code: a <see cref="LifeState"/> and the <see cref="LifeMath"/> rules around it. Death
    /// isn't an event: <see cref="TakeDamage"/> returns it as data for the caller to handle (spawn loot, play the
    /// effect, send it to clients), which maps to ECS events and the server the same way.
    /// </summary>
    public sealed class LifePool
    {
        private LifeState _state;

        /// <summary>A full pool. A maximum below 0 (or NaN) counts as 0.</summary>
        public LifePool(double maximum) => _state = LifeMath.Create(maximum);

        /// <summary>The pool as plain data, e.g. to copy into an ECS component.</summary>
        public LifeState State => _state;

        public double Maximum => _state.Maximum;
        public double Current => _state.Current;
        public bool IsDead => _state.IsDead;

        /// <summary>Current life as a share of the maximum, 0 to 1.</summary>
        public double Fraction => _state.Fraction;

        /// <summary>Takes a hit's damage; see <see cref="LifeMath.TakeDamage"/>.</summary>
        public LifeDamageResult TakeDamage(in DamageAmounts damage, Ailment ailment = Ailment.None)
            => LifeMath.TakeDamage(ref _state, damage, ailment);

        /// <summary>Changes the maximum, keeping the fraction of life; see <see cref="LifeMath.SetMaximum"/>.</summary>
        public void SetMaximum(double maximum) => LifeMath.SetMaximum(ref _state, maximum);

        public override string ToString() => _state.ToString();
    }
}
