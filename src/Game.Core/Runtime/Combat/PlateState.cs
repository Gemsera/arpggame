using System;
using Game.Core.Stats;

namespace Game.Core.Combat
{
    /// <summary>
    /// Plates as plain data: how many there can be, how many are intact, and how far the next one has regrown.
    /// Blittable, so an ECS component can hold it; change it only through <see cref="PlateMath"/>, which keeps it
    /// consistent (0 ≤ intact ≤ maximum; progress 0 when every plate is intact).
    /// </summary>
    public readonly struct PlateState
    {
        public int Maximum { get; }
        public int Intact { get; }

        /// <summary>Seconds of regrowth toward the next plate; 0 while every plate is intact.</summary>
        public double RegrowProgress { get; }

        internal PlateState(int maximum, int intact, double regrowProgress)
        {
            Maximum = maximum;
            Intact = intact;
            RegrowProgress = regrowProgress;
        }

        public bool IsFull => Intact >= Maximum;

        /// <summary>Intact plates as a share of the maximum, 0 to 1; 0 when the maximum is 0.</summary>
        public double Fraction => Maximum > 0 ? (double)Intact / Maximum : 0.0;

        public override string ToString() => $"{Intact}/{Maximum} plates (+{RegrowProgress}s)";
    }

    /// <summary>
    /// How plates behave, from stats: the share of a hit the front plate absorbs, the most one plate can absorb, and the
    /// seconds one plate takes to regrow. Blittable.
    /// </summary>
    public readonly struct PlateRules
    {
        /// <summary>Share of a hit (after mitigation) the front plate absorbs, 0 to 100 percent.</summary>
        public double AbsorbPercent { get; }

        /// <summary>The most one plate absorbs from one hit; 0 or more.</summary>
        public double Strength { get; }

        /// <summary>
        /// Seconds for one plate to regrow, from plate_regrow_seconds. 0 means plates never regrow: broken plates stay
        /// broken.
        /// </summary>
        public double RegrowSeconds { get; }

        /// <summary>Throws for values out of range (see each property).</summary>
        public PlateRules(double absorbPercent, double strength, double regrowSeconds)
        {
            if (!(absorbPercent >= 0.0 && absorbPercent <= 100.0))
                throw new ArgumentOutOfRangeException(nameof(absorbPercent), absorbPercent, "Plate absorb percent must be 0 to 100.");
            if (!(strength >= 0.0) || double.IsInfinity(strength))
                throw new ArgumentOutOfRangeException(nameof(strength), strength, "Plate strength must be finite and 0 or more.");
            if (!(regrowSeconds >= 0.0) || double.IsInfinity(regrowSeconds))
                throw new ArgumentOutOfRangeException(nameof(regrowSeconds), regrowSeconds, "Plate regrow seconds must be finite and 0 or more.");
            AbsorbPercent = absorbPercent;
            Strength = strength;
            RegrowSeconds = regrowSeconds;
        }

        /// <summary>
        /// Plate rules from compiled stats (plate_absorb_percent, plate_strength, plate_regrow_seconds), clamped into
        /// range: a curse pushing a stat below 0 gives 0, an absorb share above 100 gives 100. A plate_regrow_seconds of
        /// 0 (or below) means plates never regrow.
        /// </summary>
        public static PlateRules From(CompiledStats stats, in CombatStatIndices indices)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            double absorb = CombatStatIndices.Read(stats, indices.PlateAbsorbPercent);
            double strength = CombatStatIndices.Read(stats, indices.PlateStrength);
            double regrow = CombatStatIndices.Read(stats, indices.PlateRegrowSeconds);
            return new PlateRules(absorb > 100.0 ? 100.0 : NonNegative(absorb), NonNegative(strength), NonNegative(regrow));
        }

        /// <summary>The number of plates the stats give (plate_count), rounded down; 0 or more.</summary>
        public static int CountFrom(CompiledStats stats, in CombatStatIndices indices)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            double count = CombatStatIndices.Read(stats, indices.PlateCount);
            if (!(count > 0.0))
                return 0;
            return count >= int.MaxValue ? int.MaxValue : (int)Math.Floor(count + StatFormula.RoundingEpsilon);
        }

        private static double NonNegative(double v) => v > 0.0 && !double.IsInfinity(v) ? v : 0.0;
    }
}
