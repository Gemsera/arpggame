using System;
using System.Collections.Generic;

namespace Game.Core.Stats
{
    /// <summary>
    /// Compiles a <see cref="StatCollection"/> into <see cref="CompiledStats"/>, one stage
    /// at a time in <see cref="StatStage"/> order. For each flat stat:
    /// <code>final = (base + flat) × (1 + increased / 100) × Π(1 + more / 100)</code>
    /// (the formula itself lives in <see cref="StatFormula"/>, shared with item properties).
    /// "base + flat" is the sum of all of the stat's flat entries (Base sources included)
    /// plus its per entries. Per entries read final values from earlier stages.
    /// Range stats compile the same way, with the min and max summed separately and
    /// scaled by the same increased and more factor.
    /// The increased factor and each more factor are clamped at 0, so -150% increased
    /// or 100% less gives 0, never a negative value.
    /// <para>
    /// Rounding: a stat is rounded as soon as it's computed, before anything reads it.
    /// Each flat or range stat is rounded down to its <see cref="StatDefinition.Decimals"/>
    /// (<see cref="StatFormula.RoundDown"/>, which floors, so -10.5 gives -11), and range stats
    /// round their min and max separately. Per entries, requirement checks and the character
    /// sheet therefore all read the same rounded numbers. Increased, more and flag stats have
    /// no decimals and aren't rounded. Stored float inputs (the collection's entries) are read with
    /// <see cref="StatFormula.Widen"/>, so a stored 1.65 (1.6499999) doesn't lose a step; everything
    /// computed from them stays double, in <see cref="CompiledStats"/> too.
    /// </para>
    /// <para>
    /// Each flat or range stat's value before its own rounding is kept for debugging
    /// (<see cref="CompiledStats.DebugRaw"/>); game code reads only the rounded values.
    /// </para>
    /// </summary>
    /// <remarks>
    /// A context <see cref="TagSet"/> decides which stats count: a stat counts only if
    /// the context has every tag in its <see cref="StatDefinition.Requires"/>. Stats that
    /// don't count read 0 and contribute nothing. Use an empty context for the character
    /// sheet and the skill's tags plus weapon tags for a skill.
    /// Build once per registry and reuse. The compiler holds no per-compile state;
    /// don't share one result object between threads.
    /// </remarks>
    public sealed class StatCompiler
    {
        // Stages must be numbered 0..n-1 with no gaps.
        private static readonly int StageCount = Enum.GetValues(typeof(StatStage)).Length;

        private readonly StatRegistry _registry;
        private readonly int[][] _statsByStage;
        private readonly int[][] _increasedByTarget;
        private readonly int[][] _moreByTarget;

        public StatCompiler(StatRegistry registry)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));

            var byStage = new List<int>[StageCount];
            for (int s = 0; s < StageCount; s++)
                byStage[s] = new List<int>();

            var increased = new List<int>[registry.Count];
            var more = new List<int>[registry.Count];

            foreach (StatDefinition def in registry.All)
            {
                byStage[(int)def.Stage].Add(def.Index);
                // A scaling stat with several targets is listed under each of them.
                foreach (int target in def.TargetIndices)
                {
                    if (def.Kind == StatKind.Increased)
                        (increased[target] ??= new List<int>()).Add(def.Index);
                    else if (def.Kind == StatKind.More)
                        (more[target] ??= new List<int>()).Add(def.Index);
                }
            }

            _statsByStage = new int[StageCount][];
            for (int s = 0; s < StageCount; s++)
                _statsByStage[s] = byStage[s].ToArray();

            _increasedByTarget = new int[registry.Count][];
            _moreByTarget = new int[registry.Count][];
            for (int i = 0; i < registry.Count; i++)
            {
                _increasedByTarget[i] = increased[i]?.ToArray() ?? Array.Empty<int>();
                _moreByTarget[i] = more[i]?.ToArray() ?? Array.Empty<int>();
            }
        }

        /// <summary>Compiles with an empty context: stats with requires don't count.</summary>
        public CompiledStats Compile(StatCollection stats) => Compile(stats, TagSet.Empty);

        public CompiledStats Compile(StatCollection stats, TagSet context)
        {
            var result = new CompiledStats(_registry);
            CompileInto(stats, result, context);
            return result;
        }

        /// <summary>Compiles into an existing result with an empty context.</summary>
        public void CompileInto(StatCollection stats, CompiledStats result) => CompileInto(stats, result, TagSet.Empty);

        /// <summary>Compiles into an existing result, overwriting all of its values.</summary>
        public void CompileInto(StatCollection stats, CompiledStats result, TagSet context)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            if (result == null)
                throw new ArgumentNullException(nameof(result));
            if (!ReferenceEquals(stats.Registry, _registry) || !ReferenceEquals(result.Registry, _registry))
                throw new ArgumentException("Collection and result must use the compiler's registry.");

            double[] v = result.Values;
            double[] vMax = result.MaxValues;
            double[] raw = result.RawValues;
            double[] rawMax = result.RawMaxValues;
            Array.Clear(v, 0, v.Length);
            Array.Clear(vMax, 0, vMax.Length);
            Array.Clear(raw, 0, raw.Length);
            Array.Clear(rawMax, 0, rawMax.Length);
            result.Context = context;

            for (int s = 0; s < StageCount; s++)
            {
                int[] stageStats = _statsByStage[s];

                // Modifier totals and flags first: flat stats in this stage read them.
                foreach (int i in stageStats)
                {
                    StatDefinition def = _registry[i];
                    if (!context.ContainsAll(def.Requires))
                        continue; // stays 0

                    switch (def.Kind)
                    {
                        case StatKind.Increased:
                            v[i] = SumWithPer(stats, i, v);
                            break;
                        case StatKind.More:
                            v[i] = (MoreMultiplier(stats, i, v) - 1.0) * 100.0;
                            break;
                        case StatKind.Flag:
                            v[i] = stats.Has(i) ? 1.0 : 0.0;
                            break;
                    }
                }

                foreach (int i in stageStats)
                {
                    StatDefinition def = _registry[i];
                    bool isRange = def.Kind == StatKind.Range;
                    if ((def.Kind != StatKind.Flat && !isRange) || !context.ContainsAll(def.Requires))
                        continue;

                    // Inactive increased stats already read 0.
                    double increased = 0.0;
                    foreach (int t in _increasedByTarget[i])
                        increased += v[t];

                    double more = 1.0;
                    foreach (int t in _moreByTarget[i])
                    {
                        if (context.ContainsAll(_registry[t].Requires))
                            more *= MoreMultiplier(stats, t, v);
                    }

                    double factor = StatFormula.Factor(increased, more);

                    // Rounded as soon as it's computed, before anything reads it.
                    // Ranges have no per entries (StatCollection rejects them).
                    double final = SumWithPer(stats, i, v) * factor;
                    raw[i] = final;
                    v[i] = StatFormula.RoundDown(final, def.Decimals);
                    if (isRange)
                    {
                        double finalMax = SumMax(stats, i) * factor;
                        rawMax[i] = finalMax;
                        vMax[i] = StatFormula.RoundDown(finalMax, def.Decimals);
                    }
                }
            }
        }

        /// <summary>
        /// The increased × more factor this compiler applied to a flat or range stat in <paramref name="compiled"/>:
        /// max(0, 1 + increased / 100) × Π more multipliers, from the compiled increased and more stats that target it
        /// (those whose requires the context didn't meet read 0, so they count as nothing). 1 when nothing scales it.
        /// For callers that scale a computed base themselves, in double, instead of storing it as a float entry.
        /// </summary>
        public double ScalingFactor(CompiledStats compiled, int statIndex)
        {
            if (compiled == null)
                throw new ArgumentNullException(nameof(compiled));
            if (!ReferenceEquals(compiled.Registry, _registry))
                throw new ArgumentException("The compiled stats must use the compiler's registry.", nameof(compiled));
            if ((uint)statIndex >= (uint)_registry.Count)
                throw new ArgumentOutOfRangeException(nameof(statIndex), statIndex, "Not a stat index in this registry.");

            double[] v = compiled.Values;
            double increased = 0.0;
            foreach (int t in _increasedByTarget[statIndex])
                increased += v[t];
            double more = 1.0;
            foreach (int t in _moreByTarget[statIndex])
                more *= StatFormula.MoreMultiplier(v[t]);
            return StatFormula.Factor(increased, more);
        }

        private static double SumWithPer(StatCollection stats, int statIndex, double[] v)
        {
            double sum = 0.0;

            IReadOnlyList<StatEntry> entries = stats.EntriesFor(statIndex);
            for (int k = 0; k < entries.Count; k++)
                sum += StatFormula.Widen(entries[k].Value);

            IReadOnlyList<PerEntry> per = stats.PerEntriesFor(statIndex);
            for (int k = 0; k < per.Count; k++)
                sum += per[k].Evaluate(v[per[k].PerStatIndex]);

            return sum;
        }

        private static double SumMax(StatCollection stats, int statIndex)
        {
            double sum = 0.0;
            IReadOnlyList<StatEntry> entries = stats.EntriesFor(statIndex);
            for (int k = 0; k < entries.Count; k++)
                sum += StatFormula.Widen(entries[k].Max);
            return sum;
        }

        private static double MoreMultiplier(StatCollection stats, int statIndex, double[] v)
        {
            double m = 1.0;

            IReadOnlyList<StatEntry> entries = stats.EntriesFor(statIndex);
            for (int k = 0; k < entries.Count; k++)
                m *= StatFormula.MoreMultiplier(StatFormula.Widen(entries[k].Value));

            IReadOnlyList<PerEntry> per = stats.PerEntriesFor(statIndex);
            for (int k = 0; k < per.Count; k++)
                m *= StatFormula.MoreMultiplier(per[k].Evaluate(v[per[k].PerStatIndex]));

            return m;
        }
    }
}