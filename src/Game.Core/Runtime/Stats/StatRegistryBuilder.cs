using System;
using System.Collections.Generic;
using Game.Core.Data;

namespace Game.Core.Stats
{
    /// <summary>
    /// A stat exactly as read from a data file, before linking.
    /// Kind, stage, targets and tags stay strings so the builder can report bad values.
    /// </summary>
    public sealed class StatRecord
    {
        public string Id { get; }
        public string Kind { get; }
        public string Stage { get; }
        /// <summary>Target stat IDs; never null, empty if none.</summary>
        public IReadOnlyList<string> Targets { get; }
        /// <summary>First target ID, or null. Use <see cref="Targets"/> for all of them.</summary>
        public string Target => Targets.Count > 0 ? Targets[0] : null;
        /// <summary>Required tag IDs; never null, empty if none.</summary>
        public IReadOnlyList<string> Requires { get; }
        /// <summary>True for a stat that stays on its item and never enters a character's stats.</summary>
        public bool IsLocal { get; }
        /// <summary>Character stat a local flat or range stat becomes, or null.</summary>
        public string GlobalTarget { get; }
        /// <summary>Decimals a flat or range stat's final value keeps (rounded down), or null (0).</summary>
        public int? Decimals { get; }
        /// <summary>True for a stat only skill data may grant (damage_effectiveness, base_cast_time...).</summary>
        public bool IsSkillStat { get; }
        /// <summary>Decimals shown when the value is displayed, or null (the stat's decimals).</summary>
        public int? DisplayDecimals { get; }
        /// <summary>Text documenting the stat for people, or null. The game ignores it.</summary>
        public string Description { get; }
        /// <summary>Where the record came from (file path), for error messages.</summary>
        public string Source { get; }

        public StatRecord(string id, string kind, string stage, string target, string source)
            : this(id, kind, stage, ToList(target), null, source)
        {
        }

        public StatRecord(string id, string kind, string stage, string target, IReadOnlyList<string> requires, string source)
            : this(id, kind, stage, ToList(target), requires, source)
        {
        }

        private StatRecord(string id, string kind, string stage, IReadOnlyList<string> targets,
                           IReadOnlyList<string> requires, string source,
                           bool isLocal = false, string globalTarget = null, int? decimals = null, bool isSkillStat = false,
                           int? displayDecimals = null, string description = null)
        {
            Id = id;
            Kind = kind;
            Stage = stage;
            Targets = targets ?? Array.Empty<string>();
            Requires = requires ?? Array.Empty<string>();
            Source = source;
            IsLocal = isLocal;
            GlobalTarget = globalTarget;
            Decimals = decimals;
            IsSkillStat = isSkillStat;
            DisplayDecimals = displayDecimals;
            Description = description;
        }

        /// <summary>
        /// A record with any number of targets (e.g. increased elemental damage), optionally
        /// local, with a global target, with decimals and display decimals, a skill stat, or with a description.
        /// </summary>
        public static StatRecord WithTargets(string id, string kind, string stage, IReadOnlyList<string> targets,
                                             IReadOnlyList<string> requires, string source,
                                             bool isLocal = false, string globalTarget = null, int? decimals = null,
                                             bool isSkillStat = false, int? displayDecimals = null, string description = null)
            => new StatRecord(id, kind, stage, targets, requires, source, isLocal, globalTarget, decimals, isSkillStat,
                              displayDecimals, description);

        private static IReadOnlyList<string> ToList(string target)
            => string.IsNullOrEmpty(target) ? null : new[] { target };
    }

    /// <summary>
    /// Two-pass stat loading. Pass 1: <see cref="Add"/> collects records from any
    /// number of files. Pass 2: <see cref="Build"/> assigns indices, links targets
    /// and tags, and validates, throwing one <see cref="DataLoadException"/> with all errors.
    /// </summary>
    /// <remarks>
    /// Local stats (item values such as local_armour) follow extra rules so an item's values
    /// can be compiled from the item alone: kind flat, range or increased; no requires;
    /// increased stats target only stats on their own side (local or global); and only
    /// flat or range local stats may name a global target, a global stat of the same kind
    /// that keeps at least as many decimals.
    /// Any flat or range stat, local or global, may set decimals (0 to <see cref="StatFormula.MaxDecimals"/>),
    /// and display decimals (0 to its decimals; default: its decimals).
    /// Skill stats (only skill data may grant them) can't be local, and no local stat may name one as its
    /// global target.
    /// </remarks>
    public sealed class StatRegistryBuilder
    {
        private readonly List<StatRecord> _records = new List<StatRecord>();
        private readonly TagRegistry _tags;

        /// <summary>A builder with no tags: any stat with "requires" fails to build.</summary>
        public StatRegistryBuilder()
            : this(new TagRegistry(Array.Empty<string>()))
        {
        }

        public StatRegistryBuilder(TagRegistry tags)
        {
            _tags = tags ?? throw new ArgumentNullException(nameof(tags));
        }

        public void Add(StatRecord record)
        {
            _records.Add(record ?? throw new ArgumentNullException(nameof(record)));
        }

        public StatRegistry Build()
        {
            var errors = new List<string>();

            // Valid, unique IDs only. Sorted by ordinal ID so indices don't
            // depend on file or record order (server and client agree).
            var byId = new Dictionary<string, StatRecord>(StringComparer.Ordinal);
            foreach (StatRecord r in _records)
            {
                if (!DataIds.IsValid(r.Id))
                    errors.Add($"{r.Source}: invalid stat id '{r.Id}' (use lowercase letters, digits and '_').");
                else if (byId.TryGetValue(r.Id, out StatRecord first))
                    errors.Add($"{r.Source}: duplicate stat '{r.Id}' (first defined in {first.Source}).");
                else
                    byId.Add(r.Id, r);
            }

            var ordered = new List<StatRecord>(byId.Values);
            ordered.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            var indexById = new Dictionary<string, int>(ordered.Count, StringComparer.Ordinal);
            for (int i = 0; i < ordered.Count; i++)
                indexById.Add(ordered[i].Id, i);

            // Kinds and stages first, so target checks can read them.
            var kinds = new StatKind?[ordered.Count];
            var stages = new StatStage?[ordered.Count];
            for (int i = 0; i < ordered.Count; i++)
            {
                StatRecord r = ordered[i];
                kinds[i] = ParseKind(r.Kind);
                stages[i] = ParseStage(r.Stage);
                if (kinds[i] == null)
                    errors.Add($"{r.Source}: stat '{r.Id}': unknown kind '{r.Kind}' (flat, range, increased, more, flag).");
                if (stages[i] == null)
                    errors.Add($"{r.Source}: stat '{r.Id}': unknown stage '{r.Stage}' (attributes, defences, offence).");
            }

            var locals = new bool[ordered.Count];
            var skills = new bool[ordered.Count];
            for (int i = 0; i < ordered.Count; i++)
            {
                locals[i] = ordered[i].IsLocal;
                skills[i] = ordered[i].IsSkillStat;
                if (locals[i] && skills[i])
                    errors.Add($"{ordered[i].Source}: stat '{ordered[i].Id}': a stat can't be both local and a skill stat.");
            }

            var targets = new int[ordered.Count][];
            var requires = new TagSet[ordered.Count];
            var globalTargets = new int[ordered.Count];
            var decimals = new int[ordered.Count];
            var displayDecimals = new int[ordered.Count];
            for (int i = 0; i < ordered.Count; i++)
            {
                CheckLocalKind(ordered[i], kinds[i], errors);
                decimals[i] = CheckDecimals(ordered[i], kinds[i], errors);
                displayDecimals[i] = CheckDisplayDecimals(ordered[i], kinds[i], decimals[i], errors);
                targets[i] = LinkTargets(ordered[i], kinds[i], stages[i], indexById, kinds, stages, locals, errors);
                requires[i] = LinkRequires(ordered[i], errors);
                globalTargets[i] = LinkGlobalTarget(ordered[i], kinds[i], indexById, kinds, locals, skills, errors);
            }

            // Needs every stat's decimals, so it runs after the loop above.
            for (int i = 0; i < ordered.Count; i++)
                CheckGlobalTargetDecimals(ordered, i, globalTargets[i], decimals, errors);

            if (errors.Count > 0)
                throw new DataLoadException("Stat", errors);

            var stats = new StatDefinition[ordered.Count];
            for (int i = 0; i < ordered.Count; i++)
                stats[i] = new StatDefinition(i, ordered[i].Id, kinds[i].Value, stages[i].Value, targets[i], requires[i],
                                              locals[i], globalTargets[i], decimals[i], skills[i], displayDecimals[i],
                                              ordered[i].Description);
            return new StatRegistry(stats);
        }

        private static void CheckLocalKind(StatRecord r, StatKind? kind, List<string> errors)
        {
            if (r.IsLocal && (kind == StatKind.More || kind == StatKind.Flag))
                errors.Add($"{r.Source}: stat '{r.Id}': local stats must be flat, range or increased, not {r.Kind}.");
        }

        private static int CheckDecimals(StatRecord r, StatKind? kind, List<string> errors)
        {
            if (r.Decimals == null)
                return 0;
            if (kind != null && kind != StatKind.Flat && kind != StatKind.Range)
            {
                errors.Add($"{r.Source}: stat '{r.Id}': only flat and range stats can have decimals.");
                return 0;
            }
            if (r.Decimals.Value < 0 || r.Decimals.Value > StatFormula.MaxDecimals)
            {
                errors.Add($"{r.Source}: stat '{r.Id}': decimals must be 0 to {StatFormula.MaxDecimals}.");
                return 0;
            }
            return r.Decimals.Value;
        }

        /// <summary>
        /// A local stat's global target must keep at least the local stat's decimals, or the value
        /// would lose decimals on the character (1.65 attack speed from an item read as 1).
        /// </summary>
        private static void CheckGlobalTargetDecimals(List<StatRecord> ordered, int i, int globalTarget, int[] decimals,
                                                      List<string> errors)
        {
            if (globalTarget == StatDefinition.NoTarget || decimals[globalTarget] >= decimals[i])
                return;
            StatRecord r = ordered[i];
            StatRecord t = ordered[globalTarget];
            if ((t.Decimals ?? 0) != decimals[globalTarget])
                return; // the target's decimals were bad and are already reported

            errors.Add($"{r.Source}: stat '{r.Id}': global_target '{t.Id}' keeps {decimals[globalTarget]} decimals, " +
                       $"fewer than the {decimals[i]} '{r.Id}' keeps; give '{t.Id}' at least {decimals[i]}.");
        }

        /// <summary>
        /// Display decimals: optional, defaulting to the stat's decimals; only on flat and range stats, and never more
        /// than the stat keeps (showing decimals that were rounded away would show zeros that mean nothing).
        /// </summary>
        private static int CheckDisplayDecimals(StatRecord r, StatKind? kind, int decimals, List<string> errors)
        {
            if (r.DisplayDecimals == null)
                return decimals;
            if (kind != null && kind != StatKind.Flat && kind != StatKind.Range)
            {
                errors.Add($"{r.Source}: stat '{r.Id}': only flat and range stats can have display_decimals.");
                return decimals;
            }
            if (r.DisplayDecimals.Value < 0 || r.DisplayDecimals.Value > decimals)
            {
                errors.Add($"{r.Source}: stat '{r.Id}': display_decimals must be 0 to {decimals} (the stat's decimals).");
                return decimals;
            }
            return r.DisplayDecimals.Value;
        }

        private static int LinkGlobalTarget(
            StatRecord r, StatKind? kind, Dictionary<string, int> indexById, StatKind?[] kinds, bool[] locals,
            bool[] skills, List<string> errors)
        {
            if (r.GlobalTarget == null)
                return StatDefinition.NoTarget;
            if (!r.IsLocal)
            {
                errors.Add($"{r.Source}: stat '{r.Id}': only local stats can have a global_target.");
                return StatDefinition.NoTarget;
            }
            if (kind == null)
                return StatDefinition.NoTarget; // already reported
            if (kind != StatKind.Flat && kind != StatKind.Range)
            {
                errors.Add($"{r.Source}: stat '{r.Id}': only flat and range local stats can have a global_target.");
                return StatDefinition.NoTarget;
            }
            if (!indexById.TryGetValue(r.GlobalTarget, out int t))
            {
                errors.Add($"{r.Source}: stat '{r.Id}': unknown global_target '{r.GlobalTarget}'.");
                return StatDefinition.NoTarget;
            }
            if (locals[t])
            {
                errors.Add($"{r.Source}: stat '{r.Id}': global_target '{r.GlobalTarget}' is local; it must be a global stat.");
                return StatDefinition.NoTarget;
            }
            if (skills[t])
            {
                errors.Add($"{r.Source}: stat '{r.Id}': global_target '{r.GlobalTarget}' is a skill stat; items can't give it.");
                return StatDefinition.NoTarget;
            }
            if (kinds[t] != null && kinds[t] != kind)
            {
                errors.Add($"{r.Source}: stat '{r.Id}': global_target '{r.GlobalTarget}' must be a {r.Kind} stat like '{r.Id}'.");
                return StatDefinition.NoTarget;
            }
            return t;
        }

        private TagSet LinkRequires(StatRecord r, List<string> errors)
        {
            if (r.IsLocal && r.Requires.Count > 0)
            {
                errors.Add($"{r.Source}: stat '{r.Id}': local stats can't have requires (item values don't depend on the character).");
                return TagSet.Empty;
            }

            TagSet set = TagSet.Empty;
            foreach (string tag in r.Requires)
            {
                if (!_tags.TryGetIndex(tag, out int index))
                    errors.Add($"{r.Source}: stat '{r.Id}': unknown tag '{tag}' in requires.");
                else if (set.Contains(index))
                    errors.Add($"{r.Source}: stat '{r.Id}': tag '{tag}' is listed twice in requires.");
                else
                    set = set.With(index);
            }
            return set;
        }

        private static int[] LinkTargets(
            StatRecord r, StatKind? kind, StatStage? stage,
            Dictionary<string, int> indexById, StatKind?[] kinds, StatStage?[] stages, bool[] locals,
            List<string> errors)
        {
            bool needsTarget = kind == StatKind.Increased || kind == StatKind.More;
            bool hasTarget = r.Targets.Count > 0;

            if (kind == null)
                return Array.Empty<int>(); // already reported
            if (!needsTarget)
            {
                if (hasTarget)
                    errors.Add($"{r.Source}: stat '{r.Id}': {r.Kind} stats can't have a target.");
                return Array.Empty<int>();
            }
            if (!hasTarget)
            {
                errors.Add($"{r.Source}: stat '{r.Id}': {r.Kind} stats need a target.");
                return Array.Empty<int>();
            }

            var linked = new List<int>(r.Targets.Count);
            foreach (string target in r.Targets)
            {
                if (target == null || !indexById.TryGetValue(target, out int t))
                {
                    errors.Add($"{r.Source}: stat '{r.Id}': unknown target '{target}'.");
                    continue;
                }
                if (linked.Contains(t))
                {
                    errors.Add($"{r.Source}: stat '{r.Id}': target '{target}' is listed twice.");
                    continue;
                }
                if (kinds[t] != null && kinds[t] != StatKind.Flat && kinds[t] != StatKind.Range)
                    errors.Add($"{r.Source}: stat '{r.Id}': target '{target}' must be a flat stat or a range stat.");
                if (stage != null && stages[t] != null && stage != stages[t])
                    errors.Add($"{r.Source}: stat '{r.Id}': target '{target}' is in stage {stages[t]}, not {stage}.");
                if (locals[t] != r.IsLocal)
                    errors.Add(r.IsLocal
                        ? $"{r.Source}: stat '{r.Id}': target '{target}' is global; local stats can only target local stats."
                        : $"{r.Source}: stat '{r.Id}': target '{target}' is local; only local stats can target it.");
                linked.Add(t);
            }
            return linked.ToArray();
        }

        private static StatKind? ParseKind(string s)
        {
            switch (s)
            {
                case "flat": return StatKind.Flat;
                case "increased": return StatKind.Increased;
                case "more": return StatKind.More;
                case "flag": return StatKind.Flag;
                case "range": return StatKind.Range;
                default: return null;
            }
        }

        private static StatStage? ParseStage(string s)
        {
            switch (s)
            {
                case "attributes": return StatStage.Attributes;
                case "defences": return StatStage.Defences;
                case "offence": return StatStage.Offence;
                default: return null;
            }
        }
    }
}