using System;
using System.Collections.Generic;

namespace Game.Core.Stats
{
    /// <summary>One stat value granted by one source.</summary>
    public readonly struct StatEntry
    {
        public int StatIndex { get; }
        public float Value { get; }
        public StatSource Source { get; }

        public StatEntry(int statIndex, float value, StatSource source)
        {
            StatIndex = statIndex;
            Value = value;
            Source = source;
        }

        public override string ToString() => $"#{StatIndex} {Value} ({Source})";
    }

    /// <summary>
    /// Raw stat entries for one character (or skill), grouped by stat index.
    /// Input to the compiler; changes only when gear, passives or buffs change.
    /// Holds entries as given: it doesn't combine values by kind. Missing stats read as 0.
    /// </summary>
    public sealed class StatCollection
    {
        private readonly List<StatEntry>[] _byStat;

        public StatRegistry Registry { get; }

        /// <summary>Total number of entries across all stats.</summary>
        public int EntryCount { get; private set; }

        public StatCollection(StatRegistry registry)
        {
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _byStat = new List<StatEntry>[registry.Count];
        }

        public void Add(int statIndex, float value, StatSource source)
        {
            CheckIndex(statIndex);
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentException($"Stat '{Registry[statIndex].Id}' value must be finite, got {value}.", nameof(value));

            List<StatEntry> list = _byStat[statIndex] ??= new List<StatEntry>();
            list.Add(new StatEntry(statIndex, value, source));
            EntryCount++;
        }

        public void Add(string statId, float value, StatSource source)
        {
            Add(Registry.GetIndex(statId), value, source);
        }

        /// <summary>Entries for one stat, in the order they were added.</summary>
        public IReadOnlyList<StatEntry> EntriesFor(int statIndex)
        {
            CheckIndex(statIndex);
            return (IReadOnlyList<StatEntry>)_byStat[statIndex] ?? Array.Empty<StatEntry>();
        }

        /// <summary>Sum of all values for one stat; 0 if it has none.</summary>
        public float Sum(int statIndex)
        {
            CheckIndex(statIndex);
            List<StatEntry> list = _byStat[statIndex];
            if (list == null)
                return 0f;

            float sum = 0f;
            foreach (StatEntry e in list)
                sum += e.Value;
            return sum;
        }

        /// <summary>True if the stat has any entry. Used for flags.</summary>
        public bool Has(int statIndex)
        {
            CheckIndex(statIndex);
            List<StatEntry> list = _byStat[statIndex];
            return list != null && list.Count > 0;
        }

        /// <summary>Removes every entry from one source. Returns how many were removed.</summary>
        public int RemoveSource(StatSource source)
        {
            int removed = 0;
            foreach (List<StatEntry> list in _byStat)
            {
                if (list != null)
                    removed += list.RemoveAll(e => e.Source == source);
            }
            EntryCount -= removed;
            return removed;
        }

        public void Clear()
        {
            foreach (List<StatEntry> list in _byStat)
                list?.Clear();
            EntryCount = 0;
        }

        private void CheckIndex(int statIndex)
        {
            if ((uint)statIndex >= (uint)_byStat.Length)
                throw new ArgumentOutOfRangeException(nameof(statIndex), statIndex, "Not a stat index in this registry.");
        }
    }
}