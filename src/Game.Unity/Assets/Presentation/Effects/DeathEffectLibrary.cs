using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// Maps the effect ids in data/death_effects (burst_flesh_chunks, overlay_embers...) to particle prefabs. Create one
    /// with Assets > Create > ARPG > Death Effect Library and assign it to the scene's <see cref="CombatPresenter"/>.
    /// The data decides which effect a death plays; this only says what each effect looks like. It is checked against
    /// the data when first used (<see cref="DeathEffectLibraryCheck"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "ARPG/Death Effect Library", fileName = "DeathEffectLibrary")]
    public sealed class DeathEffectLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            [Tooltip("An effect id from data/death_effects/core.json, e.g. burst_flesh_chunks.")]
            public string effectId;

            [Tooltip("A particle prefab with a PooledEffect on its root.")]
            public PooledEffect prefab;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => entries;

        /// <summary>The entries as the check sees them (id, and whether a prefab is set).</summary>
        public List<DeathEffectLibraryCheck.EntryInfo> Describe()
        {
            var list = new List<DeathEffectLibraryCheck.EntryInfo>(entries.Count);
            foreach (Entry e in entries)
                list.Add(new DeathEffectLibraryCheck.EntryInfo(e.effectId, e.prefab != null));
            return list;
        }

        /// <summary>The prefab for an effect id: the first entry with that id and a prefab, or null.</summary>
        public PooledEffect Find(string effectId)
        {
            foreach (Entry e in entries)
            {
                if (e.prefab != null && string.Equals(e.effectId, effectId, StringComparison.Ordinal))
                    return e.prefab;
            }
            return null;
        }
    }
}
