using System;
using System.Collections.Generic;
using Game.Core.Stats;

namespace Game.Core.Items
{
    /// <summary>
    /// One item base type (e.g. Iron Ring) as defined in data. Bases carry no mod cap:
    /// that belongs to each item, set when it is created.
    /// </summary>
    public sealed class ItemBaseDefinition
    {
        public int Index { get; }
        public string Id { get; }

        /// <summary>Index into <c>GameData.ItemClasses</c>.</summary>
        public int ClassIndex { get; }

        /// <summary>Item tags; mod spawn weights match against these.</summary>
        public TagSet Tags { get; }

        /// <summary>Lowest monster/area level this base can drop at (1 or higher).</summary>
        public int DropLevel { get; }

        /// <summary>Relative chance among bases allowed at an item level (0 never drops; default 1000).</summary>
        public int DropWeight { get; }

        /// <summary>Fixed implicit grants. No crafting step adds, changes or removes them.</summary>
        public IReadOnlyList<StatGrant> Implicits { get; }

        /// <summary>Inventory size: the base's own "size", or its class's default.</summary>
        public ItemSize Size { get; }

        /// <summary>Level and attributes needed to use the item (all 0 when the base sets none).</summary>
        public ItemRequirements Requirements { get; }

        /// <summary>
        /// Base properties: the base values of local flat or range stats (plate_vest: local_armour 200;
        /// a weapon: local_physical_damage 40-60, local_attack_speed 1.5...), one grant per stat, in
        /// stat index order. Local mods are applied on top when the item computes its final values.
        /// </summary>
        public IReadOnlyList<StatGrant> Properties { get; }

        internal ItemBaseDefinition(int index, string id, int classIndex, TagSet tags, int dropLevel, int dropWeight,
                                    IReadOnlyList<StatGrant> implicits, ItemSize size, ItemRequirements requirements,
                                    IReadOnlyList<StatGrant> properties)
        {
            Index = index;
            Id = id;
            ClassIndex = classIndex;
            Tags = tags;
            DropLevel = dropLevel;
            DropWeight = dropWeight;
            Implicits = implicits;
            Size = size;
            Requirements = requirements;
            Properties = properties;
        }

        /// <summary>The base property for a stat, if the base sets one.</summary>
        public bool TryGetProperty(int statIndex, out StatGrant property)
        {
            for (int i = 0; i < Properties.Count; i++)
            {
                if (Properties[i].StatIndex == statIndex)
                {
                    property = Properties[i];
                    return true;
                }
            }
            property = default;
            return false;
        }

        public override string ToString() => Id;
    }

    /// <summary>
    /// All item bases, with integer indices in ordinal id order. Built by <see cref="ItemBaseLoader"/>.
    /// Indices are runtime-only: persist and send base ids, never indices.
    /// </summary>
    public sealed class ItemBaseRegistry
    {
        private readonly ItemBaseDefinition[] _bases;
        private readonly Dictionary<string, int> _indexById;

        internal ItemBaseRegistry(ItemBaseDefinition[] bases)
        {
            _bases = bases;
            _indexById = new Dictionary<string, int>(bases.Length, StringComparer.Ordinal);
            for (int i = 0; i < bases.Length; i++)
                _indexById.Add(bases[i].Id, i);
        }

        public int Count => _bases.Length;

        public IReadOnlyList<ItemBaseDefinition> All => _bases;

        public ItemBaseDefinition this[int index] => _bases[index];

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
                throw new KeyNotFoundException($"Unknown item base '{id}'.");
            return index;
        }
    }
}