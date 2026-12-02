using System;
using System.Collections.Generic;
using Game.Core.Stats;

namespace Game.Core.Items
{
    /// <summary>One item class (ring, body_armour, bow...) as defined in data.</summary>
    public sealed class ItemClassDefinition
    {
        private readonly int[] _propertyStats;

        public int Index { get; }
        public string Id { get; }

        /// <summary>Inventory size for bases of this class unless a base sets its own.</summary>
        public ItemSize DefaultSize { get; }

        /// <summary>
        /// Stat indices of the local flat or range stats this class's bases may set as base
        /// properties (body_armour: local_armour, ...), in stat index order. Empty for classes
        /// with no base properties (rings).
        /// </summary>
        public IReadOnlyList<int> PropertyStats => _propertyStats;

        internal ItemClassDefinition(int index, string id, ItemSize defaultSize, int[] propertyStats)
        {
            Index = index;
            Id = id;
            DefaultSize = defaultSize;
            _propertyStats = propertyStats ?? Array.Empty<int>();
        }

        /// <summary>Whether bases of this class may set the stat as a base property.</summary>
        public bool AllowsProperty(int statIndex) => Array.IndexOf(_propertyStats, statIndex) >= 0;

        public override string ToString() => Id;
    }

    /// <summary>
    /// Immutable table of item classes in ordinal id order.
    /// Indices are runtime-only: persist and send class ids, never indices.
    /// </summary>
    public sealed class ItemClassRegistry
    {
        private readonly ItemClassDefinition[] _classes;
        private readonly Dictionary<string, int> _indexById;

        internal ItemClassRegistry(ItemClassDefinition[] classes)
        {
            _classes = classes;
            _indexById = new Dictionary<string, int>(classes.Length, StringComparer.Ordinal);
            for (int i = 0; i < classes.Length; i++)
                _indexById.Add(classes[i].Id, i);
        }

        public int Count => _classes.Length;

        public IReadOnlyList<ItemClassDefinition> All => _classes;

        public ItemClassDefinition this[int index] => _classes[index];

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
                throw new KeyNotFoundException($"Unknown item class '{id}'.");
            return index;
        }
    }
}
