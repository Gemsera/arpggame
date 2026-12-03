using System;
using System.Collections.Generic;

namespace Game.Core.Stats
{
    /// <summary>
    /// One stat value granted by one source. For range stats, Value is the minimum
    /// and Max the maximum; for every other kind Max equals Value.
    /// </summary>
    public readonly struct StatEntry
    {
        public int StatIndex { get; }
        public float Value { get; }
        public float Max { get; }
        public StatSource Source { get; }

        public StatEntry(int statIndex, float value, StatSource source)
            : this(statIndex, value, value, source)
        {
        }

        public StatEntry(int statIndex, float min, float max, StatSource source)
        {
            StatIndex = statIndex;
            Value = min;
            Max = max;
            Source = source;
        }

        public override string ToString()
            => Value == Max ? $"#{StatIndex} {Value} ({Source})" : $"#{StatIndex} {Value}-{Max} ({Source})";
    }

    /// <summary>
    /// Raw stat entries for one character (or skill), grouped by stat index.
    /// Input to the compiler; changes only when gear, passives or buffs change.
    /// Holds entries as given: it doesn't combine values by kind. Missing stats read as 0.
    /// Local stats (<see cref="StatDefinition.IsLocal"/>) belong to items and are refused.
    /// Skill stats (<see cref="StatDefinition.IsSkillStat"/>) are refused too, unless the collection was made
    /// for one skill (<c>allowSkillStats: true</c>): a character's own collection never holds them, so a skill's
    /// stats can't leak into the character or into another skill.
    /// </summary>
    public sealed class StatCollection
    {
        private readonly List<StatEntry>[] _byStat;
        private readonly List<PerEntry>[] _perByStat;

        public StatRegistry Registry { get; }

        /// <summary>True if this collection belongs to one skill and may hold skill stats.</summary>
        public bool AllowsSkillStats { get; }

        /// <summary>Number of plain entries (range entries included) across all stats.</summary>
        public int EntryCount { get; private set; }

        /// <summary>Number of per entries across all stats.</summary>
        public int PerEntryCount { get; private set; }

        /// <param name="registry">The stat registry the entries refer to.</param>
        /// <param name="allowSkillStats">True only for a collection compiled for one skill.</param>
        public StatCollection(StatRegistry registry, bool allowSkillStats = false)
        {
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            AllowsSkillStats = allowSkillStats;
            _byStat = new List<StatEntry>[registry.Count];
            _perByStat = new List<PerEntry>[registry.Count];
        }

        /// <summary>Adds a value to any stat except a range stat (use <see cref="AddRange(int, float, float, StatSource)"/>).</summary>
        public void Add(int statIndex, float value, StatSource source)
        {
            CheckIndex(statIndex);
            CheckNotLocal(statIndex, nameof(statIndex));
            CheckSkillStatAllowed(statIndex, nameof(statIndex));
            CheckFinite(statIndex, value);
            if (Registry[statIndex].Kind == StatKind.Range)
                throw new ArgumentException($"Stat '{Registry[statIndex].Id}' is a range; use AddRange with a min and max.", nameof(statIndex));

            AddEntry(new StatEntry(statIndex, value, source));
        }

        public void Add(string statId, float value, StatSource source)
        {
            Add(Registry.GetIndex(statId), value, source);
        }

        /// <summary>Adds a min–max pair to a range stat. Requires min ≤ max.</summary>
        public void AddRange(int statIndex, float min, float max, StatSource source)
        {
            CheckIndex(statIndex);
            CheckNotLocal(statIndex, nameof(statIndex));
            CheckSkillStatAllowed(statIndex, nameof(statIndex));
            CheckFinite(statIndex, min);
            CheckFinite(statIndex, max);

            StatDefinition def = Registry[statIndex];
            if (def.Kind != StatKind.Range)
                throw new ArgumentException($"Stat '{def.Id}' isn't a range; use Add.", nameof(statIndex));
            if (min > max)
                throw new ArgumentException($"Stat '{def.Id}': min {min} is greater than max {max}.", nameof(min));

            AddEntry(new StatEntry(statIndex, min, max, source));
        }

        public void AddRange(string statId, float min, float max, StatSource source)
        {
            AddRange(Registry.GetIndex(statId), min, max, source);
        }

        /// <summary>
        /// Adds "+value to stat per perAmount of perStat". The per stat must be a flat
        /// stat in an earlier stage; the target can't be a flag or a range.
        /// </summary>
        public void AddPer(int statIndex, float value, int perStatIndex, float perAmount, StatSource source)
        {
            CheckIndex(statIndex);
            CheckIndex(perStatIndex);
            CheckNotLocal(statIndex, nameof(statIndex));
            CheckNotLocal(perStatIndex, nameof(perStatIndex));
            CheckSkillStatAllowed(statIndex, nameof(statIndex));
            CheckSkillStatAllowed(perStatIndex, nameof(perStatIndex));
            CheckFinite(statIndex, value);
            if (!(perAmount > 0f) || float.IsInfinity(perAmount))
                throw new ArgumentOutOfRangeException(nameof(perAmount), perAmount, "Per amount must be a positive finite number.");

            StatDefinition target = Registry[statIndex];
            StatDefinition per = Registry[perStatIndex];
            if (target.Kind == StatKind.Flag)
                throw new ArgumentException($"Stat '{target.Id}' is a flag; per modifiers need a numeric stat.", nameof(statIndex));
            if (target.Kind == StatKind.Range)
                throw new ArgumentException($"Stat '{target.Id}' is a range; per modifiers can't add to ranges yet.", nameof(statIndex));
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
        /// Sum of plain values for one stat (minimums for a range); 0 if it has none.
        /// Excludes per entries, which need final values from the compiler.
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

        /// <summary>Sum of maximums for one stat; equals <see cref="Sum"/> for non-range stats.</summary>
        public float SumMax(int statIndex)
        {
            CheckIndex(statIndex);
            List<StatEntry> list = _byStat[statIndex];
            if (list == null)
                return 0f;

            float sum = 0f;
            foreach (StatEntry e in list)
                sum += e.Max;
            return sum;
        }

        /// <summary>True if the stat has any plain entry. Used for flags.</summary>
        public bool Has(int statIndex)
        {
            CheckIndex(statIndex);
            List<StatEntry> list = _byStat[statIndex];
            return list != null && list.Count > 0;
        }

        /// <summary>True if any plain or per entry was added under this source.</summary>
        public bool ContainsSource(StatSource source)
        {
            foreach (List<StatEntry> list in _byStat)
            {
                if (list != null && list.Exists(e => e.Source == source))
                    return true;
            }
            foreach (List<PerEntry> list in _perByStat)
            {
                if (list != null && list.Exists(e => e.Source == source))
                    return true;
            }
            return false;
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

        private void AddEntry(StatEntry entry)
        {
            List<StatEntry> list = _byStat[entry.StatIndex] ??= new List<StatEntry>();
            list.Add(entry);
            EntryCount++;
        }

        private void CheckIndex(int statIndex)
        {
            if ((uint)statIndex >= (uint)_byStat.Length)
                throw new ArgumentOutOfRangeException(nameof(statIndex), statIndex, "Not a stat index in this registry.");
        }

        private void CheckNotLocal(int statIndex, string paramName)
        {
            if (Registry[statIndex].IsLocal)
                throw new ArgumentException(
                    $"Stat '{Registry[statIndex].Id}' is local; it stays on its item and can't be added to a stat collection.",
                    paramName);
        }

        private void CheckSkillStatAllowed(int statIndex, string paramName)
        {
            if (!AllowsSkillStats && Registry[statIndex].IsSkillStat)
                throw new ArgumentException(
                    $"Stat '{Registry[statIndex].Id}' is a skill stat; only a skill's own collection can hold it.",
                    paramName);
        }

        private void CheckFinite(int statIndex, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentException($"Stat '{Registry[statIndex].Id}' value must be finite, got {value}.", nameof(value));
        }
    }
}