using System;
using System.Collections.Generic;

namespace Game.Core.Stats
{
    /// <summary>
    /// All tags, with integer indices in ordinal id order. Built by <see cref="TagDataLoader"/>.
    /// Indices are runtime-only: persist and send tag ids, never indices.
    /// </summary>
    public sealed class TagRegistry
    {
        private readonly string[] _ids;
        private readonly Dictionary<string, int> _indexById;

        internal TagRegistry(string[] sortedIds)
        {
            if (sortedIds.Length > TagSet.Capacity)
                throw new ArgumentException($"At most {TagSet.Capacity} tags are supported.", nameof(sortedIds));

            _ids = sortedIds;
            _indexById = new Dictionary<string, int>(sortedIds.Length, StringComparer.Ordinal);
            for (int i = 0; i < sortedIds.Length; i++)
                _indexById.Add(sortedIds[i], i);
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
                throw new KeyNotFoundException($"Unknown tag '{id}'.");
            return index;
        }

        /// <summary>Builds a set from tag ids. Throws on an unknown id.</summary>
        public TagSet ToSet(IEnumerable<string> ids)
        {
            if (ids == null)
                throw new ArgumentNullException(nameof(ids));

            TagSet set = TagSet.Empty;
            foreach (string id in ids)
                set = set.With(GetIndex(id));
            return set;
        }

        public TagSet ToSet(params string[] ids) => ToSet((IEnumerable<string>)ids);

        /// <summary>Tag names in index order, e.g. "projectile, spell". For logs and errors.</summary>
        public string Describe(TagSet set)
        {
            var names = new List<string>();
            for (int i = 0; i < _ids.Length; i++)
            {
                if (set.Contains(i))
                    names.Add(_ids[i]);
            }
            return string.Join(", ", names);
        }
    }
}