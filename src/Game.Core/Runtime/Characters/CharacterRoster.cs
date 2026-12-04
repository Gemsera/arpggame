using System;
using System.Collections.Generic;

namespace Game.Core.Characters
{
    /// <summary>
    /// The server's player characters, by a key the caller chooses (the player entity in Unity), each with the
    /// <see cref="Character.Version"/> last reported. <see cref="CollectChanged"/> tells the caller which characters
    /// changed since it last asked, so derived values (movement speed today) are refreshed only when needed.
    /// A thin wrapper over <see cref="VersionedRoster{TKey, TItem}"/>.
    /// </summary>
    /// <remarks>Single-threaded, like <see cref="Character"/>.</remarks>
    public sealed class CharacterRoster<TKey> where TKey : IEquatable<TKey>
    {
        private readonly VersionedRoster<TKey, Character> _roster =
            new VersionedRoster<TKey, Character>(character => character.Version, "character");

        public int Count => _roster.Count;

        /// <summary>Adds a character. It counts as changed until the next <see cref="CollectChanged"/>.</summary>
        /// <exception cref="ArgumentException">The key is already in the roster.</exception>
        public void Add(TKey key, Character character) => _roster.Add(key, character);

        /// <summary>Removes a key's character; false if the key wasn't there.</summary>
        public bool Remove(TKey key) => _roster.Remove(key);

        public bool Contains(TKey key) => _roster.Contains(key);

        public bool TryGet(TKey key, out Character character) => _roster.TryGet(key, out character);

        /// <summary>
        /// Clears <paramref name="changed"/>, then fills it with every character added, or whose
        /// <see cref="Character.Version"/> changed, since the last call, and marks them reported.
        /// Reading the version can rebuild a character's stats.
        /// </summary>
        public void CollectChanged(List<KeyValuePair<TKey, Character>> changed) => _roster.CollectChanged(changed);
    }
}
