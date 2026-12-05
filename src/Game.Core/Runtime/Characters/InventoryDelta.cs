using System;
using System.Collections.Generic;
using Game.Core.Items;

namespace Game.Core.Characters
{
    /// <summary>Where a held item is: a backpack cell or a slot.</summary>
    public enum ItemLocationKind : byte
    {
        Grid = 1,
        Slot = 2,
    }

    /// <summary>A held item's place: its top-left backpack cell, or its slot.</summary>
    public readonly struct ItemLocation : IEquatable<ItemLocation>
    {
        public ItemLocationKind Kind { get; }

        /// <summary>Grid only; -1 otherwise.</summary>
        public int X { get; }
        public int Y { get; }

        /// <summary>Slot only; default otherwise. Send the container and slot ids, never this.</summary>
        public SlotRef Slot { get; }

        private ItemLocation(ItemLocationKind kind, int x, int y, SlotRef slot)
        {
            Kind = kind;
            X = x;
            Y = y;
            Slot = slot;
        }

        public static ItemLocation Grid(int x, int y) => new ItemLocation(ItemLocationKind.Grid, x, y, default);

        public static ItemLocation InSlot(SlotRef slot) => new ItemLocation(ItemLocationKind.Slot, -1, -1, slot);

        public bool Equals(ItemLocation other) => Kind == other.Kind && X == other.X && Y == other.Y && Slot == other.Slot;
        public override bool Equals(object obj) => obj is ItemLocation other && Equals(other);
        public override int GetHashCode() => HashCode.Combine((int)Kind, X, Y, Slot);
        public static bool operator ==(ItemLocation a, ItemLocation b) => a.Equals(b);
        public static bool operator !=(ItemLocation a, ItemLocation b) => !a.Equals(b);

        public override string ToString() => Kind == ItemLocationKind.Grid ? $"grid ({X}, {Y})" : $"slot {Slot}";
    }

    /// <summary>One held item as last captured: its handle, where it is, whether it gives nothing, and what decides its data.</summary>
    public readonly struct InventoryEntry
    {
        public uint Handle { get; }
        public Item Item { get; }
        public ItemLocation Location { get; }

        /// <summary>True for an equipped item that gives nothing (requirements). Always false in the backpack.</summary>
        public bool IsInactive { get; }

        /// <summary>The item's <see cref="Items.Item.Revision"/> when captured (bumped by mod changes).</summary>
        public int Revision { get; }

        /// <summary>Captured separately: identifying doesn't bump <see cref="Items.Item.Revision"/>.</summary>
        public bool IsIdentified { get; }

        /// <summary>Captured separately: changing the mod cap doesn't bump <see cref="Items.Item.Revision"/>.</summary>
        public int ModCap { get; }

        public InventoryEntry(uint handle, Item item, ItemLocation location, bool isInactive)
        {
            Handle = handle;
            Item = item ?? throw new ArgumentNullException(nameof(item));
            Location = location;
            IsInactive = isInactive;
            Revision = item.Revision;
            IsIdentified = item.IsIdentified;
            ModCap = item.ModCap;
        }

        /// <summary>True when the item's data (what <see cref="ItemSnapshot.From"/> sends) may differ from <paramref name="other"/>'s.</summary>
        internal bool DataDiffers(in InventoryEntry other)
            => !ReferenceEquals(Item, other.Item) || Revision != other.Revision || IsIdentified != other.IsIdentified
               || ModCap != other.ModCap;

        internal bool PlacementDiffers(in InventoryEntry other) => Location != other.Location || IsInactive != other.IsInactive;
    }

    /// <summary>
    /// Every item a character holds (slots, then backpack) at one moment, by handle. The server keeps the last state it
    /// sent each owner and diffs the next one against it (<see cref="InventoryDelta"/>).
    /// </summary>
    public sealed class InventoryState
    {
        /// <summary>Holds nothing: diff against it to send a full inventory (a connection going in game).</summary>
        public static readonly InventoryState Empty = new InventoryState(new List<InventoryEntry>());

        private readonly List<InventoryEntry> _entries;
        private readonly Dictionary<uint, int> _indexOf;

        private InventoryState(List<InventoryEntry> entries)
        {
            _entries = entries;
            _indexOf = new Dictionary<uint, int>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
                _indexOf.Add(entries[i].Handle, i);
        }

        /// <summary>Equipped items in container then slot order, then backpack items in placement order.</summary>
        public IReadOnlyList<InventoryEntry> Entries => _entries;

        public int Count => _entries.Count;

        public bool TryGet(uint handle, out InventoryEntry entry)
        {
            if (_indexOf.TryGetValue(handle, out int i))
            {
                entry = _entries[i];
                return true;
            }
            entry = default;
            return false;
        }

        /// <summary>
        /// The character's items now. Items without a handle get one (<see cref="ItemHandleTable.GetOrAssign"/>).
        /// Reads <see cref="Character.Slots"/>, so it may rebuild the character's stats.
        /// </summary>
        public static InventoryState Capture(Character character, ItemHandleTable handles)
        {
            if (character == null)
                throw new ArgumentNullException(nameof(character));
            if (handles == null)
                throw new ArgumentNullException(nameof(handles));

            var entries = new List<InventoryEntry>();
            foreach (SlotStatus status in character.Slots)
            {
                if (status.Item == null)
                    continue;
                entries.Add(new InventoryEntry(handles.GetOrAssign(status.Item), status.Item,
                                               ItemLocation.InSlot(status.Slot), !status.IsActive));
            }
            foreach (GridPlacement<Item> p in character.Inventory.Items)
                entries.Add(new InventoryEntry(handles.GetOrAssign(p.Item), p.Item, ItemLocation.Grid(p.X, p.Y), false));
            return new InventoryState(entries);
        }
    }

    /// <summary>
    /// What changed between the state last sent to an owner and the current one, as the sync system sends it, in this
    /// order: <see cref="Gone"/> (handles no longer held), <see cref="Data"/> (items new to the owner, or whose data
    /// changed: mods, identified, mod cap), then <see cref="Placed"/> (items new to the owner, moved, or whose
    /// inactive flag changed). A new item is in both Data and Placed, so a client always has an item's data before its
    /// place.
    /// </summary>
    public sealed class InventoryDelta
    {
        public IReadOnlyList<uint> Gone { get; }
        public IReadOnlyList<InventoryEntry> Data { get; }
        public IReadOnlyList<InventoryEntry> Placed { get; }

        public bool IsEmpty => Gone.Count == 0 && Data.Count == 0 && Placed.Count == 0;

        private InventoryDelta(List<uint> gone, List<InventoryEntry> data, List<InventoryEntry> placed)
        {
            Gone = gone;
            Data = data;
            Placed = placed;
        }

        /// <summary>
        /// The changes from <paramref name="lastSent"/> to <paramref name="current"/>. Pass <see cref="InventoryState.Empty"/>
        /// as lastSent for a full send. Lists follow each state's entry order.
        /// </summary>
        public static InventoryDelta Compute(InventoryState lastSent, InventoryState current)
        {
            if (lastSent == null)
                throw new ArgumentNullException(nameof(lastSent));
            if (current == null)
                throw new ArgumentNullException(nameof(current));

            var gone = new List<uint>();
            foreach (InventoryEntry old in lastSent.Entries)
            {
                if (!current.TryGet(old.Handle, out _))
                    gone.Add(old.Handle);
            }

            var data = new List<InventoryEntry>();
            var placed = new List<InventoryEntry>();
            foreach (InventoryEntry now in current.Entries)
            {
                if (!lastSent.TryGet(now.Handle, out InventoryEntry old))
                {
                    data.Add(now);
                    placed.Add(now);
                    continue;
                }
                if (now.DataDiffers(old))
                    data.Add(now);
                if (now.PlacementDiffers(old))
                    placed.Add(now);
            }
            return new InventoryDelta(gone, data, placed);
        }
    }
}
