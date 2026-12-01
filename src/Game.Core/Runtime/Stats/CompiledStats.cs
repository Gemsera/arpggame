using System;

namespace Game.Core.Stats
{
    /// <summary>
    /// Final stat values from <see cref="StatCompiler"/>, one per registry index.
    /// What a value means depends on the stat's kind:
    /// Flat: the final value. Range: <see cref="Min"/> and <see cref="Max"/>
    /// (the indexer gives the min). Increased: total percent (50 = 50% increased).
    /// More: combined percent of all sources (20 and 10 → 32). Flag: 1 or 0.
    /// A stat whose requires weren't met by the context reads 0.
    /// </summary>
    public sealed class CompiledStats
    {
        private readonly float[] _values;
        private readonly float[] _max;

        public StatRegistry Registry { get; }

        /// <summary>The tags these values were compiled for (empty for the character sheet).</summary>
        public TagSet Context { get; internal set; }

        public CompiledStats(StatRegistry registry)
        {
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _values = new float[registry.Count];
            _max = new float[registry.Count];
        }

        /// <summary>The stat's value; the minimum for a range stat.</summary>
        public float this[int statIndex] => _values[statIndex];

        public float Get(string statId) => _values[Registry.GetIndex(statId)];

        /// <summary>Minimum of a range stat; the plain value for any other kind.</summary>
        public float Min(int statIndex) => _values[statIndex];

        /// <summary>Maximum of a range stat; the plain value for any other kind.</summary>
        public float Max(int statIndex)
            => Registry[statIndex].Kind == StatKind.Range ? _max[statIndex] : _values[statIndex];

        /// <summary>True if the value isn't 0. Use for flags.</summary>
        public bool Has(int statIndex) => _values[statIndex] != 0f;

        internal float[] Values => _values;

        /// <summary>Maximums; only meaningful for range stats.</summary>
        internal float[] MaxValues => _max;
    }
}