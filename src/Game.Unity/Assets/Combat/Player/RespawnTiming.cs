using System;

namespace Game.Combat
{
    /// <summary>
    /// Respawn timing in simulation ticks, shared by the server (when to respawn) and clients (the countdown). Both count
    /// from the replicated tick of death (<see cref="PlayerDeathClock"/>) with the delay from the combat rules, so a
    /// client's countdown follows the server's clock instead of a local timer that drifts with latency.
    /// </summary>
    public static class RespawnTiming
    {
        /// <summary>Netcode's default simulation tick rate, used when no tick rate is set.</summary>
        public const int DefaultTickRate = 60;

        /// <summary>The respawn delay in whole ticks, rounded up; 0 for a delay not above 0 (or not finite).</summary>
        public static uint DelayTicks(double delaySeconds, int tickRate)
        {
            if (!(delaySeconds > 0.0) || double.IsInfinity(delaySeconds))
                return 0;
            double ticks = Math.Ceiling(delaySeconds * SafeRate(tickRate) - 1e-9);
            return ticks >= uint.MaxValue ? uint.MaxValue : (uint)ticks;
        }

        /// <summary>True once <paramref name="ticksSinceDeath"/> has reached the delay.</summary>
        public static bool IsDue(int ticksSinceDeath, double delaySeconds, int tickRate)
            => ticksSinceDeath >= 0 && (uint)ticksSinceDeath >= DelayTicks(delaySeconds, tickRate);

        /// <summary>
        /// Seconds left until the respawn, 0 once due. A negative tick count (the client's estimate of the server tick is
        /// behind the death tick) counts as just died.
        /// </summary>
        public static float RemainingSeconds(int ticksSinceDeath, double delaySeconds, int tickRate)
        {
            long left = (long)DelayTicks(delaySeconds, tickRate) - Math.Max(ticksSinceDeath, 0);
            return left > 0 ? (float)left / SafeRate(tickRate) : 0f;
        }

        private static int SafeRate(int tickRate) => tickRate > 0 ? tickRate : DefaultTickRate;
    }
}
