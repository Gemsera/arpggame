using System;
using System.Collections.Generic;
using Game.Core.Items;

namespace Game.Core.Characters
{
    /// <summary>
    /// What happened to one inventory move (<see cref="InventoryMoves"/>) or why the request for it was refused
    /// (<see cref="InventoryMoveRequest"/>). One byte on the wire; add new values at the end only.
    /// </summary>
    public enum MoveOutcome : byte
    {
        /// <summary>The item moved.</summary>
        Moved,

        /// <summary>The item is already there (same cell, same slot). Nothing changed.</summary>
        NoChange,

        /// <summary>
        /// No such item for this character: unknown handle, or the item isn't in this character's backpack or
        /// equipment (another player's item, a ground item).
        /// </summary>
        NotFound,

        /// <summary>The target isn't a place: unknown kind, a cell outside the grid (or an item that would stick out), unknown slot.</summary>
        BadTarget,

        /// <summary>The slot doesn't take the item's class.</summary>
        SlotDoesNotAccept,

        /// <summary>A slot-to-slot move would leave an item blocking an occupied slot.</summary>
        Blocked,

        /// <summary>The character doesn't meet the item's requirements (see <see cref="MoveResult.Unmet"/>).</summary>
        RequirementsNotMet,

        /// <summary>The backpack has no room for the item, or for the items an equip pushes out.</summary>
        NoRoom,

        /// <summary>The target cells hold another item (U8 refuses instead of swapping onto the cursor).</summary>
        CellsOccupied,

        /// <summary>The player is dead.</summary>
        Dead,
    }

    /// <summary>Where a move sends an item. Wire values: 0 is never valid, so a zeroed request is refused.</summary>
    public enum MoveTargetKind : byte
    {
        /// <summary>A backpack cell: the item's top-left cell goes to (X, Y).</summary>
        Grid = 1,

        /// <summary>An equipment slot (any container: equipment, charms).</summary>
        Slot = 2,

        /// <summary>
        /// Ctrl+click: from the backpack into the first empty, unblocked slot that takes the item (containers in
        /// display order, slots in data order), else the first slot that takes it; from a slot to the first free
        /// backpack spot.
        /// </summary>
        Auto = 3,
    }

    /// <summary>The target of a move: a cell, a slot, or "auto".</summary>
    public readonly struct MoveTarget : IEquatable<MoveTarget>
    {
        public MoveTargetKind Kind { get; }

        /// <summary>Grid only: the cell for the item's top-left corner; -1 otherwise.</summary>
        public int X { get; }
        public int Y { get; }

        /// <summary>Slot only; default otherwise.</summary>
        public SlotRef Slot { get; }

        private MoveTarget(MoveTargetKind kind, int x, int y, SlotRef slot)
        {
            Kind = kind;
            X = x;
            Y = y;
            Slot = slot;
        }

        public static MoveTarget Grid(int x, int y) => new MoveTarget(MoveTargetKind.Grid, x, y, default);

        public static MoveTarget InSlot(SlotRef slot) => new MoveTarget(MoveTargetKind.Slot, -1, -1, slot);

        public static MoveTarget Auto => new MoveTarget(MoveTargetKind.Auto, -1, -1, default);

        public bool Equals(MoveTarget other) => Kind == other.Kind && X == other.X && Y == other.Y && Slot == other.Slot;
        public override bool Equals(object obj) => obj is MoveTarget other && Equals(other);
        public override int GetHashCode() => HashCode.Combine((int)Kind, X, Y, Slot);

        public override string ToString()
            => Kind == MoveTargetKind.Grid ? $"grid ({X}, {Y})" : Kind == MoveTargetKind.Slot ? $"slot {Slot}" : Kind.ToString();
    }

    /// <summary>The outcome of one move.</summary>
    public sealed class MoveResult
    {
        public MoveOutcome Outcome { get; }
        public bool Succeeded => Outcome == MoveOutcome.Moved;

        /// <summary>Every unmet requirement when <see cref="Outcome"/> is RequirementsNotMet; empty otherwise.</summary>
        public IReadOnlyList<UnmetRequirement> Unmet { get; }

        private MoveResult(MoveOutcome outcome, IReadOnlyList<UnmetRequirement> unmet)
        {
            Outcome = outcome;
            Unmet = unmet;
        }

        public static MoveResult Of(MoveOutcome outcome)
        {
            if (outcome == MoveOutcome.RequirementsNotMet)
                throw new ArgumentException("Use NotMet for RequirementsNotMet; it carries the unmet list.", nameof(outcome));
            return new MoveResult(outcome, Array.Empty<UnmetRequirement>());
        }

        public static MoveResult NotMet(IReadOnlyList<UnmetRequirement> unmet)
            => new MoveResult(MoveOutcome.RequirementsNotMet, unmet ?? throw new ArgumentNullException(nameof(unmet)));

        public override string ToString() => Outcome.ToString();
    }
}
