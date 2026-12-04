namespace Game.Core.Combat
{
    /// <summary>
    /// A life pool as plain data: maximum, current, dead. Blittable, so an ECS component can hold it directly; change
    /// it only through <see cref="LifeMath"/>, which keeps it consistent (0 ≤ current ≤ maximum, dead means 0).
    /// </summary>
    public readonly struct LifeState
    {
        public double Maximum { get; }
        public double Current { get; }
        public bool IsDead { get; }

        internal LifeState(double maximum, double current, bool isDead)
        {
            Maximum = maximum;
            Current = current;
            IsDead = isDead;
        }

        /// <summary>Current life as a share of the maximum, 0 to 1; 0 when the maximum is 0.</summary>
        public double Fraction => Maximum > 0.0 ? Current / Maximum : 0.0;

        public override string ToString() => IsDead ? $"dead (max {Maximum})" : $"{Current}/{Maximum}";
    }
}
