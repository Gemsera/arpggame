using System;
using System.Collections.Generic;
using Game.Core.Data;

namespace Game.Core.Items
{
    /// <summary>One rolled mod as ids: the mod's id, its tier index and its rolled values.</summary>
    public sealed class ModSnapshot
    {
        private readonly RolledValue[] _values;

        public string ModId { get; }
        public int TierIndex { get; }
        public IReadOnlyList<RolledValue> Values => _values;

        public ModSnapshot(string modId, int tierIndex, IReadOnlyList<RolledValue> values)
        {
            ModId = modId ?? throw new ArgumentNullException(nameof(modId));
            if (values == null)
                throw new ArgumentNullException(nameof(values));
            TierIndex = tierIndex;
            _values = new RolledValue[values.Count];
            for (int i = 0; i < values.Count; i++)
                _values[i] = values[i];
        }
    }

    /// <summary>
    /// An item as ids, for sending to a client (and later saving): base id, item level, mod cap, identified, rarity and
    /// mods (mod id, tier, values). Registry indices are runtime-only, so none appear here.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="From"/> leaves out an unidentified item's mods (the client mustn't see them) but keeps its
    /// <see cref="Rarity"/>, which the client then shows instead of the rarity its mod-less copy would derive. An item
    /// built from such a snapshot (<see cref="TryBuild"/>) has no mods, so its properties are the base's and its
    /// implicits'.
    /// </para>
    /// <para>
    /// Room to grow: <see cref="Format"/> is the snapshot's format version (<see cref="CurrentFormat"/> now), and
    /// <see cref="Children"/> is reserved for items socketed inside this one (gem clusters, jewels). Both are carried
    /// but unused in U8: <see cref="TryBuild"/> refuses another format and any children.
    /// </para>
    /// </remarks>
    public sealed class ItemSnapshot
    {
        /// <summary>The format this code writes and reads.</summary>
        public const byte CurrentFormat = 1;

        private readonly ModSnapshot[] _mods;
        private readonly ItemSnapshot[] _children;

        public byte Format { get; }
        public string BaseId { get; }
        public int ItemLevel { get; }
        public int ModCap { get; }
        public bool IsIdentified { get; }

        /// <summary>The item's rarity, sent even when its mods are hidden.</summary>
        public ItemRarity Rarity { get; }

        /// <summary>The mods in item order; empty for an unidentified item from <see cref="From"/>.</summary>
        public IReadOnlyList<ModSnapshot> Mods => _mods;

        /// <summary>Reserved for socketed items; always empty in U8.</summary>
        public IReadOnlyList<ItemSnapshot> Children => _children;

        public ItemSnapshot(string baseId, int itemLevel, int modCap, bool isIdentified, ItemRarity rarity,
                            IReadOnlyList<ModSnapshot> mods, IReadOnlyList<ItemSnapshot> children = null,
                            byte format = CurrentFormat)
        {
            BaseId = baseId ?? throw new ArgumentNullException(nameof(baseId));
            if (mods == null)
                throw new ArgumentNullException(nameof(mods));
            ItemLevel = itemLevel;
            ModCap = modCap;
            IsIdentified = isIdentified;
            Rarity = rarity;
            Format = format;
            _mods = Copy(mods);
            _children = children == null ? Array.Empty<ItemSnapshot>() : Copy(children);
        }

        /// <summary>The item as the client may see it: an unidentified item's mods are left out.</summary>
        /// <param name="item">The item.</param>
        /// <param name="mods">The mod registry the item was made with (for the mod ids).</param>
        public static ItemSnapshot From(Item item, ModRegistry mods)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (mods == null)
                throw new ArgumentNullException(nameof(mods));

            var list = new List<ModSnapshot>(item.IsIdentified ? item.Mods.Count : 0);
            if (item.IsIdentified)
            {
                foreach (RolledMod m in item.Mods)
                    list.Add(new ModSnapshot(mods[m.ModIndex].Id, m.TierIndex, m.Values));
            }
            return new ItemSnapshot(item.Base.Id, item.ItemLevel, item.ModCap, item.IsIdentified, item.Rarity, list);
        }

        /// <summary>
        /// Makes the item this snapshot describes. False, with every problem found (not only the first), when the
        /// snapshot doesn't fit the data: another format, children, an unknown base or mod, a bad level, cap, tier or
        /// value count, a rarity that doesn't match an identified item's mods, or a mod the item can't hold.
        /// </summary>
        public bool TryBuild(GameData data, out Item item, out IReadOnlyList<string> errors)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            item = null;
            var problems = new List<string>();

            if (Format != CurrentFormat)
                problems.Add($"Snapshot format {Format} isn't supported (this build reads {CurrentFormat}).");
            if (_children.Length > 0)
                problems.Add($"The snapshot has {_children.Length} socketed item(s); socket contents aren't supported yet.");

            bool baseKnown = data.ItemBases.TryGetIndex(BaseId, out int baseIndex);
            if (!baseKnown)
                problems.Add($"Unknown item base '{BaseId}'.");
            if (ItemLevel < 1)
                problems.Add($"Item level must be 1 or higher; got {ItemLevel}.");
            if (ModCap < 0)
                problems.Add($"Mod cap can't be negative; got {ModCap}.");
            else if (_mods.Length > ModCap)
                problems.Add($"{_mods.Length} mod(s) exceed the mod cap of {ModCap}.");
            if (IsIdentified && Rarity != RarityFor(_mods.Length))
                problems.Add($"Rarity {Rarity} doesn't match {_mods.Length} mod(s) on an identified item.");

            var modIndices = new int[_mods.Length];
            for (int i = 0; i < _mods.Length; i++)
            {
                ModSnapshot m = _mods[i];
                modIndices[i] = -1;
                if (!data.Mods.TryGetIndex(m.ModId, out int modIndex))
                {
                    problems.Add($"Mod {i}: unknown mod '{m.ModId}'.");
                    continue;
                }
                ModDefinition def = data.Mods[modIndex];
                if (m.TierIndex < 0 || m.TierIndex >= def.Tiers.Count)
                {
                    problems.Add($"Mod {i}: '{m.ModId}' has {def.Tiers.Count} tier(s); tier index {m.TierIndex} isn't one.");
                    continue;
                }
                int rolls = def.Tiers[m.TierIndex].Rolls.Count;
                if (m.Values.Count != rolls)
                {
                    problems.Add($"Mod {i}: '{m.ModId}' tier {m.TierIndex} has {rolls} roll(s); got {m.Values.Count} value(s).");
                    continue;
                }
                modIndices[i] = modIndex;
            }

            if (problems.Count == 0)
            {
                var built = new Item(data.ItemBases[baseIndex], ItemLevel, ModCap, data.Mods, data.ModCategories);
                for (int i = 0; i < _mods.Length; i++)
                {
                    if (!built.CanAdd(modIndices[i], _mods[i].TierIndex, out string reason))
                    {
                        problems.Add($"Mod {i}: {reason}");
                        continue;
                    }
                    try
                    {
                        built.AddMod(new RolledMod(modIndices[i], _mods[i].TierIndex, _mods[i].Values));
                    }
                    catch (ArgumentException e) // a value outside its roll's range
                    {
                        problems.Add($"Mod {i}: {FirstLine(e.Message)}");
                    }
                }
                if (!IsIdentified)
                    built.MarkUnidentified();
                if (problems.Count == 0)
                    item = built;
            }

            errors = problems;
            return problems.Count == 0;
        }

        /// <summary>The rarity a mod count gives; must match <see cref="Item.Rarity"/> (a test checks they agree).</summary>
        internal static ItemRarity RarityFor(int modCount)
            => modCount == 0 ? ItemRarity.Normal : modCount <= 2 ? ItemRarity.Magic : ItemRarity.Rare;

        private static T[] Copy<T>(IReadOnlyList<T> list) where T : class
        {
            var copy = new T[list.Count];
            for (int i = 0; i < copy.Length; i++)
                copy[i] = list[i] ?? throw new ArgumentException("The list holds a null.", nameof(list));
            return copy;
        }

        // ArgumentException messages end with "(Parameter 'x')" on a second line; the first line says it all.
        private static string FirstLine(string message)
        {
            int newline = message.IndexOfAny(new[] { '\r', '\n' });
            return newline < 0 ? message : message.Substring(0, newline);
        }
    }
}
