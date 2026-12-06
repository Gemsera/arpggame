using System.Collections.Generic;

namespace Game.Dev
{
    /// <summary>
    /// How many dev commands each connection may run per tick (<see cref="PerConnectionPerTick"/>). Pure, for tests.
    /// </summary>
    public sealed class DevCommandBudget
    {
        public const int PerConnectionPerTick = 4;

        private readonly Dictionary<int, int> _used = new Dictionary<int, int>();

        /// <summary>Starts a new tick: every connection has its full budget again.</summary>
        public void NextTick() => _used.Clear();

        /// <summary>
        /// True and counts one command when the connection has budget left. False when it hasn't;
        /// <paramref name="firstRefusal"/> is then true only for the first refusal this tick, so the sender is told once.
        /// </summary>
        public bool TryTake(int networkId, out bool firstRefusal)
        {
            int used = _used.TryGetValue(networkId, out int n) ? n : 0;
            _used[networkId] = used + 1;
            firstRefusal = used == PerConnectionPerTick;
            return used < PerConnectionPerTick;
        }
    }
}
