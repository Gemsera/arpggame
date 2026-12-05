using System.Collections.Generic;
using System.Text;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Net;

namespace Game.Presentation
{
    /// <summary>
    /// The client's copy of its own inventory, built only from the server's messages (Game.Core.Net.InventoryMessage):
    /// per handle, the item's snapshot, the item built from it, where it is and whether it gives nothing. Plain C#, so it
    /// is tested without a world; <see cref="InventoryReceiveSystem"/> feeds it. The client never changes it on its own:
    /// a move shows only once the server's messages arrive.
    /// </summary>
    /// <remarks>
    /// Move results are queued for the inventory cursor (U8c) to take; at most <see cref="MaxQueuedResults"/> wait, the
    /// oldest dropped first, so the queue can't grow while nothing reads it. Problems (a placement for an unknown handle,
    /// a snapshot the client's data can't build) are returned as text for the caller to log; they never throw.
    /// </remarks>
    public sealed class InventoryMirror
    {
        public const int MaxQueuedResults = 32;

        /// <summary>One held item as the server last described it.</summary>
        public sealed class Entry
        {
            public uint Handle { get; internal set; }
            public ItemSnapshot Snapshot { get; internal set; }

            /// <summary>The item built from <see cref="Snapshot"/> with the client's data; null if it couldn't be built.</summary>
            public Item Item { get; internal set; }

            /// <summary>False until the first ItemPlaced for this handle.</summary>
            public bool IsPlaced { get; internal set; }

            public ItemLocationKind LocationKind { get; internal set; }

            /// <summary>Grid only: the top-left cell.</summary>
            public int X { get; internal set; }
            public int Y { get; internal set; }

            /// <summary>Slot only.</summary>
            public string ContainerId { get; internal set; }
            public string SlotId { get; internal set; }

            /// <summary>An equipped item that gives nothing.</summary>
            public bool IsInactive { get; internal set; }

            /// <summary>Goes up whenever this entry's data or place changes.</summary>
            public int Version { get; internal set; }
        }

        private readonly Dictionary<uint, Entry> _entries = new Dictionary<uint, Entry>();
        private readonly Queue<InventoryMessage> _results = new Queue<InventoryMessage>();

        /// <summary>Goes up on every change; a view can compare it to know when to redraw.</summary>
        public int Version { get; private set; }

        /// <summary>How many Resets arrived (one per connection going in game).</summary>
        public int ResetCount { get; private set; }

        public int Count => _entries.Count;

        public IEnumerable<Entry> Entries => _entries.Values;

        public bool TryGet(uint handle, out Entry entry) => _entries.TryGetValue(handle, out entry);

        /// <summary>Takes the oldest queued move result; false when none is waiting.</summary>
        public bool TryTakeMoveResult(out InventoryMessage result)
        {
            if (_results.Count > 0)
            {
                result = _results.Dequeue();
                return true;
            }
            result = null;
            return false;
        }

        /// <summary>
        /// Applies one message. Returns null, or a problem to log (the message is then ignored, or for an item that can't
        /// be built, kept with a null <see cref="Entry.Item"/>).
        /// </summary>
        /// <param name="message">The decoded message.</param>
        /// <param name="data">The client's game data, for building items; null leaves every item unbuilt.</param>
        public string Apply(InventoryMessage message, GameData data)
        {
            switch (message.Kind)
            {
                case InventoryMessageKind.Reset:
                    _entries.Clear();
                    _results.Clear();
                    ResetCount++;
                    Version++;
                    return null;

                case InventoryMessageKind.ItemData:
                {
                    if (!_entries.TryGetValue(message.Handle, out Entry entry))
                    {
                        entry = new Entry { Handle = message.Handle };
                        _entries.Add(message.Handle, entry);
                    }
                    entry.Snapshot = message.Snapshot;
                    entry.Item = null;
                    entry.Version++;
                    Version++;
                    if (data == null)
                        return $"Item #{message.Handle} ({message.Snapshot.BaseId}) not built: no game data.";
                    if (!message.Snapshot.TryBuild(data, out Item item, out IReadOnlyList<string> errors))
                        return $"Item #{message.Handle} ({message.Snapshot.BaseId}) not built: {string.Join(" ", errors)}";
                    entry.Item = item;
                    return null;
                }

                case InventoryMessageKind.ItemPlaced:
                {
                    if (!_entries.TryGetValue(message.Handle, out Entry entry))
                        return $"Placement for unknown item #{message.Handle}; ignored.";
                    entry.IsPlaced = true;
                    entry.LocationKind = message.LocationKind;
                    entry.X = message.X;
                    entry.Y = message.Y;
                    entry.ContainerId = message.ContainerId;
                    entry.SlotId = message.SlotId;
                    entry.IsInactive = message.IsInactive;
                    entry.Version++;
                    Version++;
                    return null;
                }

                case InventoryMessageKind.ItemGone:
                    if (!_entries.Remove(message.Handle))
                        return $"Unknown item #{message.Handle} gone; ignored.";
                    Version++;
                    return null;

                case InventoryMessageKind.MoveResult:
                    if (_results.Count >= MaxQueuedResults)
                        _results.Dequeue();
                    _results.Enqueue(message);
                    return null;

                default:
                    return $"Unknown inventory message kind {message.Kind}; ignored.";
            }
        }

        /// <summary>The whole copy as log text: one line per item, slots first, then the backpack by cell.</summary>
        public string Describe()
        {
            var list = new List<Entry>(_entries.Values);
            list.Sort((a, b) =>
            {
                if (a.LocationKind != b.LocationKind)
                    return b.LocationKind.CompareTo(a.LocationKind); // slots (2) before grid (1)
                if (a.LocationKind == ItemLocationKind.Slot)
                    return string.CompareOrdinal(a.ContainerId + "/" + a.SlotId, b.ContainerId + "/" + b.SlotId);
                return a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y);
            });

            var sb = new StringBuilder();
            sb.Append(_entries.Count).Append(_entries.Count == 1 ? " item:" : " items:");
            foreach (Entry e in list)
            {
                ItemSnapshot s = e.Snapshot;
                sb.Append("\n  #").Append(e.Handle).Append(' ').Append(s != null ? s.BaseId : "?");
                if (s != null)
                {
                    sb.Append(" (").Append(s.Rarity);
                    if (!s.IsIdentified)
                        sb.Append(", unidentified");
                    sb.Append(')');
                }
                if (!e.IsPlaced)
                    sb.Append(" not placed");
                else if (e.LocationKind == ItemLocationKind.Grid)
                    sb.Append(" at (").Append(e.X).Append(", ").Append(e.Y).Append(')');
                else
                    sb.Append(" in ").Append(e.ContainerId).Append('/').Append(e.SlotId);
                if (e.IsInactive)
                    sb.Append(" INACTIVE");
                if (s != null && s.Mods.Count > 0)
                {
                    sb.Append(", mods:");
                    foreach (ModSnapshot m in s.Mods)
                        sb.Append(' ').Append(m.ModId).Append(" t").Append(m.TierIndex + 1);
                }
                if (s != null && e.Item == null)
                    sb.Append(" (not built)");
            }
            return sb.ToString();
        }
    }
}
