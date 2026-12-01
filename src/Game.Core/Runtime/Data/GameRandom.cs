using System;
using System.Collections.Generic;

namespace Game.Core.Data
{
    /// <summary>
    /// Seeded random numbers (PCG32) that give the same sequence on every platform and runtime,
    /// unlike System.Random. The server uses it for loot and crafting so results can be
    /// reproduced from a seed. Not thread-safe; use one instance per roll or per thread.
    /// </summary>
    public sealed class GameRandom
    {
        private const ulong Multiplier = 6364136223846793005UL;

        private ulong _state;
        private readonly ulong _increment;

        /// <param name="seed">Starting seed.</param>
        /// <param name="stream">Selects one of 2^63 independent sequences for the same seed.</param>
        public GameRandom(ulong seed, ulong stream = 54)
        {
            _increment = (stream << 1) | 1;
            _state = 0;
            NextUInt();
            _state += seed;
            NextUInt();
        }

        /// <summary>A uniformly random 32-bit value.</summary>
        public uint NextUInt()
        {
            ulong old = _state;
            _state = unchecked(old * Multiplier + _increment);
            uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            int rotation = (int)(old >> 59);
            return (xorShifted >> rotation) | (xorShifted << ((-rotation) & 31));
        }

        /// <summary>A uniformly random 64-bit value.</summary>
        public ulong NextULong() => ((ulong)NextUInt() << 32) | NextUInt();

        /// <summary>A uniform integer in [0, maxExclusive), without modulo bias.</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), maxExclusive, "Must be greater than 0.");

            uint bound = (uint)maxExclusive;
            uint threshold = (0u - bound) % bound;
            while (true)
            {
                uint r = NextUInt();
                if (r >= threshold)
                    return (int)(r % bound);
            }
        }

        /// <summary>A uniform integer in [minInclusive, maxInclusive].</summary>
        public int NextInt(int minInclusive, int maxInclusive)
        {
            if (minInclusive > maxInclusive)
                throw new ArgumentOutOfRangeException(nameof(maxInclusive), maxInclusive, "Must be at least minInclusive.");

            long span = (long)maxInclusive - minInclusive + 1;
            return (int)(minInclusive + NextLong(span));
        }

        /// <summary>A uniform integer in [0, maxExclusive), without modulo bias.</summary>
        public long NextLong(long maxExclusive)
        {
            if (maxExclusive <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), maxExclusive, "Must be greater than 0.");

            ulong bound = (ulong)maxExclusive;
            ulong threshold = (0UL - bound) % bound;
            while (true)
            {
                ulong r = NextULong();
                if (r >= threshold)
                    return (long)(r % bound);
            }
        }

        /// <summary>A uniform float in [0, 1).</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>
        /// Picks an index with probability weight / total. Zero weights are never picked.
        /// Returns -1 if every weight is 0 or the list is empty.
        /// </summary>
        public int PickWeighted(IReadOnlyList<long> weights)
        {
            if (weights == null)
                throw new ArgumentNullException(nameof(weights));

            long total = 0;
            for (int i = 0; i < weights.Count; i++)
            {
                if (weights[i] < 0)
                    throw new ArgumentException($"Weight {i} is negative ({weights[i]}).", nameof(weights));
                total = checked(total + weights[i]);
            }
            if (total == 0)
                return -1;

            long roll = NextLong(total);
            for (int i = 0; i < weights.Count; i++)
            {
                if (roll < weights[i])
                    return i;
                roll -= weights[i];
            }
            throw new InvalidOperationException("Unreachable: roll exceeded total weight.");
        }
    }
}