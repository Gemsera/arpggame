using System;
using System.Globalization;

namespace Game.Core.Stats
{
    /// <summary>
    /// Plain display text for stat values, by kind, using stat ids as names. Formatting only:
    /// real descriptions ("+15 to maximum Life") and localization come later as their own layer.
    /// </summary>
    /// <remarks>
    /// Flat and range values show at the stat's <see cref="StatDefinition.DisplayDecimals"/> (see
    /// <see cref="Amount"/>): when that equals the stat's decimals the value is already rounded down, so it rounds to
    /// nearest and never loses a step; when it's fewer, it rounds down, so a range kept as 11.27–22.82 shows as
    /// 11–22 and every number shown can really happen. Ranges are "min–max".
    /// Increased and more read "50% increased" / "10% reduced" and "32% more" / "20% less", with up to
    /// two decimals and no trailing zeros. Flags read "yes" or "no". Invariant culture throughout.
    /// </remarks>
    public static class StatText
    {
        /// <summary>The separator between a range's min and max (an en dash).</summary>
        public const string RangeSeparator = "–";

        /// <summary>A compiled stat's value: "120", "1.50", "13–26", "50% increased", "yes".</summary>
        public static string Value(CompiledStats stats, int statIndex)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            StatDefinition def = stats.Registry[statIndex];
            return def.Kind == StatKind.Range
                ? Range(def, stats.Min(statIndex), stats.Max(statIndex))
                : Value(def, stats[statIndex]);
        }

        /// <summary>"id: value" for a compiled stat.</summary>
        public static string Line(CompiledStats stats, int statIndex)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            return $"{stats.Registry[statIndex].Id}: {Value(stats, statIndex)}";
        }

        /// <summary>True if the compiled stat is 0 (both ends, for a range): a sheet can hide it.</summary>
        public static bool IsZero(CompiledStats stats, int statIndex)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            return stats.Min(statIndex) == 0.0 && stats.Max(statIndex) == 0.0;
        }

        /// <summary>One value of a non-range stat, formatted for its kind.</summary>
        public static string Value(StatDefinition def, double value)
        {
            if (def == null)
                throw new ArgumentNullException(nameof(def));
            switch (def.Kind)
            {
                case StatKind.Increased:
                    return value >= 0 ? $"{Number(value)}% increased" : $"{Number(-value)}% reduced";
                case StatKind.More:
                    return value >= 0 ? $"{Number(value)}% more" : $"{Number(-value)}% less";
                case StatKind.Flag:
                    return value != 0 ? "yes" : "no";
                default:
                    return Amount(def, value);
            }
        }

        /// <summary>A range stat's min and max at its display decimals: "13–26".</summary>
        public static string Range(StatDefinition def, double min, double max)
        {
            if (def == null)
                throw new ArgumentNullException(nameof(def));
            return Amount(def, min) + RangeSeparator + Amount(def, max);
        }

        /// <summary>
        /// One flat or range value at the stat's display decimals. Fewer display decimals than the stat keeps: round
        /// down (with <see cref="StatFormula.RoundingEpsilon"/>), so the shown number is achievable. The same number of
        /// decimals: round to nearest, since the value is already rounded down there. Pass stored floats through
        /// <see cref="StatFormula.Widen"/> first.
        /// </summary>
        public static string Amount(StatDefinition def, double value)
        {
            if (def == null)
                throw new ArgumentNullException(nameof(def));
            int shown = def.DisplayDecimals;
            return shown < def.Decimals
                ? StatFormula.Format(StatFormula.RoundDown(value, shown), shown)
                : StatFormula.Format(value, shown);
        }

        /// <summary>
        /// A grant as "id: value", "id: min–max" or "id: value per amount per_id"
        /// (e.g. "maximum_life: 1 per 2 strength").
        /// </summary>
        public static string Grant(StatRegistry registry, StatGrant grant)
        {
            if (registry == null)
                throw new ArgumentNullException(nameof(registry));
            StatDefinition def = registry[grant.StatIndex];
            switch (grant.Kind)
            {
                case StatGrantKind.Range:
                    return $"{def.Id}: {Range(def, StatFormula.Widen(grant.Value), StatFormula.Widen(grant.Max))}";
                case StatGrantKind.Per:
                    return $"{def.Id}: {Value(def, StatFormula.Widen(grant.Value))} per " +
                           $"{Number(grant.PerAmount)} {registry[grant.PerStatIndex].Id}";
                default:
                    return $"{def.Id}: {Value(def, StatFormula.Widen(grant.Value))}";
            }
        }

        /// <summary>
        /// A plain number with up to two decimals and no trailing zeros: 12 → "12", 12.5 → "12.5",
        /// 1.65f → "1.65". For values that have no decimals setting (percents, per amounts).
        /// </summary>
        public static string Number(double value)
        {
            double rounded = Math.Round(value, 2, MidpointRounding.AwayFromZero);
            if (rounded == 0.0)
                rounded = 0.0; // no "-0"
            return rounded.ToString("0.##", CultureInfo.InvariantCulture);
        }

        /// <summary><see cref="Number(double)"/> for a stored float, read with <see cref="StatFormula.Widen"/>.</summary>
        public static string Number(float value) => Number(StatFormula.Widen(value));
    }
}
