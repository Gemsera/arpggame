using System;
using System.Collections.Generic;

namespace Game.Core.Stats
{
    /// <summary>
    /// Immutable table of all stats. Built once by <see cref="StatRegistryBuilder"/>.
    /// Indices are runtime-only: persist and send stat IDs, never indices.
    /// </summary>
    public sealed class StatRegistry
    {
        private readonly StatDefinition[] _stats;
        private readonly Dictionary<string, int> _indexById;

        internal StatRegistry(StatDefinition[] stats)
        {
            _stats = stats;
            _indexById = new Dictionary<string, int>(stats.Length, StringComparer.Ordinal);
            for (int i = 0; i < stats.Length; i++)
                _indexById.Add(stats[i].Id, i);
        }

        public int Count => _stats.Length;

        public IReadOnlyList<StatDefinition> All => _stats;

        public StatDefinition this[int index] => _stats[index];

        public bool TryGetIndex(string id, out int index)
        {
            if (id == null)
            {
                index = -1;
                return false;
            }
            return _indexById.TryGetValue(id, out index);
        }

        public int GetIndex(string id)
        {
            if (!TryGetIndex(id, out int index))
                throw new KeyNotFoundException($"Unknown stat '{id}'.");
            return index;
        }
    }
}