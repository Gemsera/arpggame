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
    /// <para>
    /// Flat and range values are already rounded down to the stat's
    /// <see cref="StatDefinition.Decimals"/>: a stat is rounded as soon as it's computed,
    /// before anything reads it. They're stored as float, so display them with
    /// <see cref="StatFormula.Format"/> (round to nearest), never round them down again.
    /// </para>
    /// </summary>
    public sealed class CompiledStats
    {
        private readonly float[] _values;
        private readonly float[] _max;
        private readonly float[] _raw;
        private readonly float[] _rawMax;

        public StatRegistry Registry { get; }

        /// <summary>The tags these values were compiled for (empty for the character sheet).</summary>
        public TagSet Context { get; internal set; }

        public CompiledStats(StatRegistry registry)
        {
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _values = new float[registry.Count];
            _max = new float[registry.Count];
            _raw = new float[registry.Count];
            _rawMax = new float[registry.Count];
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

        /// <summary>
        /// Debugging only; game code must not read this. A flat or range stat's value (the min for
        /// a range) before its own rounding, computed from earlier stats that were already rounded.
        /// It isn't what the stat would be if nothing were rounded. Other kinds aren't rounded, so
        /// this equals the indexer for them.
        /// </summary>
        public float DebugRaw(int statIndex) => IsRounded(statIndex) ? _raw[statIndex] : _values[statIndex];

        /// <summary>Debugging only; the max for a range stat, like <see cref="DebugRaw"/>.</summary>
        public float DebugRawMax(int statIndex)
        {
            StatKind kind = Registry[statIndex].Kind;
            if (kind == StatKind.Range)
                return _rawMax[statIndex];
            return kind == StatKind.Flat ? _raw[statIndex] : _values[statIndex];
        }

        internal float[] Values => _values;

        /// <summary>Maximums; only meaningful for range stats.</summary>
        internal float[] MaxValues => _max;

        /// <summary>Flat and range values before rounding (mins for ranges).</summary>
        internal float[] RawValues => _raw;

        /// <summary>Range maximums before rounding.</summary>
        internal float[] RawMaxValues => _rawMax;

        private bool IsRounded(int statIndex)
        {
            StatKind kind = Registry[statIndex].Kind;
            return kind == StatKind.Flat || kind == StatKind.Range;
        }
    }
}