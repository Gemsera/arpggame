using System;
using System.Collections.Generic;
using Game.Core.Items;

namespace Game.Core.Characters
{
    /// <summary>Why <see cref="Character.Equip"/> refused an item.</summary>
    public enum EquipFailure : byte
    {
        /// <summary>The item was equipped.</summary>
        None,

        /// <summary>The slot doesn't accept the item's class.</summary>
        SlotDoesNotAccept,

        /// <summary>The item is already equipped (in this slot or another).</summary>
        AlreadyEquipped,

        /// <summary>The character doesn't meet the item's requirements (see <see cref="EquipResult.Unmet"/>).</summary>
        RequirementsNotMet,

        /// <summary>
        /// <see cref="Character.SwapSlots"/> only: after the swap an item would block a slot that holds an item
        /// (a two-hander landing in the main hand while the off hand is full).
        /// </summary>
        Blocked,
    }

    /// <summary>An item an equip took out of a slot, handed back to the caller (later: the inventory).</summary>
    public readonly struct DisplacedItem
    {
        /// <summary>The slot it was in.</summary>
        public SlotRef Slot { get; }
        public Item Item { get; }

        public DisplacedItem(SlotRef slot, Item item)
        {
            Slot = slot;
            Item = item ?? throw new ArgumentNullException(nameof(item));
        }
    }

    /// <summary>The outcome of <see cref="Character.Equip"/>, <see cref="Character.PreviewEquip"/> and <see cref="Character.SwapSlots"/>.</summary>
    public sealed class EquipResult
    {
        public EquipFailure Failure { get; }
        public bool Succeeded => Failure == EquipFailure.None;

        /// <summary>
        /// Items taken out to make room: the slot's old item first, then any item a block pushed out
        /// (an off hand under a two-hander, or a two-hander when equipping the off hand).
        /// Empty when the equip failed.
        /// </summary>
        public IReadOnlyList<DisplacedItem> Displaced { get; }

        /// <summary>Every unmet requirement when <see cref="Failure"/> is RequirementsNotMet; empty otherwise.</summary>
        public IReadOnlyList<UnmetRequirement> Unmet { get; }

        private EquipResult(EquipFailure failure, IReadOnlyList<DisplacedItem> displaced, IReadOnlyList<UnmetRequirement> unmet)
        {
            Failure = failure;
            Displaced = displaced;
            Unmet = unmet;
        }

        internal static EquipResult Success(IReadOnlyList<DisplacedItem> displaced)
            => new EquipResult(EquipFailure.None, displaced, Array.Empty<UnmetRequirement>());

        internal static EquipResult Fail(EquipFailure failure)
            => new EquipResult(failure, Array.Empty<DisplacedItem>(), Array.Empty<UnmetRequirement>());

        internal static EquipResult Fail(IReadOnlyList<UnmetRequirement> unmet)
            => new EquipResult(EquipFailure.RequirementsNotMet, Array.Empty<DisplacedItem>(), unmet);
    }

    /// <summary>One slot as the character sheet shows it: what's in it and whether it counts.</summary>
    public sealed class SlotStatus
    {
        public SlotRef Slot { get; }
        public ContainerDefinition Container { get; }
        public SlotDefinition Definition { get; }

        /// <summary>The equipped item, or null if the slot is empty.</summary>
        public Item Item { get; }
        public bool IsEmpty => Item == null;

        /// <summary>True when the slot holds an item that is active. False for an empty slot.</summary>
        public bool IsActive => Item != null && Reason == InactiveReason.None;

        /// <summary>Why the item gives nothing; None for an active item or an empty slot.</summary>
        public InactiveReason Reason { get; }

        /// <summary>Every unmet requirement of an inactive item; empty otherwise.</summary>
        public IReadOnlyList<UnmetRequirement> Unmet { get; }

        /// <summary>
        /// The slot whose item blocks this one (the main hand holding a two-hander, for the off hand),
        /// or null. A blocked slot is always empty.
        /// </summary>
        public SlotRef? BlockedBy { get; }

        internal SlotStatus(SlotRef slot, ContainerDefinition container, SlotDefinition definition, Item item,
                            InactiveReason reason, IReadOnlyList<UnmetRequirement> unmet, SlotRef? blockedBy)
        {
            Slot = slot;
            Container = container;
            Definition = definition;
            Item = item;
            Reason = reason;
            Unmet = unmet;
            BlockedBy = blockedBy;
        }
    }
}
