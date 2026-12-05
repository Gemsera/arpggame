using System;
using System.Collections.Generic;

namespace Game.Presentation
{
    /// <summary>
    /// The bookkeeping of a capped pool, without anything Unity: which items are free, which are in use and in what order
    /// they were taken. <see cref="Take"/> reuses a free item, creates one while under the cap, and at the cap takes back
    /// the oldest item in use (the caller restarts it). The pool never grows past its cap.
    /// </summary>
    public sealed class PoolBook<T> where T : class
    {
        private readonly Func<T> _create;
        private readonly Stack<T> _free = new Stack<T>();
        private readonly LinkedList<T> _inUse = new LinkedList<T>(); // oldest first
        private readonly Dictionary<T, LinkedListNode<T>> _nodes = new Dictionary<T, LinkedListNode<T>>();

        /// <param name="capacity">The most items the pool ever creates; values below 1 count as 1.</param>
        /// <param name="create">Makes a new item; must not return null.</param>
        public PoolBook(int capacity, Func<T> create)
        {
            Capacity = capacity > 0 ? capacity : 1;
            _create = create ?? throw new ArgumentNullException(nameof(create));
        }

        public int Capacity { get; }

        /// <summary>Items created so far (in use plus free); never above <see cref="Capacity"/>.</summary>
        public int Count { get; private set; }

        public int InUseCount => _inUse.Count;
        public int FreeCount => _free.Count;

        /// <summary>
        /// An item to use, now counted as the newest in use. <paramref name="recycled"/> is true when it was taken from
        /// the oldest use because the pool is full.
        /// </summary>
        public T Take(out bool recycled)
        {
            T item;
            recycled = false;
            if (_free.Count > 0)
            {
                item = _free.Pop();
            }
            else if (Count < Capacity)
            {
                item = _create() ?? throw new InvalidOperationException("The pool's create function returned null.");
                Count++;
            }
            else
            {
                LinkedListNode<T> oldest = _inUse.First;
                item = oldest.Value;
                _inUse.Remove(oldest);
                _nodes.Remove(item);
                recycled = true;
            }
            _nodes.Add(item, _inUse.AddLast(item));
            return item;
        }

        /// <summary>Puts an item in use back as free. False (and nothing changes) if it isn't in use.</summary>
        public bool Return(T item)
        {
            if (item == null || !_nodes.TryGetValue(item, out LinkedListNode<T> node))
                return false;
            _inUse.Remove(node);
            _nodes.Remove(item);
            _free.Push(item);
            return true;
        }

        /// <summary>Whether an item is currently in use.</summary>
        public bool IsInUse(T item) => item != null && _nodes.ContainsKey(item);

        /// <summary>Every item created, in use first (oldest first), then free; for cleanup.</summary>
        public IEnumerable<T> All()
        {
            foreach (T item in _inUse)
                yield return item;
            foreach (T item in _free)
                yield return item;
        }
    }
}
