using System;
using System.Collections.Generic;

namespace Game.Core.Characters
{
    /// <summary>
    /// Items by a key the caller chooses (an entity in Unity), each with the version last reported.
    /// <see cref="CollectChanged"/> tells the caller which items were added or changed since it last asked, so derived
    /// values (movement speed, AI numbers) are refreshed only when needed. The version comes from a function given at
    /// construction (<see cref="Character.Version"/>, <see cref="Game.Core.Monsters.Monster.Version"/>).
    /// <see cref="CharacterRoster{TKey}"/> and <see cref="Game.Core.Monsters.MonsterRoster{TKey}"/> wrap it.
    /// </summary>
    /// <remarks>Single-threaded: reading a version can rebuild an item's stats.</remarks>
    public sealed class VersionedRoster<TKey, TItem> where TKey : IEquatable<TKey> where TItem : class
    {
        private sealed class Entry
        {
            public TItem Item;
            public int ReportedVersion;
            public bool Reported;
        }

        private readonly Dictionary<TKey, Entry> _entries = new Dictionary<TKey, Entry>();
        private readonly Func<TItem, int> _version;
        private readonly string _itemName;

        /// <param name="version">Reads an item's current version.</param>
        /// <param name="itemName">What the items are, for error messages ("character", "monster").</param>
        public VersionedRoster(Func<TItem, int> version, string itemName = "item")
        {
            _version = version ?? throw new ArgumentNullException(nameof(version));
            _itemName = string.IsNullOrEmpty(itemName) ? "item" : itemName;
        }

        public int Count => _entries.Count;

        /// <summary>Adds an item. It counts as changed until the next <see cref="CollectChanged"/>.</summary>
        /// <exception cref="ArgumentException">The key is already in the roster.</exception>
        public void Add(TKey key, TItem item)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (_entries.ContainsKey(key))
                throw new ArgumentException($"The roster already has a {_itemName} for '{key}'.", nameof(key));

            _entries.Add(key, new Entry { Item = item });
        }

        /// <summary>Removes a key's item; false if the key wasn't there.</summary>
        public bool Remove(TKey key) => _entries.Remove(key);

        public bool Contains(TKey key) => _entries.ContainsKey(key);

        public bool TryGet(TKey key, out TItem item)
        {
            if (_entries.TryGetValue(key, out Entry entry))
            {
                item = entry.Item;
                return true;
            }
            item = null;
            return false;
        }

        /// <summary>
        /// Clears <paramref name="changed"/>, then fills it with every item added, or whose version changed, since the
        /// last call, and marks them reported.
        /// </summary>
        public void CollectChanged(List<KeyValuePair<TKey, TItem>> changed)
        {
            if (changed == null)
                throw new ArgumentNullException(nameof(changed));

            changed.Clear();
            foreach (KeyValuePair<TKey, Entry> pair in _entries)
            {
                Entry entry = pair.Value;
                int version = _version(entry.Item);
                if (entry.Reported && entry.ReportedVersion == version)
                    continue;

                entry.Reported = true;
                entry.ReportedVersion = version;
                changed.Add(new KeyValuePair<TKey, TItem>(pair.Key, entry.Item));
            }
        }
    }
}
