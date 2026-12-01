using System;
using System.Collections.Generic;

namespace Game.Core.Stats
{
    /// <summary>
    /// Compiles a <see cref="StatCollection"/> into <see cref="CompiledStats"/>, one stage
    /// at a time in <see cref="StatStage"/> order. For each flat stat:
    /// <code>final = (base + flat) × (1 + increased / 100) × Π(1 + more / 100)</code>
    /// "base + flat" is the sum of all of the stat's flat entries (Base sources included)
    /// plus its per entries. Per entries read final values from earlier stages.
    /// The increased factor and each more factor are clamped at 0, so -150% increased
    /// or 100% less gives 0, never a negative value. Final values are not rounded.
    /// </summary>
    /// <remarks>
    /// Build once per registry and reuse. Not thread-safe to share a result object;
    /// the compiler itself holds no per-compile state.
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
                if (def.Kind == StatKind.Increased)
                    (increased[def.TargetIndex] ??= new List<int>()).Add(def.Index);
                else if (def.Kind == StatKind.More)
                    (more[def.TargetIndex] ??= new List<int>()).Add(def.Index);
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

        public CompiledStats Compile(StatCollection stats)
        {
            var result = new CompiledStats(_registry);
            CompileInto(stats, result);
            return result;
        }

        /// <summary>Compiles into an existing result, overwriting all of its values.</summary>
        public void CompileInto(StatCollection stats, CompiledStats result)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            if (result == null)
                throw new ArgumentNullException(nameof(result));
            if (!ReferenceEquals(stats.Registry, _registry) || !ReferenceEquals(result.Registry, _registry))
                throw new ArgumentException("Collection and result must use the compiler's registry.");

            float[] v = result.Values;
            Array.Clear(v, 0, v.Length);

            for (int s = 0; s < StageCount; s++)
            {
                int[] stageStats = _statsByStage[s];

                // Modifier totals and flags first: flat stats in this stage read them.
                foreach (int i in stageStats)
                {
                    switch (_registry[i].Kind)
                    {
                        case StatKind.Increased:
                            v[i] = (float)SumWithPer(stats, i, v);
                            break;
                        case StatKind.More:
                            v[i] = (float)((MoreMultiplier(stats, i, v) - 1.0) * 100.0);
                            break;
                        case StatKind.Flag:
                            v[i] = stats.Has(i) ? 1f : 0f;
                            break;
                    }
                }

                foreach (int i in stageStats)
                {
                    if (_registry[i].Kind != StatKind.Flat)
                        continue;

                    double flat = SumWithPer(stats, i, v);

                    double increased = 0.0;
                    foreach (int t in _increasedByTarget[i])
                        increased += v[t];

                    double more = 1.0;
                    foreach (int t in _moreByTarget[i])
                        more *= MoreMultiplier(stats, t, v);

                    v[i] = (float)(flat * Math.Max(0.0, 1.0 + increased / 100.0) * more);
                }
            }
        }

        private static double SumWithPer(StatCollection stats, int statIndex, float[] v)
        {
            double sum = 0.0;

            IReadOnlyList<StatEntry> entries = stats.EntriesFor(statIndex);
            for (int k = 0; k < entries.Count; k++)
                sum += entries[k].Value;

            IReadOnlyList<PerEntry> per = stats.PerEntriesFor(statIndex);
            for (int k = 0; k < per.Count; k++)
                sum += per[k].Evaluate(v[per[k].PerStatIndex]);

            return sum;
        }

        private static double MoreMultiplier(StatCollection stats, int statIndex, float[] v)
        {
            double m = 1.0;

            IReadOnlyList<StatEntry> entries = stats.EntriesFor(statIndex);
            for (int k = 0; k < entries.Count; k++)
                m *= Math.Max(0.0, 1.0 + entries[k].Value / 100.0);

            IReadOnlyList<PerEntry> per = stats.PerEntriesFor(statIndex);
            for (int k = 0; k < per.Count; k++)
                m *= Math.Max(0.0, 1.0 + per[k].Evaluate(v[per[k].PerStatIndex]) / 100.0);

            return m;
        }
    }
}