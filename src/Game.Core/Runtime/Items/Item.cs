using System;
using System.Collections.Generic;
using Game.Core.Stats;

namespace Game.Core.Items
{
    /// <summary>
    /// One item: a base, an item level, a mod cap and its rolled mods. Enforces what makes
    /// an item legal, whatever changed it (drops, forge, orbs):
    /// mod count ≤ mod cap, one mod per group, each category within its cap, every tier's
    /// level ≤ item level, and every mod able to spawn on the base (spawn weight above 0).
    /// It doesn't track how a mod got there (forge, drop, sear); crafting decides that.
    /// </summary>
    public sealed class Item
    {
        private readonly List<RolledMod> _mods = new List<RolledMod>();
        private readonly ModRegistry _modRegistry;
        private readonly ModCategoryRegistry _categories;

        // Final properties, compiled on first read; cleared whenever the mods change.
        private ItemProperty[] _properties;

        public ItemBaseDefinition Base { get; }
        public int ItemLevel { get; }

        /// <summary>Most mods this item may hold. Set at creation; mechanics can change it later.</summary>
        public int ModCap { get; private set; }

        public IReadOnlyList<RolledMod> Mods => _mods;

        /// <summary>
        /// Goes up by one whenever the mods change (added, replaced or removed), so whatever the item
        /// gives (properties, character stats) may have changed. Holders such as
        /// <see cref="Game.Core.Characters.Character"/> compare it to notice crafting. Runtime-only; not saved.
        /// </summary>
        public int Revision { get; private set; }

        /// <summary>
        /// Final properties (armour, weapon damage...): base values with local implicits and mods
        /// applied, rounded down per stat. See <see cref="ItemPropertyCompiler"/>. Cached; recompiled
        /// after any mod is added, replaced or removed.
        /// </summary>
        public IReadOnlyList<ItemProperty> Properties
            => _properties ??= ItemPropertyCompiler.Compile(Base, _mods, _modRegistry);

        /// <summary>The final property for a local stat, if the item has one.</summary>
        public bool TryGetProperty(int statIndex, out ItemProperty property)
        {
            IReadOnlyList<ItemProperty> properties = Properties;
            for (int i = 0; i < properties.Count; i++)
            {
                if (properties[i].StatIndex == statIndex)
                {
                    property = properties[i];
                    return true;
                }
            }
            property = default;
            return false;
        }

        public ItemRarity Rarity
            => _mods.Count == 0 ? ItemRarity.Normal : _mods.Count <= 2 ? ItemRarity.Magic : ItemRarity.Rare;

        /// <summary>
        /// False while the player can't see the item's mods (as PoE's unidentified items).
        /// The server always knows the mods; this only controls what the player is shown.
        /// New items start identified; loot marks dropped items with mods as unidentified.
        /// </summary>
        public bool IsIdentified { get; private set; } = true;

        public Item(ItemBaseDefinition itemBase, int itemLevel, int modCap, ModRegistry mods, ModCategoryRegistry categories)
        {
            Base = itemBase ?? throw new ArgumentNullException(nameof(itemBase));
            _modRegistry = mods ?? throw new ArgumentNullException(nameof(mods));
            _categories = categories ?? throw new ArgumentNullException(nameof(categories));
            if (itemLevel < 1)
                throw new ArgumentOutOfRangeException(nameof(itemLevel), itemLevel, "Item level must be 1 or higher.");
            if (modCap < 0)
                throw new ArgumentOutOfRangeException(nameof(modCap), modCap, "Mod cap can't be negative.");

            ItemLevel = itemLevel;
            ModCap = modCap;
        }

        /// <summary>Hides the item's mods from the player until <see cref="Identify"/>.</summary>
        public void MarkUnidentified() => IsIdentified = false;

        /// <summary>Reveals the item's mods to the player.</summary>
        public void Identify() => IsIdentified = true;

        /// <summary>Changes the mod cap. It can't drop below the current mod count.</summary>
        public void SetModCap(int modCap)
        {
            if (modCap < _mods.Count)
                throw new ArgumentOutOfRangeException(nameof(modCap), modCap,
                    $"Mod cap can't be below the current mod count ({_mods.Count}).");
            ModCap = modCap;
        }

        /// <summary>
        /// Whether a mod at a tier could be added. Values aren't checked here, so crafting can
        /// filter candidates before rolling. <paramref name="reason"/> explains a refusal.
        /// </summary>
        public bool CanAdd(int modIndex, int tierIndex, out string reason)
        {
            reason = Check(modIndex, tierIndex, ignoreIndex: -1, addsMod: true);
            return reason == null;
        }

        /// <summary>
        /// Whether the mod at <paramref name="index"/> could be replaced by another mod at a tier.
        /// The replaced mod's group and categories are freed first, so a resistance mod can be
        /// rerolled into another resistance mod.
        /// </summary>
        public bool CanReplace(int index, int modIndex, int tierIndex, out string reason)
        {
            CheckModPosition(index);
            reason = Check(modIndex, tierIndex, ignoreIndex: index, addsMod: false);
            return reason == null;
        }

        public void AddMod(RolledMod mod)
        {
            if (mod == null)
                throw new ArgumentNullException(nameof(mod));
            if (!CanAdd(mod.ModIndex, mod.TierIndex, out string reason))
                throw new InvalidOperationException(reason);
            CheckValues(mod);
            _mods.Add(mod);
            Changed();
        }

        /// <summary>Replaces the mod at <paramref name="index"/>; returns the old one.</summary>
        public RolledMod ReplaceModAt(int index, RolledMod mod)
        {
            if (mod == null)
                throw new ArgumentNullException(nameof(mod));
            if (!CanReplace(index, mod.ModIndex, mod.TierIndex, out string reason))
                throw new InvalidOperationException(reason);
            CheckValues(mod);

            RolledMod old = _mods[index];
            _mods[index] = mod;
            Changed();
            return old;
        }

        /// <summary>Removes and returns the mod at <paramref name="index"/>.</summary>
        public RolledMod RemoveModAt(int index)
        {
            CheckModPosition(index);
            RolledMod old = _mods[index];
            _mods.RemoveAt(index);
            Changed();
            return old;
        }

        /// <summary>
        /// Adds the item to a character's stats under one source: the base's implicits and every
        /// mod's rolled grants, except local ones (e.g. local_armour), which belong to the item's
        /// own values; then each final <see cref="Properties">property</see> whose stat has a global
        /// target, as that global stat (final local_armour → flat armour). Properties with no global
        /// target (weapon damage) stay on the item.
        /// </summary>
        public void ApplyTo(StatCollection stats, StatSource source)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            StatRegistry registry = stats.Registry;
            if (!ReferenceEquals(registry, _modRegistry.Stats))
                throw new ArgumentException("The collection must use the stat registry the item's mods were loaded with.", nameof(stats));

            foreach (StatGrant grant in Base.Implicits)
            {
                if (!registry[grant.StatIndex].IsLocal)
                    grant.ApplyTo(stats, source);
            }

            foreach (RolledMod mod in _mods)
            {
                ModTier tier = _modRegistry[mod.ModIndex].Tiers[mod.TierIndex];
                for (int k = 0; k < tier.Rolls.Count; k++)
                {
                    if (!registry[tier.Rolls[k].StatIndex].IsLocal)
                        tier.Rolls[k].ToGrant(mod.Values[k].Low, mod.Values[k].High).ApplyTo(stats, source);
                }
            }

            foreach (ItemProperty property in Properties)
            {
                StatDefinition def = registry[property.StatIndex];
                if (!def.HasGlobalTarget)
                    continue;
                int target = def.GlobalTargetIndex;
                if (registry[target].Kind == StatKind.Range)
                    stats.AddRange(target, property.Min, property.Max, source);
                else
                    stats.Add(target, property.Min, source);
            }
        }

        /// <summary>
        /// Call after any change to what the item gives: clears the cached properties and bumps
        /// <see cref="Revision"/>, which is how holders such as a character notice the change.
        /// Every future change that affects the item's stats or properties (sear implicits, quality,
        /// corruption...) must call this, or equipped items go stale.
        /// </summary>
        private void Changed()
        {
            _properties = null;
            Revision++;
        }

        /// <summary>Null if allowed; otherwise why not.</summary>
        private string Check(int modIndex, int tierIndex, int ignoreIndex, bool addsMod)
        {
            if ((uint)modIndex >= (uint)_modRegistry.Count)
                throw new ArgumentOutOfRangeException(nameof(modIndex), modIndex, "Not a mod index in this registry.");
            ModDefinition def = _modRegistry[modIndex];
            if ((uint)tierIndex >= (uint)def.Tiers.Count)
                throw new ArgumentOutOfRangeException(nameof(tierIndex), tierIndex, $"Mod '{def.Id}' has {def.Tiers.Count} tier(s).");

            if (addsMod && _mods.Count >= ModCap)
                return $"The item already has {_mods.Count} of {ModCap} mods.";

            if (def.SpawnWeightFor(Base.Tags) <= 0)
                return $"'{def.Id}' can't spawn on '{Base.Id}'.";

            int tierLevel = def.Tiers[tierIndex].Level;
            if (tierLevel > ItemLevel)
                return $"'{def.Id}' tier {tierIndex} needs item level {tierLevel}; this item is level {ItemLevel}.";

            for (int i = 0; i < _mods.Count; i++)
            {
                if (i == ignoreIndex)
                    continue;
                ModDefinition other = _modRegistry[_mods[i].ModIndex];
                if (other.GroupIndex == def.GroupIndex)
                    return $"'{def.Id}' shares group '{_modRegistry.Groups[def.GroupIndex]}' with '{other.Id}'.";
            }

            foreach (int category in def.Categories)
            {
                int count = 0;
                for (int i = 0; i < _mods.Count; i++)
                {
                    if (i != ignoreIndex && Contains(_modRegistry[_mods[i].ModIndex].Categories, category))
                        count++;
                }
                if (count >= _categories.Cap(category))
                    return $"The item already has {count} of {_categories.Cap(category)} '{_categories[category]}' mods.";
            }

            return null;
        }

        private void CheckValues(RolledMod mod)
        {
            ModDefinition def = _modRegistry[mod.ModIndex];
            ModTier tier = def.Tiers[mod.TierIndex];
            if (mod.Values.Count != tier.Rolls.Count)
                throw new ArgumentException(
                    $"'{def.Id}' tier {mod.TierIndex} has {tier.Rolls.Count} roll(s); got {mod.Values.Count} value(s).", nameof(mod));

            for (int k = 0; k < tier.Rolls.Count; k++)
            {
                try
                {
                    tier.Rolls[k].ToGrant(mod.Values[k].Low, mod.Values[k].High);
                }
                catch (ArgumentOutOfRangeException e)
                {
                    throw new ArgumentException($"'{def.Id}' tier {mod.TierIndex}, roll {k}: {e.Message}", nameof(mod), e);
                }
            }
        }

        private void CheckModPosition(int index)
        {
            if ((uint)index >= (uint)_mods.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"The item has {_mods.Count} mod(s).");
        }

        private static bool Contains(IReadOnlyList<int> list, int value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == value)
                    return true;
            }
            return false;
        }
    }
}