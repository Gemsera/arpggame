using System;
using System.Collections.Generic;
using Game.Core.Stats;

namespace Game.Core.Characters
{
    /// <summary>
    /// One character class (ranger, warrior, witch) as defined in data. Later it also names the
    /// class's start node on the passive tree.
    /// </summary>
    public sealed class CharacterClassDefinition
    {
        private readonly StatGrant[] _grants;

        public int Index { get; }
        public string Id { get; }

        /// <summary>
        /// Grants this class adds on top of the shared character base (later: different starting
        /// attributes). Empty if the class sets none.
        /// </summary>
        public IReadOnlyList<StatGrant> Grants => _grants;

        internal CharacterClassDefinition(int index, string id, StatGrant[] grants)
        {
            Index = index;
            Id = id;
            _grants = grants ?? Array.Empty<StatGrant>();
        }

        public override string ToString() => Id;
    }

    /// <summary>
    /// Immutable table of character classes in ordinal id order.
    /// Indices are runtime-only: persist and send class ids, never indices.
    /// </summary>
    public sealed class CharacterClassRegistry
    {
        private readonly CharacterClassDefinition[] _classes;
        private readonly Dictionary<string, int> _indexById;

        internal CharacterClassRegistry(CharacterClassDefinition[] classes)
        {
            _classes = classes;
            _indexById = new Dictionary<string, int>(classes.Length, StringComparer.Ordinal);
            for (int i = 0; i < classes.Length; i++)
                _indexById.Add(classes[i].Id, i);
        }

        public int Count => _classes.Length;

        public IReadOnlyList<CharacterClassDefinition> All => _classes;

        public CharacterClassDefinition this[int index] => _classes[index];

        public bool TryGetIndex(string id, out int index)
        {
            if (id == null)
            {
                index = -1;
                return false;
            }
            return _indexById.TryGetValue(id, out index);
        }

        public int GetIndex(string id)
        {
            if (!TryGetIndex(id, out int index))
                throw new KeyNotFoundException($"Unknown character class '{id}'.");
            return index;
        }
    }
}
