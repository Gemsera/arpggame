using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Game.Core.Items
{
    /// <summary>
    /// Server-side names for items, so clients can point at one ("move item 42"): a <c>uint</c> handle per item,
    /// matched by reference. One table per server world. Handles are runtime-only (not saved) and never reused while
    /// the table lives, so a stale handle from a client finds nothing instead of finding another item. 0 is never a
    /// handle ("no item").
    /// </summary>
    /// <remarks>
    /// The table holds strong references: every path that takes an item out of the game for good (a character leaving,
    /// later dropping, smelting, selling) must call <see cref="Release"/>, or the item stays alive here.
    /// </remarks>
    public sealed class ItemHandleTable
    {
        private readonly Dictionary<Item, uint> _handleOf = new Dictionary<Item, uint>(ByReference.Instance);
        private readonly Dictionary<uint, Item> _itemOf = new Dictionary<uint, Item>();
        private uint _last;

        /// <summary>How many items have a handle now.</summary>
        public int Count => _itemOf.Count;

        /// <summary>The item's handle, giving it the next one (1, 2, 3...) if it has none.</summary>
        /// <exception cref="InvalidOperationException">All 4 294 967 295 handles were used.</exception>
        public uint GetOrAssign(Item item)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (_handleOf.TryGetValue(item, out uint handle))
                return handle;
            if (_last == uint.MaxValue)
                throw new InvalidOperationException("Item handles ran out.");
            handle = ++_last;
            _handleOf.Add(item, handle);
            _itemOf.Add(handle, item);
            return handle;
        }

        /// <summary>The item with this handle; false for 0, a released handle or one never given out.</summary>
        public bool TryGetItem(uint handle, out Item item) => _itemOf.TryGetValue(handle, out item);

        /// <summary>The item's handle; false if it has none.</summary>
        public bool TryGetHandle(Item item, out uint handle)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            return _handleOf.TryGetValue(item, out handle);
        }

        /// <summary>
        /// Forgets the item: its handle stops working and is never given out again. False if it had none.
        /// </summary>
        public bool Release(Item item)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (!_handleOf.TryGetValue(item, out uint handle))
                return false;
            _handleOf.Remove(item);
            _itemOf.Remove(handle);
            return true;
        }

        private sealed class ByReference : IEqualityComparer<Item>
        {
            public static readonly ByReference Instance = new ByReference();

            public bool Equals(Item a, Item b) => ReferenceEquals(a, b);

            public int GetHashCode(Item obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
