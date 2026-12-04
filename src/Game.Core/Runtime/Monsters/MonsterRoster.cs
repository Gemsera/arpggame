using System;
using System.Collections.Generic;
using Game.Core.Characters;

namespace Game.Core.Monsters
{
    /// <summary>
    /// The server's live monsters, by a key the caller chooses (the monster entity in Unity), each with the
    /// <see cref="Monster.Version"/> last reported, so derived values (movement speed, AI numbers) are refreshed only
    /// when a monster changes. A thin wrapper over <see cref="VersionedRoster{TKey, TItem}"/>.
    /// </summary>
    /// <remarks>Single-threaded, like <see cref="Monster"/>.</remarks>
    public sealed class MonsterRoster<TKey> where TKey : IEquatable<TKey>
    {
        private readonly VersionedRoster<TKey, Monster> _roster =
            new VersionedRoster<TKey, Monster>(monster => monster.Version, "monster");

        public int Count => _roster.Count;

        /// <summary>Adds a monster. It counts as changed until the next <see cref="CollectChanged"/>.</summary>
        /// <exception cref="ArgumentException">The key is already in the roster.</exception>
        public void Add(TKey key, Monster monster) => _roster.Add(key, monster);

        /// <summary>Removes a key's monster; false if the key wasn't there.</summary>
        public bool Remove(TKey key) => _roster.Remove(key);

        public bool Contains(TKey key) => _roster.Contains(key);

        public bool TryGet(TKey key, out Monster monster) => _roster.TryGet(key, out monster);

        /// <summary>
        /// Clears <paramref name="changed"/>, then fills it with every monster added, or whose
        /// <see cref="Monster.Version"/> changed, since the last call, and marks them reported.
        /// </summary>
        public void CollectChanged(List<KeyValuePair<TKey, Monster>> changed) => _roster.CollectChanged(changed);
    }
}
