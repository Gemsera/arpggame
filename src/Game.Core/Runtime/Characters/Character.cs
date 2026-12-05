using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Skills;
using Game.Core.Stats;

namespace Game.Core.Characters
{
    /// <summary>
    /// A character: class, level, an item container for every container in data (equipment, charms),
    /// its skills, its compiled stats and its compiled skills. The character sheet reads from it and sends requests ("equip this item")
    /// back to it; game rules live here, never in UI code.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Stats are compiled from the character base, the class's grants, any extra stat sources
    /// (<see cref="SetStatSource"/>: later passives and buffs, for now debug stats) and the active items
    /// in containers whose stats count for the character. <see cref="RequirementResolver"/> decides
    /// which equipped items are active, the PoE way: an item whose requirements stop being met stays
    /// equipped but gives nothing.
    /// </para>
    /// <para>
    /// Equipping follows PoE: an item whose requirements aren't met can't be put on. The check uses the
    /// resolver's rule on the equipment as it would be after the equip, so the item being replaced and
    /// anything pushed out don't count (swapping ring A for ring B checks B without A's stats).
    /// Equipping may still make other items inactive. <see cref="PreviewEquip"/> runs the same checks without
    /// changing anything, so callers (the inventory) can make room for displaced items before committing.
    /// <see cref="SwapSlots"/> moves an equipped item to another slot (swapping with its item, if any). A swap may
    /// not switch a moved item off: an item active before the swap must still be active after it. An item that was
    /// already inactive may move, and stays inactive.
    /// </para>
    /// <para>
    /// Changes only mark the character dirty; the next read of <see cref="Stats"/>, <see cref="GetSlot"/>
    /// or <see cref="Slots"/> rebuilds once. So several changes in one frame cost one rebuild.
    /// Crafting an equipped item counts as a change on its own: every read (and <see cref="Version"/>)
    /// compares each equipped item's <see cref="Item.Revision"/> with the one seen last.
    /// </para>
    /// <para>
    /// Skills are given directly (<see cref="SetSkill"/>) for now. <see cref="GetCompiledSkill"/> compiles one
    /// with <see cref="SkillCompiler"/> from the character's entries and the main-hand weapon (the slot with the
    /// <see cref="SlotRoles.MainHand"/> role), and caches it until <see cref="Version"/> changes. The compiler
    /// only reads the character's collection, which never holds skill stats, so compiling a skill never
    /// changes the character or another skill.
    /// </para>
    /// <para>
    /// The stat machinery (entries, extra sources, lazy rebuild, <see cref="Version"/>) is a <see cref="StatOwner"/>,
    /// shared with monsters. The character feeds it through a private <see cref="IStatContent"/>: base and class first,
    /// then (after the extra sources) the items the requirement resolver lets count.
    /// </para>
    /// <para>
    /// Single-threaded: reading can trigger a rebuild, so don't use one character from several threads,
    /// not even for reads.
    /// </para>
    /// </remarks>
    public sealed class Character
    {
        private readonly GameData _data;
        private readonly ContainerRegistry _containers;
        private readonly StatOwner _owner;

        private readonly Item[][] _items;
        private readonly int[][] _seenRevisions; // each equipped item's Revision when last seen
        private readonly List<CharacterSkill> _skills = new List<CharacterSkill>();
        private readonly CompiledSkillCache _skillCache = new CompiledSkillCache();
        private SkillCompiler _skillCompiler;

        // Rebuilt state, next to the owner's.
        private readonly StatCollection _scratch;
        private readonly SlotStatus[][] _status;
        private readonly List<SlotStatus> _allSlots = new List<SlotStatus>();

        public GameData Data => _data;
        public int ClassIndex { get; }
        public string ClassId => _data.CharacterClasses[ClassIndex].Id;
        public int Level { get; private set; }

        /// <summary>
        /// The backpack, sized from data/inventory (0 × 0 without an inventory file). Its items don't count toward stats.
        /// The grid has its own <see cref="InventoryGrid.Version"/>; changing it doesn't change <see cref="Version"/>.
        /// </summary>
        public InventoryGrid Inventory { get; }

        /// <summary>
        /// Goes up by one on every change, crafting an equipped item included. A view can compare it
        /// to know when to refresh.
        /// </summary>
        public int Version => _owner.Version;

        /// <summary>
        /// How many times the stats have been rebuilt. For tests only (internal, visible to Game.Core.Tests).
        /// </summary>
        internal int RebuildCount => _owner.RebuildCount;

        /// <param name="data">Loaded game data; the character keeps using it.</param>
        /// <param name="classId">A class id from data/character_classes (ranger, warrior, witch).</param>
        /// <param name="level">1 or higher.</param>
        public Character(GameData data, string classId, int level)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            if (!data.CharacterClasses.TryGetIndex(classId, out int classIndex))
                throw new ArgumentException($"Unknown character class '{classId}'.", nameof(classId));
            if (level < 1)
                throw new ArgumentOutOfRangeException(nameof(level), level, "Level must be 1 or higher.");

            ClassIndex = classIndex;
            Level = level;
            Inventory = InventoryGrid.For(data.Inventory);
            _containers = data.Containers;
            _owner = new StatOwner(data.Stats, new Content(this));
            _scratch = new StatCollection(data.Stats);

            _items = new Item[_containers.Count][];
            _seenRevisions = new int[_containers.Count][];
            _status = new SlotStatus[_containers.Count][];
            for (int c = 0; c < _containers.Count; c++)
            {
                _items[c] = new Item[_containers[c].Slots.Count];
                _seenRevisions[c] = new int[_containers[c].Slots.Count];
                _status[c] = new SlotStatus[_containers[c].Slots.Count];
            }
        }

        // --- reading ---

        /// <summary>Compiled stats, rounded down per stat (see <see cref="CompiledStats"/>). Rebuilds first if needed.</summary>
        public CompiledStats Stats => _owner.Stats;

        /// <summary>One slot's item and status. Rebuilds first if needed.</summary>
        public SlotStatus GetSlot(SlotRef slot)
        {
            CheckSlot(slot);
            _owner.EnsureBuilt();
            return _status[slot.ContainerIndex][slot.SlotIndex];
        }

        /// <summary>Every slot of every container, in container then slot order. Rebuilds first if needed.</summary>
        public IReadOnlyList<SlotStatus> Slots
        {
            get
            {
                _owner.EnsureBuilt();
                return _allSlots;
            }
        }

        /// <summary>The item in a slot, or null. Doesn't rebuild.</summary>
        public Item GetItem(SlotRef slot)
        {
            CheckSlot(slot);
            return _items[slot.ContainerIndex][slot.SlotIndex];
        }

        /// <summary>The slot with these ids, e.g. ("equipment", "ring_1").</summary>
        public bool TryFindSlot(string containerId, string slotId, out SlotRef slot)
            => _containers.TryFindSlot(containerId, slotId, out slot);

        /// <summary>The slot the item is equipped in; false if it isn't in any slot. Doesn't rebuild.</summary>
        public bool TryFindSlotOf(Item item, out SlotRef slot)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            return FindSlotOf(item, out slot);
        }

        /// <summary>The skills the character has, in the order they were first given.</summary>
        public IReadOnlyList<CharacterSkill> Skills => _skills;

        /// <summary>True if the character has the skill.</summary>
        public bool HasSkill(string skillId) => IndexOfSkill(SkillIndex(skillId)) >= 0;

        /// <summary>
        /// The skill compiled for this character now: its damage, speed, crit and accuracy, or why it can't be
        /// used (an attack without a usable main-hand weapon). Cached until <see cref="Version"/> changes.
        /// Throws if the character doesn't have the skill.
        /// </summary>
        public CompiledSkill GetCompiledSkill(string skillId)
        {
            int skillIndex = SkillIndex(skillId);
            int position = IndexOfSkill(skillIndex);
            if (position < 0)
                throw new KeyNotFoundException($"The character doesn't have skill '{skillId}'; give it with SetSkill first.");

            _owner.EnsureBuilt(); // also notices crafted items, which change the version
            int version = _owner.Version;
            if (_skillCache.TryGet(version, skillIndex, out CompiledSkill cached))
                return cached;

            Item mainHand = null;
            bool mainHandActive = false;
            if (_containers.TryFindSlotWithRole(SlotRoles.MainHand, out SlotRef slot))
            {
                mainHand = _items[slot.ContainerIndex][slot.SlotIndex];
                mainHandActive = mainHand != null && _status[slot.ContainerIndex][slot.SlotIndex].IsActive;
            }

            _skillCompiler ??= new SkillCompiler(_data);
            CharacterSkill skill = _skills[position];
            CompiledSkill compiled = _skillCompiler.Compile(_owner.Entries, skill.Skill, skill.Level, mainHand, mainHandActive);
            _skillCache.Set(version, skillIndex, compiled);
            return compiled;
        }

        // --- changing ---

        /// <summary>
        /// Puts an item into a slot. Refuses (with a reason, changing nothing) when the slot doesn't take
        /// the item's class, the item is already equipped, or its requirements aren't met. On success,
        /// the slot's old item and any item a block pushes out come back in <see cref="EquipResult.Displaced"/>.
        /// </summary>
        public EquipResult Equip(SlotRef slot, Item item)
        {
            EquipResult check = EvaluateEquip(slot, item);
            if (!check.Succeeded)
                return check;

            foreach (DisplacedItem d in check.Displaced)
                _items[d.Slot.ContainerIndex][d.Slot.SlotIndex] = null;
            _items[slot.ContainerIndex][slot.SlotIndex] = item;
            _seenRevisions[slot.ContainerIndex][slot.SlotIndex] = item.Revision;
            Changed();
            return check;
        }

        /// <summary>
        /// What <see cref="Equip"/> would do now, without doing it: the same refusal, or success with the same
        /// <see cref="EquipResult.Displaced"/> list. Changes nothing (not even <see cref="Version"/>), so the result
        /// holds until the character or its equipment changes.
        /// </summary>
        public EquipResult PreviewEquip(SlotRef slot, Item item) => EvaluateEquip(slot, item);

        /// <summary>
        /// Moves the item in <paramref name="from"/> to <paramref name="to"/>, and the item in <paramref name="to"/>
        /// (if any) to <paramref name="from"/>, in one step. Refuses (changing nothing) when a slot doesn't accept the
        /// item that would land in it, when a landed item would block an occupied slot (EquipFailure.Blocked), or when a
        /// moved item that is active now would be inactive on the equipment as it would be after the swap
        /// (RequirementsNotMet; Unmet lists the first such item's requirements). A moved item that is already inactive
        /// may move (to an empty slot or in a swap) and stays inactive. Nothing is displaced on success.
        /// </summary>
        /// <exception cref="ArgumentException">The slots are the same, or <paramref name="from"/> is empty.</exception>
        public EquipResult SwapSlots(SlotRef from, SlotRef to)
        {
            CheckSlot(from);
            CheckSlot(to);
            if (from == to)
                throw new ArgumentException("Can't swap a slot with itself.", nameof(to));
            Item moving = _items[from.ContainerIndex][from.SlotIndex];
            if (moving == null)
                throw new ArgumentException("The slot to move from is empty.", nameof(from));
            Item other = _items[to.ContainerIndex][to.SlotIndex];

            if (!_containers[to].Accepts(moving.Base.ClassIndex))
                return EquipResult.Fail(EquipFailure.SlotDoesNotAccept);
            if (other != null && !_containers[from].Accepts(other.Base.ClassIndex))
                return EquipResult.Fail(EquipFailure.SlotDoesNotAccept);

            if (BlocksAfterSwap(from, to, moving, other))
                return EquipResult.Fail(EquipFailure.Blocked);

            // Activity before the swap (rebuilds first if needed): only an item that is active now must stay active.
            bool movingWasActive = GetSlot(from).IsActive;
            bool otherWasActive = other != null && GetSlot(to).IsActive;

            // Requirements on the equipment as it would be after the swap.
            var after = new List<EquippedItem>();
            int movingIndex = -1, otherIndex = -1;
            for (int c = 0; c < _containers.Count; c++)
            {
                bool appliesStats = _containers[c].Stats == ContainerStats.Character;
                for (int s = 0; s < _items[c].Length; s++)
                {
                    var slot = new SlotRef(c, s);
                    Item item = slot == from ? other : slot == to ? moving : _items[c][s];
                    if (item == null)
                        continue;
                    if (slot == to)
                        movingIndex = after.Count;
                    else if (slot == from)
                        otherIndex = after.Count;
                    after.Add(new EquippedItem(item, slot.ToStatSource(), appliesStats));
                }
            }

            _owner.FillWithoutDependents(_scratch);
            RequirementResult result = RequirementResolver.Resolve(_scratch, Level, after, _owner.Compiler);
            foreach ((int index, bool wasActive) in new[] { (movingIndex, movingWasActive), (otherIndex, otherWasActive) })
            {
                if (index >= 0 && wasActive && !result.IsActive(index))
                {
                    IReadOnlyList<UnmetRequirement> st = result.Items[index].Unmet;
                    var unmet = new UnmetRequirement[st.Count];
                    for (int i = 0; i < unmet.Length; i++)
                        unmet[i] = st[i];
                    return EquipResult.Fail(unmet);
                }
            }

            _items[from.ContainerIndex][from.SlotIndex] = other;
            _items[to.ContainerIndex][to.SlotIndex] = moving;
            int seenFrom = _seenRevisions[from.ContainerIndex][from.SlotIndex];
            _seenRevisions[from.ContainerIndex][from.SlotIndex] = _seenRevisions[to.ContainerIndex][to.SlotIndex];
            _seenRevisions[to.ContainerIndex][to.SlotIndex] = seenFrom;
            Changed();
            return EquipResult.Success(Array.Empty<DisplacedItem>());
        }

        /// <summary>Takes the item out of a slot and returns it; null (and no change) if the slot is empty.</summary>
        public Item Unequip(SlotRef slot)
        {
            CheckSlot(slot);
            Item item = _items[slot.ContainerIndex][slot.SlotIndex];
            if (item == null)
                return null;
            _items[slot.ContainerIndex][slot.SlotIndex] = null;
            Changed();
            return item;
        }

        /// <summary>Sets the level (1 or higher). Lowering it can make items inactive; they stay equipped.</summary>
        public void SetLevel(int level)
        {
            if (level < 1)
                throw new ArgumentOutOfRangeException(nameof(level), level, "Level must be 1 or higher.");
            if (level == Level)
                return;
            Level = level;
            Changed();
        }

        /// <summary>
        /// Sets the grants of one extra stat source, replacing any it had: later passives and buffs,
        /// for now debug stats (+100 to every attribute). Base and Item sources are reserved for the
        /// character base, the class and equipped items. Grants are checked at once.
        /// </summary>
        public void SetStatSource(StatSource source, IReadOnlyList<StatGrant> grants)
        {
            if (source.Kind == StatSourceKind.Base || source.Kind == StatSourceKind.Item)
                throw new ArgumentException($"{source.Kind} sources are reserved for the character base, class and items.", nameof(source));
            if (grants == null)
                throw new ArgumentNullException(nameof(grants));
            _owner.SetSource(source, grants);
        }

        /// <summary>Removes an extra stat source. False (and no change) if it isn't set.</summary>
        public bool RemoveStatSource(StatSource source) => _owner.RemoveSource(source);

        /// <summary>
        /// Gives the character a skill at a level, or changes the level of one it has. Throws for an unknown
        /// skill or a level the skill doesn't have. A skill doesn't change the character's stats, so this bumps
        /// <see cref="Version"/> without a stats rebuild.
        /// </summary>
        public void SetSkill(string skillId, int level)
        {
            int skillIndex = SkillIndex(skillId);
            SkillDefinition def = _data.Skills[skillIndex];
            if (level < 1 || level > def.MaxLevel)
                throw new ArgumentOutOfRangeException(nameof(level), level,
                    $"Skill '{def.Id}' has levels 1 to {def.MaxLevel}; {level} isn't one of them.");

            int position = IndexOfSkill(skillIndex);
            if (position >= 0)
            {
                if (_skills[position].Level == level)
                    return;
                _skills[position] = new CharacterSkill(def, level);
            }
            else
            {
                _skills.Add(new CharacterSkill(def, level));
            }
            _owner.BumpVersion(); // skills don't touch the character's stats: no rebuild, only new compiled skills
        }

        /// <summary>Takes a skill away. False (and no change) if the character doesn't have it.</summary>
        public bool RemoveSkill(string skillId)
        {
            int position = IndexOfSkill(SkillIndex(skillId));
            if (position < 0)
                return false;
            _skills.RemoveAt(position);
            _owner.BumpVersion();
            return true;
        }

        /// <summary>
        /// Marks the character for a rebuild when something it can't see changed. Crafting an equipped
        /// item doesn't need this; the character notices it through <see cref="Item.Revision"/>.
        /// </summary>
        public void Invalidate() => Changed();

        // --- internals ---

        private void Changed() => _owner.MarkChanged();

        /// <summary>The checks of <see cref="Equip"/>, without changing anything.</summary>
        private EquipResult EvaluateEquip(SlotRef slot, Item item)
        {
            CheckSlot(slot);
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            ItemBaseDefinition itemBase = item.Base;
            if (itemBase.Index >= _data.ItemBases.Count || !ReferenceEquals(_data.ItemBases[itemBase.Index], itemBase))
                throw new ArgumentException("The item's base isn't from this character's game data.", nameof(item));

            if (FindSlotOf(item, out _))
                return EquipResult.Fail(EquipFailure.AlreadyEquipped);
            if (!_containers[slot].Accepts(itemBase.ClassIndex))
                return EquipResult.Fail(EquipFailure.SlotDoesNotAccept);

            List<DisplacedItem> displaced = CollectDisplaced(slot, item);

            UnmetRequirement[] unmet = CheckRequirementsAfterEquip(slot, item, displaced);
            if (unmet.Length > 0)
                return EquipResult.Fail(unmet);
            return EquipResult.Success(displaced);
        }

        /// <summary>
        /// True if, after swapping the items of the two slots, some item would block a slot that holds an item
        /// (a two-hander landing in the main hand while the off hand is full).
        /// </summary>
        private bool BlocksAfterSwap(SlotRef from, SlotRef to, Item moving, Item other)
        {
            for (int c = 0; c < _containers.Count; c++)
            {
                ContainerDefinition container = _containers[c];
                for (int s = 0; s < _items[c].Length; s++)
                {
                    Item item = ItemAfterSwap(new SlotRef(c, s), from, to, moving, other);
                    if (item == null)
                        continue;
                    foreach (SlotBlock block in container.Slots[s].Blocks)
                    {
                        if (item.Base.Tags.Contains(block.ItemTagIndex)
                            && ItemAfterSwap(new SlotRef(c, block.SlotIndex), from, to, moving, other) != null)
                            return true;
                    }
                }
            }
            return false;
        }

        private Item ItemAfterSwap(SlotRef slot, SlotRef from, SlotRef to, Item moving, Item other)
            => slot == from ? other : slot == to ? moving : _items[slot.ContainerIndex][slot.SlotIndex];

        /// <summary>True if any equipped item's mods changed since it was last seen (crafting).</summary>
        private bool SyncItemRevisions()
        {
            bool changed = false;
            for (int c = 0; c < _items.Length; c++)
            {
                for (int s = 0; s < _items[c].Length; s++)
                {
                    Item item = _items[c][s];
                    if (item != null && item.Revision != _seenRevisions[c][s])
                    {
                        _seenRevisions[c][s] = item.Revision;
                        changed = true;
                    }
                }
            }
            return changed;
        }

        /// <summary>Fixed grants: the character base and the class.</summary>
        private void FillOwn(StatCollection stats)
        {
            _data.ApplyCharacterBase(stats);
            _data.ApplyCharacterClass(stats, ClassIndex);
        }

        /// <summary>After the extra sources: the items whose requirements are met, and every slot's status.</summary>
        private void FillItems(StatCollection stats, StatCompiler compiler)
        {
            List<EquippedItem> equipped = EquippedItems(skip: null, skipSlot: null);
            RequirementResult result = RequirementResolver.Resolve(stats, Level, equipped, compiler);
            for (int i = 0; i < equipped.Count; i++)
            {
                if (result.IsActive(i))
                    equipped[i].ApplyTo(stats);
            }
            BuildStatuses(equipped, result);
        }

        /// <summary>The character's side of its <see cref="StatOwner"/>, kept off the character's public API.</summary>
        private sealed class Content : IStatContent
        {
            private readonly Character _character;

            public Content(Character character) => _character = character;

            public bool PollChanges() => _character.SyncItemRevisions();

            public void FillOwn(StatCollection stats) => _character.FillOwn(stats);

            public void FillDependent(StatCollection stats, StatCompiler compiler) => _character.FillItems(stats, compiler);
        }

        private void BuildStatuses(List<EquippedItem> equipped, RequirementResult result)
        {
            var blockedBy = new SlotRef?[_containers.Count][];
            for (int c = 0; c < _containers.Count; c++)
            {
                blockedBy[c] = new SlotRef?[_items[c].Length];
                for (int s = 0; s < _items[c].Length; s++)
                {
                    Item item = _items[c][s];
                    if (item == null)
                        continue;
                    foreach (SlotBlock block in _containers[c].Slots[s].Blocks)
                    {
                        if (item.Base.Tags.Contains(block.ItemTagIndex))
                            blockedBy[c][block.SlotIndex] = new SlotRef(c, s);
                    }
                }
            }

            var byItem = new Dictionary<StatSource, EquippedItemStatus>(equipped.Count);
            foreach (EquippedItemStatus st in result.Items)
                byItem.Add(st.Source, st);

            _allSlots.Clear();
            for (int c = 0; c < _containers.Count; c++)
            {
                ContainerDefinition container = _containers[c];
                for (int s = 0; s < _items[c].Length; s++)
                {
                    var slot = new SlotRef(c, s);
                    Item item = _items[c][s];
                    InactiveReason reason = InactiveReason.None;
                    IReadOnlyList<UnmetRequirement> unmet = Array.Empty<UnmetRequirement>();
                    if (item != null && byItem.TryGetValue(slot.ToStatSource(), out EquippedItemStatus st))
                    {
                        reason = st.Reason;
                        unmet = st.Unmet;
                    }
                    var status = new SlotStatus(slot, container, container.Slots[s], item, reason, unmet, blockedBy[c][s]);
                    _status[c][s] = status;
                    _allSlots.Add(status);
                }
            }
        }

        /// <summary>
        /// Every equipped item in container then slot order, except the item in <paramref name="skipSlot"/>
        /// and the slots in <paramref name="skip"/>.
        /// </summary>
        private List<EquippedItem> EquippedItems(List<DisplacedItem> skip, SlotRef? skipSlot)
        {
            var list = new List<EquippedItem>();
            for (int c = 0; c < _containers.Count; c++)
            {
                bool appliesStats = _containers[c].Stats == ContainerStats.Character;
                for (int s = 0; s < _items[c].Length; s++)
                {
                    Item item = _items[c][s];
                    if (item == null)
                        continue;
                    var slot = new SlotRef(c, s);
                    if (skipSlot == slot || (skip != null && skip.Exists(d => d.Slot == slot)))
                        continue;
                    list.Add(new EquippedItem(item, slot.ToStatSource(), appliesStats));
                }
            }
            return list;
        }

        /// <summary>
        /// The slot's current item first, then items a block pushes out: what the new item would block
        /// in this container, and any item in this container that blocks the target slot.
        /// </summary>
        private List<DisplacedItem> CollectDisplaced(SlotRef target, Item item)
        {
            var result = new List<DisplacedItem>();
            int c = target.ContainerIndex;
            Item[] items = _items[c];
            ContainerDefinition container = _containers[c];

            if (items[target.SlotIndex] != null)
                result.Add(new DisplacedItem(target, items[target.SlotIndex]));

            foreach (SlotBlock block in container.Slots[target.SlotIndex].Blocks)
            {
                if (item.Base.Tags.Contains(block.ItemTagIndex))
                    AddOnce(result, new SlotRef(c, block.SlotIndex), items[block.SlotIndex]);
            }

            for (int s = 0; s < items.Length; s++)
            {
                if (s == target.SlotIndex || items[s] == null)
                    continue;
                foreach (SlotBlock block in container.Slots[s].Blocks)
                {
                    if (block.SlotIndex == target.SlotIndex && items[s].Base.Tags.Contains(block.ItemTagIndex))
                        AddOnce(result, new SlotRef(c, s), items[s]);
                }
            }
            return result;
        }

        private static void AddOnce(List<DisplacedItem> list, SlotRef slot, Item item)
        {
            if (item != null && !list.Exists(d => d.Slot == slot))
                list.Add(new DisplacedItem(slot, item));
        }

        /// <summary>
        /// Resolves requirements on the equipment as it would be after the equip (without the replaced
        /// and pushed-out items) and returns the new item's unmet requirements; empty if it would be active.
        /// </summary>
        private UnmetRequirement[] CheckRequirementsAfterEquip(SlotRef slot, Item item, List<DisplacedItem> displaced)
        {
            List<EquippedItem> after = EquippedItems(displaced, slot);
            bool appliesStats = _containers[slot.ContainerIndex].Stats == ContainerStats.Character;
            after.Add(new EquippedItem(item, slot.ToStatSource(), appliesStats));

            _owner.FillWithoutDependents(_scratch);
            RequirementResult result = RequirementResolver.Resolve(_scratch, Level, after, _owner.Compiler);
            EquippedItemStatus status = result.Items[after.Count - 1];
            if (status.IsActive)
                return Array.Empty<UnmetRequirement>();

            var unmet = new UnmetRequirement[status.Unmet.Count];
            for (int i = 0; i < unmet.Length; i++)
                unmet[i] = status.Unmet[i];
            return unmet;
        }

        private bool FindSlotOf(Item item, out SlotRef slot)
        {
            for (int c = 0; c < _items.Length; c++)
            {
                int s = Array.IndexOf(_items[c], item);
                if (s >= 0)
                {
                    slot = new SlotRef(c, s);
                    return true;
                }
            }
            slot = default;
            return false;
        }

        /// <summary>The skill's index in the data; throws for an unknown skill id.</summary>
        private int SkillIndex(string skillId)
        {
            if (!_data.Skills.TryGetIndex(skillId, out int index))
                throw new ArgumentException($"Unknown skill '{skillId}'.", nameof(skillId));
            return index;
        }

        private int IndexOfSkill(int skillIndex) => _skills.FindIndex(s => s.Skill.Index == skillIndex);

        private void CheckSlot(SlotRef slot)
        {
            if (!_containers.Contains(slot))
                throw new ArgumentOutOfRangeException(nameof(slot), slot, "Not a slot in this character's containers.");
        }
    }
}
