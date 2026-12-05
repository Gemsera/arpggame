using System;
using System.Collections.Generic;
using Game.Core.Items;

namespace Game.Core.Characters
{
    /// <summary>
    /// Moves items between a character's backpack (<see cref="Character.Inventory"/>) and its slots, keeping each item in
    /// exactly one place. The server runs one move per checked client request (<see cref="InventoryMoveRequest"/>); the
    /// rules live here so they can be tested without Unity.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A move either happens completely or not at all: a refusal leaves the backpack and the equipment as they were.
    /// Equips can't be undone safely (an item that was equipped while inactive would be refused if put back), so an
    /// equip is previewed first (<see cref="Character.PreviewEquip"/>), the backpack is changed second (every step
    /// recorded so it can be rolled back), and the equip is committed last, when it can no longer fail.
    /// </para>
    /// <para>
    /// Items an equip pushes out (the slot's old item, an off hand under a two-hander) go back into the backpack: each
    /// first into the cells the equipped item left, if it fits there, otherwise into the first free spot. If they don't
    /// all fit, the move is refused with NoRoom.
    /// </para>
    /// <para>
    /// U8 has no cursor on the server, so a move onto backpack cells holding another item is refused (CellsOccupied)
    /// instead of swapping. Slot-to-slot moves swap with the target slot's item (<see cref="Character.SwapSlots"/>).
    /// </para>
    /// </remarks>
    public static class InventoryMoves
    {
        /// <summary>
        /// Moves <paramref name="item"/>, which must be in the character's backpack or one of its slots (NotFound
        /// otherwise), to <paramref name="target"/>.
        /// </summary>
        public static MoveResult Move(Character character, Item item, MoveTarget target)
        {
            if (character == null)
                throw new ArgumentNullException(nameof(character));
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            InventoryGrid grid = character.Inventory;
            bool inGrid = grid.TryGetPosition(item, out int fromX, out int fromY);
            bool inSlot = character.TryFindSlotOf(item, out SlotRef fromSlot);
            if (!inGrid && !inSlot)
                return MoveResult.Of(MoveOutcome.NotFound);

            switch (target.Kind)
            {
                case MoveTargetKind.Grid:
                    return inGrid
                        ? GridToGrid(grid, item, fromX, fromY, target.X, target.Y)
                        : SlotToGrid(character, grid, item, fromSlot, target.X, target.Y);
                case MoveTargetKind.Slot:
                    if (!character.Data.Containers.Contains(target.Slot))
                        return MoveResult.Of(MoveOutcome.BadTarget);
                    return inGrid
                        ? GridToSlot(character, grid, item, fromX, fromY, target.Slot)
                        : SlotToSlot(character, fromSlot, target.Slot);
                case MoveTargetKind.Auto:
                    return inGrid
                        ? AutoFromGrid(character, grid, item, fromX, fromY)
                        : AutoFromSlot(character, grid, item, fromSlot);
                default:
                    return MoveResult.Of(MoveOutcome.BadTarget);
            }
        }

        // --- backpack to backpack ---

        private static MoveResult GridToGrid(InventoryGrid grid, Item item, int fromX, int fromY, int x, int y)
        {
            if (x == fromX && y == fromY)
                return MoveResult.Of(MoveOutcome.NoChange);
            if (!Inside(grid, item, x, y))
                return MoveResult.Of(MoveOutcome.BadTarget);

            // Taken out first, so a move that overlaps the item's own cells works.
            grid.Remove(item);
            if (grid.TryPlace(item, x, y))
                return MoveResult.Of(MoveOutcome.Moved);
            PutBack(grid, item, fromX, fromY);
            return MoveResult.Of(MoveOutcome.CellsOccupied);
        }

        // --- slot to backpack ---

        private static MoveResult SlotToGrid(Character character, InventoryGrid grid, Item item, SlotRef fromSlot, int x, int y)
        {
            if (!Inside(grid, item, x, y))
                return MoveResult.Of(MoveOutcome.BadTarget);
            if (!grid.CanPlace(item, x, y))
                return MoveResult.Of(MoveOutcome.CellsOccupied);

            character.Unequip(fromSlot);
            if (!grid.TryPlace(item, x, y))
                throw new InvalidOperationException("The backpack refused a spot it had just reported free.");
            return MoveResult.Of(MoveOutcome.Moved);
        }

        private static MoveResult AutoFromSlot(Character character, InventoryGrid grid, Item item, SlotRef fromSlot)
        {
            if (!grid.HasRoomFor(item))
                return MoveResult.Of(MoveOutcome.NoRoom);
            character.Unequip(fromSlot);
            if (!grid.TryAutoPlace(item, out _, out _))
                throw new InvalidOperationException("The backpack refused an item it had just reported room for.");
            return MoveResult.Of(MoveOutcome.Moved);
        }

        // --- backpack to slot ---

        private static MoveResult GridToSlot(Character character, InventoryGrid grid, Item item, int fromX, int fromY, SlotRef slot)
        {
            EquipResult preview = character.PreviewEquip(slot, item);
            if (!preview.Succeeded)
                return FromEquip(preview);

            // Make room: the item leaves the backpack, and everything it pushes out goes in.
            grid.Remove(item);
            var placed = new List<Item>(preview.Displaced.Count);
            foreach (DisplacedItem d in preview.Displaced)
            {
                bool ok = (grid.CanPlace(d.Item, fromX, fromY) && grid.TryPlace(d.Item, fromX, fromY))
                          || grid.TryAutoPlace(d.Item, out _, out _);
                if (!ok)
                {
                    foreach (Item p in placed)
                        grid.Remove(p);
                    PutBack(grid, item, fromX, fromY);
                    return MoveResult.Of(MoveOutcome.NoRoom);
                }
                placed.Add(d.Item);
            }

            EquipResult equipped = character.Equip(slot, item);
            if (!equipped.Succeeded) // can't happen: nothing changed on the character since the preview
            {
                foreach (Item p in placed)
                    grid.Remove(p);
                PutBack(grid, item, fromX, fromY);
                throw new InvalidOperationException($"Equip failed ({equipped.Failure}) right after its preview succeeded.");
            }
            return MoveResult.Of(MoveOutcome.Moved);
        }

        private static MoveResult AutoFromGrid(Character character, InventoryGrid grid, Item item, int fromX, int fromY)
        {
            if (!TryFindAutoSlot(character, item, out SlotRef slot))
                return MoveResult.Of(MoveOutcome.SlotDoesNotAccept);
            return GridToSlot(character, grid, item, fromX, fromY, slot);
        }

        /// <summary>
        /// The first empty, unblocked slot that takes the item (containers in display order, slots in data order);
        /// otherwise the first slot that takes it at all.
        /// </summary>
        private static bool TryFindAutoSlot(Character character, Item item, out SlotRef slot)
        {
            ContainerRegistry containers = character.Data.Containers;
            bool haveFallback = false;
            slot = default;
            foreach (ContainerDefinition container in containers.InDisplayOrder)
            {
                for (int s = 0; s < container.Slots.Count; s++)
                {
                    if (!container.Slots[s].Accepts(item.Base.ClassIndex))
                        continue;
                    var candidate = new SlotRef(container.Index, s);
                    SlotStatus status = character.GetSlot(candidate);
                    if (status.IsEmpty && status.BlockedBy == null)
                    {
                        slot = candidate;
                        return true;
                    }
                    if (!haveFallback)
                    {
                        slot = candidate;
                        haveFallback = true;
                    }
                }
            }
            return haveFallback;
        }

        // --- slot to slot ---

        private static MoveResult SlotToSlot(Character character, SlotRef from, SlotRef to)
        {
            if (from == to)
                return MoveResult.Of(MoveOutcome.NoChange);
            return FromEquip(character.SwapSlots(from, to));
        }

        // --- helpers ---

        private static MoveResult FromEquip(EquipResult r)
        {
            switch (r.Failure)
            {
                case EquipFailure.None: return MoveResult.Of(MoveOutcome.Moved);
                case EquipFailure.SlotDoesNotAccept: return MoveResult.Of(MoveOutcome.SlotDoesNotAccept);
                case EquipFailure.AlreadyEquipped: return MoveResult.Of(MoveOutcome.NoChange);
                case EquipFailure.RequirementsNotMet: return MoveResult.NotMet(r.Unmet);
                case EquipFailure.Blocked: return MoveResult.Of(MoveOutcome.Blocked);
                default: throw new ArgumentOutOfRangeException(nameof(r), r.Failure, "Unknown equip failure.");
            }
        }

        /// <summary>Whether the item, with its top-left cell at (x, y), stays inside the grid.</summary>
        private static bool Inside(InventoryGrid grid, Item item, int x, int y)
        {
            ItemSize size = item.Base.Size;
            return x >= 0 && y >= 0 && x <= grid.Width - size.Width && y <= grid.Height - size.Height;
        }

        private static void PutBack(InventoryGrid grid, Item item, int x, int y)
        {
            if (!grid.TryPlace(item, x, y))
                throw new InvalidOperationException("Couldn't put an item back where it was; the backpack is inconsistent.");
        }
    }
}
