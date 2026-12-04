using System;

namespace Game.Core.Data
{
    /// <summary>
    /// Seeded random numbers (PCG32) as a plain struct: two ulongs, no references. The same algorithm and seeding as
    /// <see cref="GameRandom"/>, which wraps one, so both give the same sequence for the same seed and stream. Pure
    /// combat code (hit rolls, crit rolls, damage rolls) takes one by <c>ref</c>, which works in ECS systems and
    /// Burst-compiled jobs.
    /// </summary>
    /// <remarks>
    /// The Next methods change the struct: call them on a variable or a <c>ref</c>, never on a copy you mean to keep
    /// in step. Exceptions use constant messages, which Burst accepts.
    /// </remarks>
    public struct RandomState
    {
        private const ulong Multiplier = 6364136223846793005UL;

        private ulong _state;
        private ulong _increment;

        /// <param name="seed">Starting seed.</param>
        /// <param name="stream">Selects one of 2^63 independent sequences for the same seed.</param>
        public static RandomState Create(ulong seed, ulong stream = 54)
        {
            var r = new RandomState { _increment = (stream << 1) | 1, _state = 0 };
            r.NextUInt();
            r._state += seed;
            r.NextUInt();
            return r;
        }

        /// <summary>False for <c>default(RandomState)</c>, which was never seeded.</summary>
        public bool IsSeeded => (_increment & 1) == 1;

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
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Must be greater than 0.");

            uint bound = (uint)maxExclusive;
            uint threshold = (0u - bound) % bound;
            while (true)
            {
                uint r = NextUInt();
                if (r >= threshold)
                    return (int)(r % bound);
            }
        }

        /// <summary>A uniform integer in [0, maxExclusive), without modulo bias.</summary>
        public long NextLong(long maxExclusive)
        {
            if (maxExclusive <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Must be greater than 0.");

            ulong bound = (ulong)maxExclusive;
            ulong threshold = (0UL - bound) % bound;
            while (true)
            {
                ulong r = NextULong();
                if (r >= threshold)
                    return (long)(r % bound);
            }
        }

        /// <summary>A uniform float in [0, 1), from 24 random bits.</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>A uniform double in [0, 1), from 53 random bits (two 32-bit draws).</summary>
        public double NextDouble() => (NextULong() >> 11) * (1.0 / 9007199254740992.0);
    }
}
