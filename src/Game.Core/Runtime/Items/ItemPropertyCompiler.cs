using System;
using System.Collections.Generic;
using Game.Core.Stats;

namespace Game.Core.Items
{
    /// <summary>
    /// Compiles an item's final properties from its base, implicits and mods. Pure: depends on
    /// nothing outside the item, never on the character.
    /// </summary>
    /// <remarks>
    /// For each local flat or range stat the item has a base property or local flat for:
    /// <code>final = RoundDown(max(0, (base + added) × StatFormula.Factor(increased, 1)), decimals)</code>
    /// Base comes from the base's properties; added is local flat from implicits and mods; increased
    /// is local increased from implicits and mods that target the stat. Local stats can't be "more",
    /// so the more product is 1. Range stats compile each end separately with the same factor.
    /// Non-local grants are ignored here.
    /// Inputs are floats (base values, rolls in 0.01 steps), so each is widened to double through
    /// decimal, keeping float's 7 significant digits: 1.65f (stored as 1.6499999762) becomes 1.65
    /// rather than rounding down to 1.64. <see cref="StatFormula.RoundingEpsilon"/> then covers the
    /// double arithmetic.
    /// </remarks>
    public static class ItemPropertyCompiler
    {
        public static ItemProperty[] Compile(ItemBaseDefinition itemBase, IReadOnlyList<RolledMod> mods, ModRegistry modRegistry)
        {
            if (itemBase == null)
                throw new ArgumentNullException(nameof(itemBase));
            if (mods == null)
                throw new ArgumentNullException(nameof(mods));
            if (modRegistry == null)
                throw new ArgumentNullException(nameof(modRegistry));

            StatRegistry stats = modRegistry.Stats;
            var acc = new Accumulator(stats);

            foreach (StatGrant property in itemBase.Properties)
                acc.AddBase(property.StatIndex, property.Value, property.Max);

            foreach (StatGrant grant in itemBase.Implicits)
                acc.AddLocal(grant.StatIndex, grant.Value, grant.Max);

            foreach (RolledMod mod in mods)
            {
                ModTier tier = modRegistry[mod.ModIndex].Tiers[mod.TierIndex];
                for (int k = 0; k < tier.Rolls.Count; k++)
                {
                    StatGrant grant = tier.Rolls[k].ToGrant(mod.Values[k].Low, mod.Values[k].High);
                    acc.AddLocal(grant.StatIndex, grant.Value, grant.Max);
                }
            }

            return acc.Finish();
        }

        private sealed class Accumulator
        {
            private readonly StatRegistry _stats;
            private readonly bool[] _has;
            private readonly double[] _baseMin, _baseMax, _addedMin, _addedMax, _increased;

            public Accumulator(StatRegistry stats)
            {
                _stats = stats;
                int n = stats.Count;
                _has = new bool[n];
                _baseMin = new double[n];
                _baseMax = new double[n];
                _addedMin = new double[n];
                _addedMax = new double[n];
                _increased = new double[n];
            }

            /// <summary>A base property (the loader only allows local flat or range stats).</summary>
            public void AddBase(int statIndex, float min, float max)
            {
                _has[statIndex] = true;
                _baseMin[statIndex] += Widen(min);
                _baseMax[statIndex] += Widen(max);
            }

            /// <summary>A grant from an implicit or a mod; anything not local is skipped.</summary>
            public void AddLocal(int statIndex, float value, float max)
            {
                StatDefinition def = _stats[statIndex];
                if (!def.IsLocal)
                    return;

                switch (def.Kind)
                {
                    case StatKind.Flat:
                        _has[statIndex] = true;
                        _addedMin[statIndex] += Widen(value);
                        _addedMax[statIndex] += Widen(value);
                        break;
                    case StatKind.Range:
                        _has[statIndex] = true;
                        _addedMin[statIndex] += Widen(value);
                        _addedMax[statIndex] += Widen(max);
                        break;
                    case StatKind.Increased:
                        // A local increased stat with several targets counts for each of them.
                        foreach (int target in def.TargetIndices)
                            _increased[target] += Widen(value);
                        break;
                }
            }

            public ItemProperty[] Finish()
            {
                var result = new List<ItemProperty>();
                for (int i = 0; i < _has.Length; i++)
                {
                    if (!_has[i])
                        continue;

                    int decimals = _stats[i].Decimals;
                    double factor = StatFormula.Factor(_increased[i], 1.0);
                    double min = Final(_baseMin[i] + _addedMin[i], factor, decimals);
                    double max = Final(_baseMax[i] + _addedMax[i], factor, decimals);

                    result.Add(new ItemProperty(i, (float)_baseMin[i], (float)_baseMax[i],
                                                (float)_addedMin[i], (float)_addedMax[i], (float)_increased[i],
                                                (float)min, (float)max));
                }
                return result.ToArray();
            }

            private static double Final(double baseAndAdded, double factor, int decimals)
                => StatFormula.RoundDown(Math.Max(0.0, baseAndAdded * factor), decimals);

            /// <summary>Float to double keeping float's 7 significant digits (1.65f → 1.65, not 1.6499999762).</summary>
            internal static double Widen(float f)
                => Math.Abs(f) < 1e15f ? (double)(decimal)f : f; // decimal can't hold huge values
        }
    }
}
