namespace Game.Core.Data
{
    /// <summary>
    /// The server's random streams, one per purpose, all from one seed. Each purpose is its own PCG32 stream, so the
    /// numbers one purpose draws never shift another's: loot results don't depend on how many combat rolls happened first.
    /// </summary>
    /// <remarks>
    /// Stream numbers are part of what makes a seed reproducible: never renumber an existing stream. New purposes take new
    /// numbers.
    /// </remarks>
    public static class RandomStreams
    {
        /// <summary>Hit, crit and damage rolls.</summary>
        public const ulong CombatStream = 1;

        /// <summary>Loot generation.</summary>
        public const ulong LootStream = 2;

        /// <summary>Dev console commands (give, drop): their rolls never move the loot or combat streams.</summary>
        public const ulong DevStream = 3;

        /// <summary>The combat stream for a seed.</summary>
        public static RandomState Combat(ulong seed) => RandomState.Create(seed, CombatStream);

        /// <summary>The loot stream for a seed.</summary>
        public static RandomState Loot(ulong seed) => RandomState.Create(seed, LootStream);

        /// <summary>The dev console stream for a seed.</summary>
        public static RandomState Dev(ulong seed) => RandomState.Create(seed, DevStream);
    }
}
