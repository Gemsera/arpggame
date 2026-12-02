using System;
using System.Collections.Generic;

namespace Game.Core.Items
{
    /// <summary>One item class (ring, body_armour, bow...) as defined in data.</summary>
    public sealed class ItemClassDefinition
    {
        public int Index { get; }
        public string Id { get; }

        /// <summary>Inventory size for bases of this class unless a base sets its own.</summary>
        public ItemSize DefaultSize { get; }

        internal ItemClassDefinition(int index, string id, ItemSize defaultSize)
        {
            Index = index;
            Id = id;
            DefaultSize = defaultSize;
        }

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
