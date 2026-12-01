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
        private readonly List<PerEntry>[] _perByStat;

        public StatRegistry Registry { get; }

        /// <summary>Number of plain entries across all stats.</summary>
        public int EntryCount { get; private set; }

        /// <summary>Number of per entries across all stats.</summary>
        public int PerEntryCount { get; private set; }

        public StatCollection(StatRegistry registry)
        {
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _byStat = new List<StatEntry>[registry.Count];
            _perByStat = new List<PerEntry>[registry.Count];
        }

        public void Add(int statIndex, float value, StatSource source)
        {
            CheckIndex(statIndex);
            CheckFinite(statIndex, value);

            List<StatEntry> list = _byStat[statIndex] ??= new List<StatEntry>();
            list.Add(new StatEntry(statIndex, value, source));
            EntryCount++;
        }

        public void Add(string statId, float value, StatSource source)
        {
            Add(Registry.GetIndex(statId), value, source);
        }

        /// <summary>
        /// Adds "+value to stat per perAmount of perStat". The per stat must be a flat
        /// stat in an earlier stage; the target can't be a flag.
        /// </summary>
        public void AddPer(int statIndex, float value, int perStatIndex, float perAmount, StatSource source)
        {
            CheckIndex(statIndex);
            CheckIndex(perStatIndex);
            CheckFinite(statIndex, value);
            if (!(perAmount > 0f) || float.IsInfinity(perAmount))
                throw new ArgumentOutOfRangeException(nameof(perAmount), perAmount, "Per amount must be a positive finite number.");

            StatDefinition target = Registry[statIndex];
            StatDefinition per = Registry[perStatIndex];
            if (target.Kind == StatKind.Flag)
                throw new ArgumentException($"Stat '{target.Id}' is a flag; per modifiers need a numeric stat.", nameof(statIndex));
            if (per.Kind != StatKind.Flat)
                throw new ArgumentException($"Per stat '{per.Id}' must be a flat stat.", nameof(perStatIndex));
            if (per.Stage >= target.Stage)
                throw new ArgumentException(
                    $"Per stat '{per.Id}' ({per.Stage}) must be in a stage before '{target.Id}' ({target.Stage}).",
                    nameof(perStatIndex));

            List<PerEntry> list = _perByStat[statIndex] ??= new List<PerEntry>();
            list.Add(new PerEntry(statIndex, value, perStatIndex, perAmount, source));
            PerEntryCount++;
        }

        public void AddPer(string statId, float value, string perStatId, float perAmount, StatSource source)
        {
            AddPer(Registry.GetIndex(statId), value, Registry.GetIndex(perStatId), perAmount, source);
        }

        /// <summary>Plain entries for one stat, in the order they were added.</summary>
        public IReadOnlyList<StatEntry> EntriesFor(int statIndex)
        {
            CheckIndex(statIndex);
            return (IReadOnlyList<StatEntry>)_byStat[statIndex] ?? Array.Empty<StatEntry>();
        }

        /// <summary>Per entries that add to one stat, in the order they were added.</summary>
        public IReadOnlyList<PerEntry> PerEntriesFor(int statIndex)
        {
            CheckIndex(statIndex);
            return (IReadOnlyList<PerEntry>)_perByStat[statIndex] ?? Array.Empty<PerEntry>();
        }

        /// <summary>
        /// Sum of plain values for one stat; 0 if it has none. Excludes per entries,
        /// which need final values from the compiler.
        /// </summary>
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

        /// <summary>True if the stat has any plain entry. Used for flags.</summary>
        public bool Has(int statIndex)
        {
            CheckIndex(statIndex);
            List<StatEntry> list = _byStat[statIndex];
            return list != null && list.Count > 0;
        }

        /// <summary>
        /// Removes every plain and per entry from one source. Returns how many were removed.
        /// </summary>
        public int RemoveSource(StatSource source)
        {
            int removed = 0;
            foreach (List<StatEntry> list in _byStat)
            {
                if (list != null)
                    removed += list.RemoveAll(e => e.Source == source);
            }
            EntryCount -= removed;

            int removedPer = 0;
            foreach (List<PerEntry> list in _perByStat)
            {
                if (list != null)
                    removedPer += list.RemoveAll(e => e.Source == source);
            }
            PerEntryCount -= removedPer;

            return removed + removedPer;
        }

        public void Clear()
        {
            foreach (List<StatEntry> list in _byStat)
                list?.Clear();
            foreach (List<PerEntry> list in _perByStat)
                list?.Clear();
            EntryCount = 0;
            PerEntryCount = 0;
        }

        private void CheckIndex(int statIndex)
        {
            if ((uint)statIndex >= (uint)_byStat.Length)
                throw new ArgumentOutOfRangeException(nameof(statIndex), statIndex, "Not a stat index in this registry.");
        }

        private void CheckFinite(int statIndex, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentException($"Stat '{Registry[statIndex].Id}' value must be finite, got {value}.", nameof(value));
        }
    }
}