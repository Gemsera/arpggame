using System;
using System.Collections.Generic;

namespace Game.Core.Items
{
    /// <summary>How the items in a container count toward the character's stats.</summary>
    public enum ContainerStats : byte
    {
        /// <summary>Active items add their stats to the character (equipment).</summary>
        Character,

        /// <summary>
        /// Items are held and their requirements checked, but they add nothing to the character's
        /// stats (charms, whose mods adjust the charm's own effect).
        /// </summary>
        None,

        // Later: Scoped, for gem cluster rows (stats apply to the gems socketed in the item).
    }

    /// <summary>
    /// "An item in this slot with this item tag blocks that slot": a two-handed weapon in the main hand
    /// blocks the off hand. Both slots are in the same container.
    /// </summary>
    public readonly struct SlotBlock
    {
        /// <summary>The blocked slot, in the same container.</summary>
        public int SlotIndex { get; }

        /// <summary>The item tag (see <c>GameData.ItemTags</c>) that makes an item block it.</summary>
        public int ItemTagIndex { get; }

        public SlotBlock(int slotIndex, int itemTagIndex)
        {
            SlotIndex = slotIndex;
            ItemTagIndex = itemTagIndex;
        }
    }

    /// <summary>Slot roles game rules look for (data/containers "role"). Other roles may be added in data freely.</summary>
    public static class SlotRoles
    {
        /// <summary>The weapon attacks use.</summary>
        public const string MainHand = "main_hand";
    }

    /// <summary>One slot of a container, as defined in data.</summary>
    public sealed class SlotDefinition
    {
        private readonly int[] _acceptedClasses;
        private readonly SlotBlock[] _blocks;

        /// <summary>Position in the container's slot list (display order).</summary>
        public int Index { get; }
        public string Id { get; }

        /// <summary>Item class indices this slot accepts, in class index order.</summary>
        public IReadOnlyList<int> AcceptedClasses => _acceptedClasses;

        /// <summary>Slots an item in this one blocks, by item tag. Empty for most slots.</summary>
        public IReadOnlyList<SlotBlock> Blocks => _blocks;

        /// <summary>
        /// What game rules use this slot for, e.g. <see cref="SlotRoles.MainHand"/> (the weapon attacks use);
        /// null for most slots. At most one slot per role (see <see cref="ContainerRegistry.TryFindSlotWithRole"/>).
        /// </summary>
        public string Role { get; }

        internal SlotDefinition(int index, string id, int[] acceptedClasses, SlotBlock[] blocks, string role = null)
        {
            Index = index;
            Id = id;
            Role = role;
            _acceptedClasses = acceptedClasses ?? Array.Empty<int>();
            _blocks = blocks ?? Array.Empty<SlotBlock>();
        }

        public bool Accepts(int itemClassIndex) => Array.IndexOf(_acceptedClasses, itemClassIndex) >= 0;

        public override string ToString() => Id;
    }

    /// <summary>
    /// One container (equipment, charms; later potions, league containers, tree sockets) as defined in data.
    /// Every character has one of each.
    /// </summary>
    public sealed class ContainerDefinition
    {
        private readonly SlotDefinition[] _slots;
        private readonly Dictionary<string, int> _slotIndexById;

        public int Index { get; }
        public string Id { get; }
        public ContainerStats Stats { get; }

        /// <summary>
        /// Where UIs list this container: lower first, ties by id (see <see cref="ContainerRegistry.InDisplayOrder"/>).
        /// From "display_order" in data, default 0. Display only; it never changes <see cref="Index"/>.
        /// </summary>
        public int DisplayOrder { get; }

        /// <summary>Slots in data order; a slot's index is its position here.</summary>
        public IReadOnlyList<SlotDefinition> Slots => _slots;

        internal ContainerDefinition(int index, string id, ContainerStats stats, SlotDefinition[] slots, int displayOrder = 0)
        {
            Index = index;
            Id = id;
            Stats = stats;
            DisplayOrder = displayOrder;
            _slots = slots;
            _slotIndexById = new Dictionary<string, int>(slots.Length, StringComparer.Ordinal);
            for (int i = 0; i < slots.Length; i++)
                _slotIndexById.Add(slots[i].Id, i);
        }

        public bool TryGetSlotIndex(string slotId, out int index)
        {
            if (slotId == null)
            {
                index = -1;
                return false;
            }
            return _slotIndexById.TryGetValue(slotId, out index);
        }

        public int GetSlotIndex(string slotId)
        {
            if (!TryGetSlotIndex(slotId, out int index))
                throw new KeyNotFoundException($"Container '{Id}' has no slot '{slotId}'.");
            return index;
        }

        public override string ToString() => Id;
    }

    /// <summary>
    /// Immutable table of containers in ordinal id order.
    /// Indices are runtime-only: persist and send container and slot ids, never indices.
    /// </summary>
    public sealed class ContainerRegistry
    {
        private readonly ContainerDefinition[] _containers;
        private readonly ContainerDefinition[] _inDisplayOrder;
        private readonly Dictionary<string, int> _indexById;
        private readonly Dictionary<string, SlotRef> _slotByRole = new Dictionary<string, SlotRef>(StringComparer.Ordinal);

        internal static readonly ContainerRegistry Empty = new ContainerRegistry(Array.Empty<ContainerDefinition>());

        internal ContainerRegistry(ContainerDefinition[] containers)
        {
            _containers = containers;
            _indexById = new Dictionary<string, int>(containers.Length, StringComparer.Ordinal);
            for (int i = 0; i < containers.Length; i++)
            {
                _indexById.Add(containers[i].Id, i);
                for (int s = 0; s < containers[i].Slots.Count; s++)
                {
                    string role = containers[i].Slots[s].Role;
                    if (role != null)
                        _slotByRole[role] = new SlotRef(i, s); // the loader allows one slot per role
                }
            }

            _inDisplayOrder = (ContainerDefinition[])containers.Clone();
            Array.Sort(_inDisplayOrder, (a, b) =>
            {
                int byOrder = a.DisplayOrder.CompareTo(b.DisplayOrder);
                return byOrder != 0 ? byOrder : string.CompareOrdinal(a.Id, b.Id);
            });
        }

        public int Count => _containers.Length;

        /// <summary>Every container in index order (ordinal id order).</summary>
        public IReadOnlyList<ContainerDefinition> All => _containers;

        /// <summary>
        /// Every container in the order UIs list them: <see cref="ContainerDefinition.DisplayOrder"/>, then id.
        /// Indices don't change; this is only for showing.
        /// </summary>
        public IReadOnlyList<ContainerDefinition> InDisplayOrder => _inDisplayOrder;

        public ContainerDefinition this[int index] => _containers[index];

        /// <summary>The slot's definition. Throws for a slot outside this registry.</summary>
        public SlotDefinition this[SlotRef slot]
        {
            get
            {
                CheckSlot(slot);
                return _containers[slot.ContainerIndex].Slots[slot.SlotIndex];
            }
        }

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
                throw new KeyNotFoundException($"Unknown container '{id}'.");
            return index;
        }

        /// <summary>The slot with these ids, e.g. ("equipment", "ring_1").</summary>
        public bool TryFindSlot(string containerId, string slotId, out SlotRef slot)
        {
            if (TryGetIndex(containerId, out int c) && _containers[c].TryGetSlotIndex(slotId, out int s))
            {
                slot = new SlotRef(c, s);
                return true;
            }
            slot = default;
            return false;
        }

        public SlotRef FindSlot(string containerId, string slotId)
        {
            if (!TryFindSlot(containerId, slotId, out SlotRef slot))
                throw new KeyNotFoundException($"Unknown slot '{containerId}/{slotId}'.");
            return slot;
        }

        /// <summary>The one slot with this role (e.g. <see cref="SlotRoles.MainHand"/>), if any slot has it.</summary>
        public bool TryFindSlotWithRole(string role, out SlotRef slot)
        {
            if (role != null && _slotByRole.TryGetValue(role, out slot))
                return true;
            slot = default;
            return false;
        }

        /// <summary>True if the slot exists in this registry.</summary>
        public bool Contains(SlotRef slot)
            => slot.ContainerIndex < _containers.Length && slot.SlotIndex < _containers[slot.ContainerIndex].Slots.Count;

        /// <summary>"equipment/ring_1"; the indices for a slot outside this registry.</summary>
        public string Describe(SlotRef slot)
            => Contains(slot) ? $"{_containers[slot.ContainerIndex].Id}/{this[slot].Id}" : slot.ToString();

        private void CheckSlot(SlotRef slot)
        {
            if (!Contains(slot))
                throw new ArgumentOutOfRangeException(nameof(slot), slot, "Not a slot in this container registry.");
        }
    }
}
