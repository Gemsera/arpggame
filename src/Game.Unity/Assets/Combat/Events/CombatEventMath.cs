using Game.Core.Combat;

namespace Game.Combat
{
    /// <summary>
    /// How combat event values look after they travel to clients, so the server can decide things from exactly what the
    /// clients will see.
    /// </summary>
    public static class CombatEventMath
    {
        /// <summary>
        /// The damage as clients receive it: each type rounded to a float, as in <see cref="HitEventRpc"/>, and read back
        /// as a double.
        /// </summary>
        /// <remarks>
        /// The server takes the main damage type (<see cref="DamageAmounts.MainType"/>) from this, and clients take it
        /// from the received floats with the same rule, so a hit's main type is the same on both sides even when two
        /// types differ by less than a float can hold (they become a tie, and the tie goes to the same type on both).
        /// That keeps the death overlay (resolved from the server's type) and the damage number colour (from the
        /// client's) in agreement.
        /// </remarks>
        public static DamageAmounts AsSent(in DamageAmounts damage)
            => new DamageAmounts((float)damage.Physical, (float)damage.Fire, (float)damage.Cold,
                                 (float)damage.Lightning, (float)damage.Chaos);
    }
}
