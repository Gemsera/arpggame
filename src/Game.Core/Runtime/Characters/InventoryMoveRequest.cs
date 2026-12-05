using System;
using Game.Core.Items;

namespace Game.Core.Characters
{
    /// <summary>
    /// The server's check of a client's move request, before <see cref="InventoryMoves"/> runs. A client can send
    /// anything, so nothing in the request is trusted: the handle must name an item in THIS character's backpack or
    /// slots, and the target must be a real place for this character.
    /// </summary>
    /// <remarks>
    /// Checked in this order, first failure wins: player alive (Dead); handle known to the table (NotFound); item in
    /// this character's backpack or slots (NotFound: another player's item and a ground item look the same as an
    /// unknown handle, so a client learns nothing about items it doesn't hold); target kind known (BadTarget); for
    /// Grid, the cell inside the backpack (BadTarget; whether the whole item fits is <see cref="InventoryMoves"/>'s
    /// check); for Slot, the container and slot ids exist (BadTarget). Ids, never indices, come from the wire.
    /// </remarks>
    public static class InventoryMoveRequest
    {
        /// <param name="handles">The server's handle table.</param>
        /// <param name="character">The sender's character.</param>
        /// <param name="alive">Whether the sender's player is alive.</param>
        /// <param name="handle">The item handle from the request.</param>
        /// <param name="targetKind">The <see cref="MoveTargetKind"/> byte from the request.</param>
        /// <param name="x">Grid only: the cell column.</param>
        /// <param name="y">Grid only: the cell row.</param>
        /// <param name="containerId">Slot only: the container id, e.g. "equipment".</param>
        /// <param name="slotId">Slot only: the slot id, e.g. "ring_1".</param>
        /// <param name="item">The item to move, when the request is usable.</param>
        /// <param name="target">The checked target, when the request is usable.</param>
        /// <param name="failure">Why the request was refused; Moved (unused) when it is usable.</param>
        /// <returns>True when the request can go to <see cref="InventoryMoves.Move"/>.</returns>
        public static bool TryResolve(ItemHandleTable handles, Character character, bool alive, uint handle, byte targetKind,
                                      int x, int y, string containerId, string slotId,
                                      out Item item, out MoveTarget target, out MoveOutcome failure)
        {
            if (handles == null)
                throw new ArgumentNullException(nameof(handles));
            if (character == null)
                throw new ArgumentNullException(nameof(character));

            item = null;
            target = default;
            failure = MoveOutcome.Moved;

            if (!alive)
                return Refuse(MoveOutcome.Dead, out failure);

            if (!handles.TryGetItem(handle, out Item found))
                return Refuse(MoveOutcome.NotFound, out failure);
            if (!character.Inventory.Contains(found) && !character.TryFindSlotOf(found, out _))
                return Refuse(MoveOutcome.NotFound, out failure);

            switch ((MoveTargetKind)targetKind)
            {
                case MoveTargetKind.Grid:
                    InventoryGrid grid = character.Inventory;
                    if (x < 0 || y < 0 || x >= grid.Width || y >= grid.Height)
                        return Refuse(MoveOutcome.BadTarget, out failure);
                    target = MoveTarget.Grid(x, y);
                    break;
                case MoveTargetKind.Slot:
                    if (!character.TryFindSlot(containerId, slotId, out SlotRef slot))
                        return Refuse(MoveOutcome.BadTarget, out failure);
                    target = MoveTarget.InSlot(slot);
                    break;
                case MoveTargetKind.Auto:
                    target = MoveTarget.Auto;
                    break;
                default:
                    return Refuse(MoveOutcome.BadTarget, out failure);
            }

            item = found;
            return true;
        }

        private static bool Refuse(MoveOutcome why, out MoveOutcome failure)
        {
            failure = why;
            return false;
        }
    }
}
