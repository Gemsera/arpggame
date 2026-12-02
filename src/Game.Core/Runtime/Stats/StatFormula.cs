using System;
using System.Globalization;

namespace Game.Core.Stats
{
    /// <summary>
    /// The one stat formula, shared by <see cref="StatCompiler"/> (characters) and item properties:
    /// <code>final = (base + flat) × max(0, 1 + increased / 100) × Π max(0, 1 + more / 100)</code>
    /// Range stats apply it to the min and the max separately, with the same factor.
    /// </summary>
    public static class StatFormula
    {
        /// <summary>Most decimals a stat may round to (see <see cref="StatDefinition.Decimals"/>).</summary>
        public const int MaxDecimals = 4;

        /// <summary>
        /// Added after scaling by the decimals and before flooring, so float noise
        /// (1.65 stored as 1.6499999) doesn't lose a step. Far smaller than any real fraction.
        /// </summary>
        public const double RoundingEpsilon = 1e-9;

        private static readonly double[] Scales = { 1.0, 10.0, 100.0, 1000.0, 10000.0 };
        private static readonly string[] Formats = { "F0", "F1", "F2", "F3", "F4" };

        /// <summary>
        /// Float to double keeping float's 7 significant digits: 1.65f gives 1.65, not 1.6499999762.
        /// Use it wherever a stored float value enters a rounded calculation, so float noise
        /// doesn't cost a step when the result is rounded down.
        /// </summary>
        public static double Widen(float f)
            => Math.Abs(f) < 1e15f ? (double)(decimal)f : f; // decimal can't hold huge values

        /// <summary>One more (or less) source as a multiplier: max(0, 1 + more / 100). 100% less gives 0.</summary>
        public static double MoreMultiplier(double morePercent) => Math.Max(0.0, 1.0 + morePercent / 100.0);

        /// <summary>
        /// The scaling factor for a stat: max(0, 1 + increased / 100) × <paramref name="moreProduct"/>,
        /// where moreProduct is the product of every <see cref="MoreMultiplier"/> (1 for none).
        /// </summary>
        public static double Factor(double increasedPercent, double moreProduct)
            => Math.Max(0.0, 1.0 + increasedPercent / 100.0) * moreProduct;

        /// <summary>(base + flat) × <see cref="Factor"/>. Not rounded.</summary>
        public static double Final(double baseAndFlat, double increasedPercent, double moreProduct)
            => baseAndFlat * Factor(increasedPercent, moreProduct);

        /// <summary>
        /// Rounds down (toward negative infinity) to <paramref name="decimals"/> places:
        /// floor(value × 10^decimals + epsilon) / 10^decimals. 39.99 with 0 decimals gives 39;
        /// 1.659 with 2 gives 1.65.
        /// </summary>
        public static double RoundDown(double value, int decimals)
        {
            CheckDecimals(decimals);
            double scale = Scales[decimals];
            return Math.Floor(value * scale + RoundingEpsilon) / scale;
        }

        /// <summary>
        /// Display text for a value that is already rounded down (an item property, a compiled stat):
        /// rounds to nearest at <paramref name="decimals"/> and always shows that many places, with
        /// invariant culture. 1.65f (stored as 1.6499999) with 2 gives "1.65"; 1.5 with 2 gives "1.50".
        /// Never round a stored value down again for display: 1.6499999 would show as 1.64.
        /// </summary>
        public static string Format(double value, int decimals)
        {
            CheckDecimals(decimals);
            double rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
            if (rounded == 0.0)
                rounded = 0.0; // turns -0 into 0 so it doesn't show as "-0.00"
            return rounded.ToString(Formats[decimals], CultureInfo.InvariantCulture);
        }

        private static void CheckDecimals(int decimals)
        {
            if (decimals < 0 || decimals > MaxDecimals)
                throw new ArgumentOutOfRangeException(nameof(decimals), decimals, $"Decimals must be 0 to {MaxDecimals}.");
        }
    }
}