using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;

namespace Game.Core.Net
{
    /// <summary>What one inventory message from the server says. One byte on the wire; add new values at the end only.</summary>
    public enum InventoryMessageKind : byte
    {
        /// <summary>Forget every item: a full send follows (a connection going in game).</summary>
        Reset = 1,

        /// <summary>An item's data (<see cref="ItemSnapshot"/>), new to the client or changed.</summary>
        ItemData = 2,

        /// <summary>Where an item is now, and whether it gives nothing.</summary>
        ItemPlaced = 3,

        /// <summary>The client no longer holds the item.</summary>
        ItemGone = 4,

        /// <summary>The answer to one of the client's move requests.</summary>
        MoveResult = 5,
    }

    /// <summary>
    /// One server-to-client inventory message, decoded. Which fields mean something depends on <see cref="Kind"/>; the
    /// factories set exactly those. Slots travel as container and slot ids, never indices. Encoded by
    /// <see cref="InventoryWire"/>.
    /// </summary>
    public sealed class InventoryMessage
    {
        private static readonly UnmetRequirement[] NoUnmet = Array.Empty<UnmetRequirement>();

        public InventoryMessageKind Kind { get; }

        /// <summary>The item's handle; 0 for Reset.</summary>
        public uint Handle { get; }

        /// <summary>ItemData only.</summary>
        public ItemSnapshot Snapshot { get; }

        /// <summary>ItemPlaced only: grid or slot.</summary>
        public ItemLocationKind LocationKind { get; }

        /// <summary>ItemPlaced in the grid only: the top-left cell; -1 otherwise.</summary>
        public int X { get; }
        public int Y { get; }

        /// <summary>ItemPlaced in a slot only; null otherwise.</summary>
        public string ContainerId { get; }
        public string SlotId { get; }

        /// <summary>ItemPlaced only: an equipped item that gives nothing.</summary>
        public bool IsInactive { get; }

        /// <summary>MoveResult only: the client's sequence number from the request.</summary>
        public ushort Sequence { get; }

        /// <summary>MoveResult only.</summary>
        public MoveOutcome Outcome { get; }

        /// <summary>MoveResult with RequirementsNotMet only: the unmet requirements; empty otherwise.</summary>
        public IReadOnlyList<UnmetRequirement> Unmet { get; }

        private InventoryMessage(InventoryMessageKind kind, uint handle, ItemSnapshot snapshot = null,
                                 ItemLocationKind locationKind = 0, int x = -1, int y = -1, string containerId = null,
                                 string slotId = null, bool isInactive = false, ushort sequence = 0,
                                 MoveOutcome outcome = MoveOutcome.Moved, UnmetRequirement[] unmet = null)
        {
            Kind = kind;
            Handle = handle;
            Snapshot = snapshot;
            LocationKind = locationKind;
            X = x;
            Y = y;
            ContainerId = containerId;
            SlotId = slotId;
            IsInactive = isInactive;
            Sequence = sequence;
            Outcome = outcome;
            Unmet = unmet ?? NoUnmet;
        }

        public static InventoryMessage Reset() => new InventoryMessage(InventoryMessageKind.Reset, 0);

        public static InventoryMessage ItemData(uint handle, ItemSnapshot snapshot)
            => new InventoryMessage(InventoryMessageKind.ItemData, handle,
                                    snapshot: snapshot ?? throw new ArgumentNullException(nameof(snapshot)));

        public static InventoryMessage PlacedInGrid(uint handle, int x, int y, bool isInactive = false)
            => new InventoryMessage(InventoryMessageKind.ItemPlaced, handle, locationKind: ItemLocationKind.Grid,
                                    x: x, y: y, isInactive: isInactive);

        public static InventoryMessage PlacedInSlot(uint handle, string containerId, string slotId, bool isInactive)
            => new InventoryMessage(InventoryMessageKind.ItemPlaced, handle, locationKind: ItemLocationKind.Slot,
                                    containerId: containerId ?? throw new ArgumentNullException(nameof(containerId)),
                                    slotId: slotId ?? throw new ArgumentNullException(nameof(slotId)),
                                    isInactive: isInactive);

        public static InventoryMessage Gone(uint handle) => new InventoryMessage(InventoryMessageKind.ItemGone, handle);

        /// <param name="sequence">The sequence number from the client's request.</param>
        /// <param name="handle">The item handle from the request.</param>
        /// <param name="outcome">What happened.</param>
        /// <param name="unmet">The unmet requirements when the outcome is RequirementsNotMet; null otherwise.</param>
        public static InventoryMessage MoveResult(ushort sequence, uint handle, MoveOutcome outcome,
                                                  IReadOnlyList<UnmetRequirement> unmet = null)
        {
            UnmetRequirement[] copy = NoUnmet;
            if (unmet != null && unmet.Count > 0)
            {
                copy = new UnmetRequirement[unmet.Count];
                for (int i = 0; i < copy.Length; i++)
                    copy[i] = unmet[i];
            }
            return new InventoryMessage(InventoryMessageKind.MoveResult, handle, sequence: sequence, outcome: outcome, unmet: copy);
        }

        /// <summary>The ItemPlaced message for a captured entry; slots become container and slot ids.</summary>
        public static InventoryMessage Placed(in InventoryEntry entry, ContainerRegistry containers)
        {
            if (containers == null)
                throw new ArgumentNullException(nameof(containers));
            ItemLocation at = entry.Location;
            if (at.Kind == ItemLocationKind.Grid)
                return PlacedInGrid(entry.Handle, at.X, at.Y, entry.IsInactive);
            ContainerDefinition container = containers[at.Slot.ContainerIndex];
            return PlacedInSlot(entry.Handle, container.Id, container.Slots[at.Slot.SlotIndex].Id, entry.IsInactive);
        }

        /// <summary>
        /// The messages for a delta, in send order: ItemGone for each gone handle, ItemData for each changed item (an
        /// unidentified item's mods left out, see <see cref="ItemSnapshot.From"/>), then ItemPlaced for each placement.
        /// </summary>
        public static List<InventoryMessage> FromDelta(InventoryDelta delta, GameData data)
        {
            if (delta == null)
                throw new ArgumentNullException(nameof(delta));
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            var messages = new List<InventoryMessage>(delta.Gone.Count + delta.Data.Count + delta.Placed.Count);
            foreach (uint handle in delta.Gone)
                messages.Add(Gone(handle));
            foreach (InventoryEntry entry in delta.Data)
                messages.Add(ItemData(entry.Handle, ItemSnapshot.From(entry.Item, data.Mods)));
            foreach (InventoryEntry entry in delta.Placed)
                messages.Add(Placed(entry, data.Containers));
            return messages;
        }

        public override string ToString()
        {
            switch (Kind)
            {
                case InventoryMessageKind.Reset: return "Reset";
                case InventoryMessageKind.ItemData: return $"ItemData #{Handle} {Snapshot.BaseId}";
                case InventoryMessageKind.ItemPlaced:
                    string where = LocationKind == ItemLocationKind.Grid ? $"grid ({X}, {Y})" : $"{ContainerId}/{SlotId}";
                    return $"ItemPlaced #{Handle} {where}{(IsInactive ? " inactive" : "")}";
                case InventoryMessageKind.ItemGone: return $"ItemGone #{Handle}";
                default: return $"MoveResult seq {Sequence} #{Handle} {Outcome}";
            }
        }
    }
}
