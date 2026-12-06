using Game.Core.Data;
using Unity.Entities;

namespace Game.Combat
{
    /// <summary>
    /// The server's random streams, one per purpose, from one seed (<see cref="RandomStreams"/>). Server only: the server
    /// owns all randomness, clients only show results. Systems take a stream by <c>ref</c> from this singleton.
    /// </summary>
    public struct ServerRandom : IComponentData
    {
        /// <summary>The session's seed, logged at start so a session can be replayed later.</summary>
        public ulong Seed;

        /// <summary>Hit, crit and damage rolls.</summary>
        public RandomState Combat;

        /// <summary>Loot generation.</summary>
        public RandomState Loot;

        /// <summary>Dev console rolls (give, drop), so testing never moves the loot or combat rolls.</summary>
        public RandomState Dev;
    }
}
