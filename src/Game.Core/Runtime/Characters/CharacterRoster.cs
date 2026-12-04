using System;
using System.Collections.Generic;

namespace Game.Core.Characters
{
    /// <summary>
    /// The server's player characters, by a key the caller chooses (the player entity in Unity), each with the
    /// <see cref="Character.Version"/> last reported. <see cref="CollectChanged"/> tells the caller which characters
    /// changed since it last asked, so derived values (movement speed today) are refreshed only when needed.
    /// </summary>
    /// <remarks>Single-threaded, like <see cref="Character"/>.</remarks>
    public sealed class CharacterRoster<TKey> where TKey : IEquatable<TKey>
    {
        private sealed class Entry
        {
            public Character Character;
            public int ReportedVersion;
            public bool Reported;
        }

        private readonly Dictionary<TKey, Entry> _entries = new Dictionary<TKey, Entry>();

        public int Count => _entries.Count;

        /// <summary>Adds a character. It counts as changed until the next <see cref="CollectChanged"/>.</summary>
        /// <exception cref="ArgumentException">The key is already in the roster.</exception>
        public void Add(TKey key, Character character)
        {
            if (character == null)
                throw new ArgumentNullException(nameof(character));
            if (_entries.ContainsKey(key))
                throw new ArgumentException($"The roster already has a character for '{key}'.", nameof(key));

            _entries.Add(key, new Entry { Character = character });
        }

        /// <summary>Removes a key's character; false if the key wasn't there.</summary>
        public bool Remove(TKey key) => _entries.Remove(key);

        public bool Contains(TKey key) => _entries.ContainsKey(key);

        public bool TryGet(TKey key, out Character character)
        {
            if (_entries.TryGetValue(key, out Entry entry))
            {
                character = entry.Character;
                return true;
            }
            character = null;
            return false;
        }

        /// <summary>
        /// Clears <paramref name="changed"/>, then fills it with every character added, or whose
        /// <see cref="Character.Version"/> changed, since the last call, and marks them reported.
        /// Reading the version can rebuild a character's stats.
        /// </summary>
        public void CollectChanged(List<KeyValuePair<TKey, Character>> changed)
        {
            if (changed == null)
                throw new ArgumentNullException(nameof(changed));

            changed.Clear();
            foreach (KeyValuePair<TKey, Entry> pair in _entries)
            {
                Entry entry = pair.Value;
                int version = entry.Character.Version;
                if (entry.Reported && entry.ReportedVersion == version)
                    continue;

                entry.Reported = true;
                entry.ReportedVersion = version;
                changed.Add(new KeyValuePair<TKey, Character>(pair.Key, entry.Character));
            }
        }
    }
}
