using System;
using Game.Core.Characters;
using Game.Core.Net;

namespace Game.Presentation
{
    /// <summary>Where an item is in the client's mirror: a backpack cell or a slot (by ids).</summary>
    public readonly struct CursorLocation : IEquatable<CursorLocation>
    {
        public ItemLocationKind Kind { get; }
        public int X { get; }
        public int Y { get; }
        public string ContainerId { get; }
        public string SlotId { get; }

        private CursorLocation(ItemLocationKind kind, int x, int y, string containerId, string slotId)
        {
            Kind = kind;
            X = x;
            Y = y;
            ContainerId = containerId;
            SlotId = slotId;
        }

        public static CursorLocation Grid(int x, int y) => new CursorLocation(ItemLocationKind.Grid, x, y, null, null);

        public static CursorLocation Slot(string containerId, string slotId)
            => new CursorLocation(ItemLocationKind.Slot, -1, -1, containerId, slotId);

        /// <summary>The entry's place; false if the server hasn't placed it yet.</summary>
        public static bool TryOf(InventoryMirror.Entry entry, out CursorLocation location)
        {
            location = default;
            if (entry == null || !entry.IsPlaced)
                return false;
            location = entry.LocationKind == ItemLocationKind.Grid
                ? Grid(entry.X, entry.Y)
                : Slot(entry.ContainerId, entry.SlotId);
            return true;
        }

        public bool Equals(CursorLocation other)
            => Kind == other.Kind && X == other.X && Y == other.Y
               && string.Equals(ContainerId, other.ContainerId, StringComparison.Ordinal)
               && string.Equals(SlotId, other.SlotId, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is CursorLocation other && Equals(other);
        public override int GetHashCode() => HashCode.Combine((int)Kind, X, Y, ContainerId, SlotId);
        public static bool operator ==(CursorLocation a, CursorLocation b) => a.Equals(b);
        public static bool operator !=(CursorLocation a, CursorLocation b) => !a.Equals(b);
        public override string ToString() => Kind == ItemLocationKind.Grid ? $"grid ({X}, {Y})" : $"{ContainerId}/{SlotId}";
    }

    /// <summary>A move the cursor wants sent to the server: becomes one InventoryMoveRpc.</summary>
    public readonly struct CursorRequest
    {
        public ushort Sequence { get; }
        public uint Handle { get; }
        public MoveTargetKind TargetKind { get; }
        public int X { get; }
        public int Y { get; }
        public string ContainerId { get; }
        public string SlotId { get; }

        public CursorRequest(ushort sequence, uint handle, MoveTargetKind targetKind, int x, int y, string containerId, string slotId)
        {
            Sequence = sequence;
            Handle = handle;
            TargetKind = targetKind;
            X = x;
            Y = y;
            ContainerId = containerId;
            SlotId = slotId;
        }

        public override string ToString() => $"seq {Sequence} #{Handle} {TargetKind} ({X}, {Y}) {ContainerId}/{SlotId}";
    }

    public enum CursorState : byte
    {
        /// <summary>Nothing held.</summary>
        Empty,

        /// <summary>An item picked up, not sent anywhere yet. Can be cancelled.</summary>
        Holding,

        /// <summary>A move sent; waiting for the server. Can't be cancelled.</summary>
        Pending,
    }

    /// <summary>What <see cref="InventoryCursor.Update"/> did.</summary>
    public enum CursorUpdate : byte
    {
        None,

        /// <summary>The pending move settled (the server's result and placement both arrived).</summary>
        Settled,

        /// <summary>The held or pending item left the inventory (gone, or a Reset): the cursor is empty.</summary>
        Cleared,

        /// <summary>No answer within <see cref="InventoryCursor.PendingTimeoutSeconds"/>: the cursor gave up.</summary>
        TimedOut,
    }

    /// <summary>
    /// The inventory cursor: which item the player holds and whether a move for it is on its way. Pure C#; the panel
    /// system feeds it every frame, open panel or not, so a pending move always settles.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Empty → <see cref="Pick"/> → Holding → <see cref="Send"/> → Pending → settled → Empty. Ctrl+click goes straight from
    /// Empty to Pending (<see cref="SendDirect"/>). Only Holding can be cancelled; a sent move can't be taken back.
    /// </para>
    /// <para>
    /// A pending move settles when the server's MoveResult with its sequence arrives and: it's a refusal (the item never
    /// left its place), or NoChange, or Moved and the mirror shows the item somewhere other than where it was sent from
    /// (whichever of the result and the placement comes first, the cursor waits for the other, so the item never flickers
    /// back). It also clears when the item leaves the mirror or a Reset arrives, and gives up after
    /// <see cref="PendingTimeoutSeconds"/>. Results for any other sequence or handle are ignored.
    /// </para>
    /// </remarks>
    public sealed class InventoryCursor
    {
        public const double PendingTimeoutSeconds = 5.0;

        private ushort _lastSequence;
        private int _resetCount;
        private bool _movedConfirmed;
        private double _sentAt;

        public CursorState State { get; private set; }

        /// <summary>The held or pending item's handle; 0 when empty.</summary>
        public uint Handle { get; private set; }

        /// <summary>Where the held item was picked up, or where the pending item was when sent.</summary>
        public CursorLocation From { get; private set; }

        /// <summary>The pending move's sequence number.</summary>
        public ushort Sequence { get; private set; }

        public bool IsEmpty => State == CursorState.Empty;

        /// <summary>Picks up an item. Only from Empty; false otherwise.</summary>
        /// <param name="handle">The item's handle (1 or more).</param>
        /// <param name="from">Where it is in the mirror.</param>
        /// <param name="resetCount">The mirror's ResetCount now, so a later Reset clears the cursor.</param>
        public bool Pick(uint handle, CursorLocation from, int resetCount)
        {
            if (State != CursorState.Empty || handle == 0)
                return false;
            State = CursorState.Holding;
            Handle = handle;
            From = from;
            _resetCount = resetCount;
            return true;
        }

        /// <summary>Puts the held item back (it never left its place). Only from Holding; false otherwise.</summary>
        public bool Cancel()
        {
            if (State != CursorState.Holding)
                return false;
            Clear();
            return true;
        }

        /// <summary>Sends the held item to a target: Holding → Pending. Throws when nothing is held.</summary>
        public CursorRequest Send(MoveTargetKind kind, int x, int y, string containerId, string slotId, double now)
        {
            if (State != CursorState.Holding)
                throw new InvalidOperationException("Send needs a held item; use SendDirect for ctrl+click.");
            return StartPending(kind, x, y, containerId, slotId, now);
        }

        /// <summary>
        /// Ctrl+click: sends an item without holding it first (Empty → Pending). Null when the cursor isn't empty.
        /// </summary>
        public CursorRequest? SendDirect(uint handle, CursorLocation from, MoveTargetKind kind, int resetCount, double now)
        {
            if (State != CursorState.Empty || handle == 0)
                return null;
            Handle = handle;
            From = from;
            _resetCount = resetCount;
            return StartPending(kind, -1, -1, null, null, now);
        }

        /// <summary>
        /// Feeds one move result from the mirror. Returns the result when it settled a refusal (show its message); null
        /// otherwise (ignored, NoChange, or Moved still waiting for its placement).
        /// </summary>
        public InventoryMessage OnMoveResult(InventoryMessage result)
        {
            if (result == null || result.Kind != InventoryMessageKind.MoveResult)
                return null;
            if (State != CursorState.Pending || result.Sequence != Sequence || result.Handle != Handle)
                return null;

            switch (result.Outcome)
            {
                case MoveOutcome.Moved:
                    _movedConfirmed = true; // settles in Update once the placement shows
                    return null;
                case MoveOutcome.NoChange:
                    Clear();
                    return null;
                default:
                    Clear();
                    return result;
            }
        }

        /// <summary>Checks the mirror and the clock; call every frame, after feeding the move results.</summary>
        public CursorUpdate Update(InventoryMirror mirror, double now)
        {
            if (State == CursorState.Empty || mirror == null)
                return CursorUpdate.None;

            if (mirror.ResetCount != _resetCount || !mirror.TryGet(Handle, out InventoryMirror.Entry entry))
            {
                Clear();
                return CursorUpdate.Cleared;
            }
            if (State == CursorState.Holding)
                return CursorUpdate.None;

            if (_movedConfirmed && CursorLocation.TryOf(entry, out CursorLocation at) && at != From)
            {
                Clear();
                return CursorUpdate.Settled;
            }
            if (now - _sentAt >= PendingTimeoutSeconds)
            {
                Clear();
                return CursorUpdate.TimedOut;
            }
            return CursorUpdate.None;
        }

        private CursorRequest StartPending(MoveTargetKind kind, int x, int y, string containerId, string slotId, double now)
        {
            _lastSequence = unchecked((ushort)(_lastSequence + 1));
            Sequence = _lastSequence;
            State = CursorState.Pending;
            _movedConfirmed = false;
            _sentAt = now;
            return new CursorRequest(Sequence, Handle, kind, x, y, containerId, slotId);
        }

        private void Clear()
        {
            State = CursorState.Empty;
            Handle = 0;
            From = default;
            _movedConfirmed = false;
        }
    }
}
