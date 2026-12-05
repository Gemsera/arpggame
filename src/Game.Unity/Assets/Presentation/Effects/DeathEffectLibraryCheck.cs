using System;
using System.Collections.Generic;

namespace Game.Presentation
{
    /// <summary>
    /// Checks a <see cref="DeathEffectLibrary"/> against the effect ids the death effect table can resolve to
    /// (Game.Core's DeathEffectTable.ResolvableEffectIds) and reports every problem at once. Plain code, so it can be
    /// tested without assets.
    /// </summary>
    public static class DeathEffectLibraryCheck
    {
        /// <summary>One library entry as the check sees it.</summary>
        public readonly struct EntryInfo
        {
            public string Id { get; }
            public bool HasPrefab { get; }

            public EntryInfo(string id, bool hasPrefab)
            {
                Id = id;
                HasPrefab = hasPrefab;
            }
        }

        /// <summary>
        /// Every problem, in a stable order: an entry with no id, an entry with no prefab, an id listed twice, an id the
        /// data never plays, and (last) an effect the data can play that has no prefab. Empty when the library is right.
        /// </summary>
        /// <param name="dataIds">The effect ids the data can play.</param>
        /// <param name="entries">The library's entries, in order.</param>
        /// <param name="missing">Effect ids the data can play that have no prefab; deaths skip those effects.</param>
        public static List<string> Check(IReadOnlyList<string> dataIds, IReadOnlyList<EntryInfo> entries,
                                         out List<string> missing)
        {
            if (dataIds == null)
                throw new ArgumentNullException(nameof(dataIds));
            if (entries == null)
                throw new ArgumentNullException(nameof(entries));

            var problems = new List<string>();
            var known = new HashSet<string>(dataIds, StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var withPrefab = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < entries.Count; i++)
            {
                EntryInfo e = entries[i];
                string at = $"Entry {i}";
                if (string.IsNullOrEmpty(e.Id))
                {
                    problems.Add($"{at} has no effect id.");
                    continue;
                }
                at += $" ('{e.Id}')";
                if (!e.HasPrefab)
                    problems.Add($"{at} has no prefab.");
                if (!seen.Add(e.Id))
                    problems.Add($"{at}: the effect id is listed more than once; the first entry with a prefab is used.");
                if (!known.Contains(e.Id))
                    problems.Add($"{at}: no death in the data plays this effect id (data/death_effects).");
                if (e.HasPrefab)
                    withPrefab.Add(e.Id);
            }

            missing = new List<string>();
            foreach (string id in dataIds)
            {
                if (!withPrefab.Contains(id) && !missing.Contains(id))
                {
                    missing.Add(id);
                    problems.Add($"Effect '{id}' has no prefab in the library; deaths that play it skip it.");
                }
            }
            return problems;
        }
    }
}
