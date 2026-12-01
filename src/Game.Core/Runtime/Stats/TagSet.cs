using System;

namespace Game.Core.Stats
{
    /// <summary>
    /// A set of tag indices from a <see cref="TagRegistry"/>, stored as 128 bits.
    /// Immutable and allocation-free. Use its methods, never the raw bits,
    /// so the capacity can grow later without touching other code.
    /// </summary>
    public readonly struct TagSet : IEquatable<TagSet>
    {
        public const int Capacity = 128;

        private readonly ulong _lo;
        private readonly ulong _hi;

        private TagSet(ulong lo, ulong hi)
        {
            _lo = lo;
            _hi = hi;
        }

        public static TagSet Empty => default;

        public bool IsEmpty => _lo == 0 && _hi == 0;

        public int Count => PopCount(_lo) + PopCount(_hi);

        public static TagSet Of(int tagIndex) => Empty.With(tagIndex);

        public TagSet With(int tagIndex)
        {
            CheckIndex(tagIndex);
            return tagIndex < 64
                ? new TagSet(_lo | (1UL << tagIndex), _hi)
                : new TagSet(_lo, _hi | (1UL << (tagIndex - 64)));
        }

        public bool Contains(int tagIndex)
        {
            CheckIndex(tagIndex);
            return tagIndex < 64
                ? (_lo & (1UL << tagIndex)) != 0
                : (_hi & (1UL << (tagIndex - 64))) != 0;
        }

        /// <summary>True if every tag in <paramref name="other"/> is in this set. Empty is in every set.</summary>
        public bool ContainsAll(TagSet other) => (other._lo & ~_lo) == 0 && (other._hi & ~_hi) == 0;

        /// <summary>True if the sets share at least one tag.</summary>
        public bool Overlaps(TagSet other) => (_lo & other._lo) != 0 || (_hi & other._hi) != 0;

        public TagSet Union(TagSet other) => new TagSet(_lo | other._lo, _hi | other._hi);

        public static TagSet operator |(TagSet a, TagSet b) => a.Union(b);

        public bool Equals(TagSet other) => _lo == other._lo && _hi == other._hi;
        public override bool Equals(object obj) => obj is TagSet other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(_lo, _hi);
        public static bool operator ==(TagSet a, TagSet b) => a.Equals(b);
        public static bool operator !=(TagSet a, TagSet b) => !a.Equals(b);

        /// <summary>Indices only; use <see cref="TagRegistry.Describe"/> for names.</summary>
        public override string ToString()
        {
            var parts = new System.Collections.Generic.List<string>();
            for (int i = 0; i < Capacity; i++)
            {
                if (Contains(i))
                    parts.Add(i.ToString());
            }
            return "{" + string.Join(", ", parts) + "}";
        }

        private static void CheckIndex(int tagIndex)
        {
            if ((uint)tagIndex >= Capacity)
                throw new ArgumentOutOfRangeException(nameof(tagIndex), tagIndex, $"Tag index must be 0..{Capacity - 1}.");
        }

        private static int PopCount(ulong x)
        {
            // System.Numerics.BitOperations isn't in .NET Standard 2.1.
            int count = 0;
            while (x != 0)
            {
                x &= x - 1;
                count++;
            }
            return count;
        }
    }
}