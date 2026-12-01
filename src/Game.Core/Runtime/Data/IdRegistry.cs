using System;
using System.Collections.Generic;

namespace Game.Core.Data
{
    /// <summary>
    /// A plain list of ids with integer indices in ordinal id order (e.g. item classes).
    /// Indices are runtime-only: persist and send ids, never indices.
    /// </summary>
    public sealed class IdRegistry
    {
        private readonly string[] _ids;
        private readonly Dictionary<string, int> _indexById;

        /// <summary>Singular name used in messages, e.g. "item class".</summary>
        public string Noun { get; }

        public IdRegistry(string noun, IReadOnlyList<string> sortedIds)
        {
            Noun = noun ?? throw new ArgumentNullException(nameof(noun));
            if (sortedIds == null)
                throw new ArgumentNullException(nameof(sortedIds));

            _ids = new string[sortedIds.Count];
            _indexById = new Dictionary<string, int>(sortedIds.Count, StringComparer.Ordinal);
            for (int i = 0; i < sortedIds.Count; i++)
            {
                if (i > 0 && string.CompareOrdinal(sortedIds[i - 1], sortedIds[i]) >= 0)
                    throw new ArgumentException("Ids must be unique and sorted ordinally.", nameof(sortedIds));
                _ids[i] = sortedIds[i];
                _indexById.Add(sortedIds[i], i);
            }
        }

        public int Count => _ids.Length;

        public IReadOnlyList<string> All => _ids;

        public string this[int index] => _ids[index];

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
                throw new KeyNotFoundException($"Unknown {Noun} '{id}'.");
            return index;
        }
    }
}