using System;
using System.Collections.Generic;

namespace Game.Core.Data
{
    /// <summary>
    /// Seeded random numbers (PCG32) that give the same sequence on every platform and runtime,
    /// unlike System.Random. The server uses it for loot and crafting so results can be
    /// reproduced from a seed. Not thread-safe; use one instance per roll or per thread.
    /// </summary>
    /// <remarks>
    /// A class around a <see cref="RandomState"/>, which holds the algorithm. Pure combat code takes the struct by
    /// <c>ref</c>; <see cref="State"/> hands this instance's state to such code and back.
    /// </remarks>
    public sealed class GameRandom
    {
        private RandomState _state;

        /// <param name="seed">Starting seed.</param>
        /// <param name="stream">Selects one of 2^63 independent sequences for the same seed.</param>
        public GameRandom(ulong seed, ulong stream = 54)
        {
            _state = RandomState.Create(seed, stream);
        }

        /// <summary>
        /// This instance's state, by reference: pass it to code that takes <c>ref RandomState</c>, and the numbers it
        /// draws advance this instance too.
        /// </summary>
        public ref RandomState State => ref _state;

        /// <summary>A uniformly random 32-bit value.</summary>
        public uint NextUInt() => _state.NextUInt();

        /// <summary>A uniformly random 64-bit value.</summary>
        public ulong NextULong() => _state.NextULong();

        /// <summary>A uniform integer in [0, maxExclusive), without modulo bias.</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), maxExclusive, "Must be greater than 0.");
            return _state.NextInt(maxExclusive);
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
            return _state.NextLong(maxExclusive);
        }

        /// <summary>A uniform float in [0, 1).</summary>
        public float NextFloat() => _state.NextFloat();

        /// <summary>A uniform double in [0, 1), from 53 random bits.</summary>
        public double NextDouble() => _state.NextDouble();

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