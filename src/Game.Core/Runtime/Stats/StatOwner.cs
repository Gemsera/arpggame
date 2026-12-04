using System;
using System.Collections.Generic;

namespace Game.Core.Stats
{
    /// <summary>
    /// Owns one thing's stats: the entry collection, the extra stat sources, the lazy rebuild, the compiled stats and
    /// a <see cref="Version"/> that goes up on every change. Character and Monster each own one and add their own
    /// rules on top (equipment and requirements; level and rarity). What goes into a rebuild comes from an
    /// <see cref="IStatContent"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A rebuild is: clear, <see cref="IStatContent.FillOwn"/>, the extra sources in the order they were first set,
    /// <see cref="IStatContent.FillDependent"/>, compile. Changes only mark the owner dirty
    /// (<see cref="MarkChanged"/>); the next read of <see cref="Stats"/> rebuilds once.
    /// </para>
    /// <para>
    /// The entry collection never holds skill stats. It's internal: Character and Monster hand it to the skill
    /// compiler, which only reads it.
    /// </para>
    /// <para>Single-threaded, like its owners: a read can rebuild.</para>
    /// </remarks>
    public sealed class StatOwner
    {
        private readonly IStatContent _content;
        private readonly StatCollection _entries;
        private readonly CompiledStats _compiled;
        private readonly List<KeyValuePair<StatSource, StatGrant[]>> _sources = new List<KeyValuePair<StatSource, StatGrant[]>>();
        private bool _dirty = true;
        private int _version;

        public StatOwner(StatRegistry registry, IStatContent content)
        {
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _content = content ?? throw new ArgumentNullException(nameof(content));
            Compiler = new StatCompiler(registry);
            _entries = new StatCollection(registry);
            _compiled = new CompiledStats(registry);
        }

        public StatRegistry Registry { get; }

        /// <summary>The compiler rebuilds use; owners may use it for their own checks (requirements).</summary>
        internal StatCompiler Compiler { get; }

        /// <summary>Compiled stats, rounded down per stat. Rebuilds first if needed.</summary>
        public CompiledStats Stats
        {
            get
            {
                EnsureBuilt();
                return _compiled;
            }
        }

        /// <summary>
        /// Goes up by one on every change, a polled one (<see cref="IStatContent.PollChanges"/>) included, and on
        /// <see cref="BumpVersion"/>. A view or cache compares it to know when to refresh.
        /// </summary>
        public int Version
        {
            get
            {
                Poll();
                return _version;
            }
        }

        /// <summary>How many times the stats have been rebuilt. For tests and profiling only.</summary>
        public int RebuildCount { get; private set; }

        /// <summary>How many extra sources are set.</summary>
        public int SourceCount => _sources.Count;

        /// <summary>Something that goes into the stats changed: marks the owner dirty and bumps <see cref="Version"/>.</summary>
        public void MarkChanged()
        {
            _dirty = true;
            _version++;
        }

        /// <summary>
        /// Something that doesn't go into the stats changed (a skill was given): bumps <see cref="Version"/> without a
        /// rebuild, so caches keyed on it refresh.
        /// </summary>
        public void BumpVersion() => _version++;

        /// <summary>
        /// Sets the grants of one extra source, replacing any it had; a new source goes after the existing ones.
        /// The grants are copied and checked now (unknown or skill stats throw) rather than in a later rebuild.
        /// Doesn't check source kinds: owners reserve their own.
        /// </summary>
        public void SetSource(StatSource source, IReadOnlyList<StatGrant> grants)
        {
            if (grants == null)
                throw new ArgumentNullException(nameof(grants));

            var copy = new StatGrant[grants.Count];
            var check = new StatCollection(Registry);
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = grants[i];
                copy[i].ApplyTo(check, source); // throws now rather than in a later rebuild
            }

            int index = IndexOfSource(source);
            var entry = new KeyValuePair<StatSource, StatGrant[]>(source, copy);
            if (index >= 0)
                _sources[index] = entry;
            else
                _sources.Add(entry);
            MarkChanged();
        }

        /// <summary>Removes an extra source. False (and no change) if it isn't set.</summary>
        public bool RemoveSource(StatSource source)
        {
            int index = IndexOfSource(source);
            if (index < 0)
                return false;
            _sources.RemoveAt(index);
            MarkChanged();
            return true;
        }

        public bool HasSource(StatSource source) => IndexOfSource(source) >= 0;

        /// <summary>Polls for changes and rebuilds if dirty.</summary>
        internal void EnsureBuilt()
        {
            Poll();
            if (!_dirty)
                return;
            RebuildCount++;

            FillWithoutDependents(_entries);
            _content.FillDependent(_entries, Compiler);
            Compiler.CompileInto(_entries, _compiled);
            _dirty = false;
        }

        /// <summary>The rebuilt entries, for the skill compiler: read them, never change them. Rebuilds first if needed.</summary>
        internal StatCollection Entries
        {
            get
            {
                EnsureBuilt();
                return _entries;
            }
        }

        /// <summary>
        /// Clears <paramref name="target"/> and adds what a rebuild adds before <see cref="IStatContent.FillDependent"/>:
        /// the owner's own grants and the extra sources. For checks on a "what if" collection (would this item's
        /// requirements be met?). Doesn't touch the owner's own state.
        /// </summary>
        internal void FillWithoutDependents(StatCollection target)
        {
            if (target == null)
                throw new ArgumentNullException(nameof(target));
            if (!ReferenceEquals(target.Registry, Registry))
                throw new ArgumentException("The collection must use this owner's stat registry.", nameof(target));

            target.Clear();
            _content.FillOwn(target);
            foreach (KeyValuePair<StatSource, StatGrant[]> entry in _sources)
            {
                foreach (StatGrant grant in entry.Value)
                    grant.ApplyTo(target, entry.Key);
            }
        }

        private void Poll()
        {
            if (_content.PollChanges())
                MarkChanged();
        }

        private int IndexOfSource(StatSource source) => _sources.FindIndex(e => e.Key == source);
    }
}
