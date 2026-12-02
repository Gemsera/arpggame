using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;

namespace Game.Core.Items
{
    /// <summary>Where a mod can come from. Crafting only rolls Forge mods.</summary>
    [Flags]
    public enum ModSources : byte
    {
        None = 0,
        Forge = 1,
        Drop = 2,
        Sear = 4,
    }

    /// <summary>A spawn rule: bases with this item tag get this weight (0 blocks the mod).</summary>
    public readonly struct SpawnWeight
    {
        public int ItemTagIndex { get; }
        public int Weight { get; }

        public SpawnWeight(int itemTagIndex, int weight)
        {
            ItemTagIndex = itemTagIndex;
            Weight = weight;
        }
    }

    /// <summary>One tier of a mod: the item level it needs, its weight, and what it grants.</summary>
    public sealed class ModTier
    {
        /// <summary>Lowest item level this tier can roll on (1 or higher).</summary>
        public int Level { get; }

        /// <summary>Relative chance among the mod's tiers allowed at an item level (0 never rolls).</summary>
        public int Weight { get; }

        public IReadOnlyList<StatRoll> Rolls { get; }

        internal ModTier(int level, int weight, IReadOnlyList<StatRoll> rolls)
        {
            Level = level;
            Weight = weight;
            Rolls = rolls;
        }
    }

    /// <summary>
    /// One mod as defined in data. Tiers are ordered by item level, lowest first;
    /// tier index 0 is the weakest.
    /// </summary>
    public sealed class ModDefinition
    {
        public int Index { get; }
        public string Id { get; }

        /// <summary>Index into <see cref="ModRegistry.Groups"/>; an item holds at most one mod per group.</summary>
        public int GroupIndex { get; }

        /// <summary>Mod tags; resonators target these.</summary>
        public TagSet Tags { get; }

        /// <summary>Mod category indices; the mod counts toward the cap of each.</summary>
        public IReadOnlyList<int> Categories { get; }

        public ModSources Sources { get; }

        /// <summary>Spawn rules in order; the first whose item tag the base has decides the weight.</summary>
        public IReadOnlyList<SpawnWeight> Spawn { get; }

        public IReadOnlyList<ModTier> Tiers { get; }

        internal ModDefinition(int index, string id, int groupIndex, TagSet tags, IReadOnlyList<int> categories,
                               ModSources sources, IReadOnlyList<SpawnWeight> spawn, IReadOnlyList<ModTier> tiers)
        {
            Index = index;
            Id = id;
            GroupIndex = groupIndex;
            Tags = tags;
            Categories = categories;
            Sources = sources;
            Spawn = spawn;
            Tiers = tiers;
        }

        /// <summary>
        /// Spawn weight on a base with these item tags: the first matching rule's weight,
        /// or 0 if no rule matches (the mod can't spawn there).
        /// </summary>
        public int SpawnWeightFor(TagSet baseTags)
        {
            foreach (SpawnWeight rule in Spawn)
            {
                if (baseTags.Contains(rule.ItemTagIndex))
                    return rule.Weight;
            }
            return 0;
        }

        public override string ToString() => Id;
    }

    /// <summary>
    /// All mods, with integer indices in ordinal id order, plus their groups.
    /// Built by <see cref="ModLoader"/>. Indices are runtime-only: persist ids.
    /// </summary>
    public sealed class ModRegistry
    {
        private readonly ModDefinition[] _mods;
        private readonly Dictionary<string, int> _indexById;

        /// <summary>Mod groups, in ordinal id order.</summary>
        public IdRegistry Groups { get; }

        /// <summary>The stat registry the mods' rolls index into (the one they were loaded against).</summary>
        public StatRegistry Stats { get; }

        internal ModRegistry(ModDefinition[] mods, IdRegistry groups, StatRegistry stats)
        {
            _mods = mods;
            Groups = groups;
            Stats = stats;
            _indexById = new Dictionary<string, int>(mods.Length, StringComparer.Ordinal);
            for (int i = 0; i < mods.Length; i++)
                _indexById.Add(mods[i].Id, i);
        }

        public int Count => _mods.Length;

        public IReadOnlyList<ModDefinition> All => _mods;

        public ModDefinition this[int index] => _mods[index];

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
                throw new KeyNotFoundException($"Unknown mod '{id}'.");
            return index;
        }
    }
}