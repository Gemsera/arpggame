using System;

namespace Game.Core.Stats
{
    /// <summary>
    /// "+Value to a stat per PerAmount of another stat", e.g. +1 maximum_life per 2 strength.
    /// The per stat is read as a final value from an earlier stage.
    /// </summary>
    public readonly struct PerEntry
    {
        /// <summary>The stat that receives the value.</summary>
        public int StatIndex { get; }
        public float Value { get; }
        /// <summary>The flat stat whose final value is read.</summary>
        public int PerStatIndex { get; }
        public float PerAmount { get; }
        public StatSource Source { get; }

        public PerEntry(int statIndex, float value, int perStatIndex, float perAmount, StatSource source)
        {
            StatIndex = statIndex;
            Value = value;
            PerStatIndex = perStatIndex;
            PerAmount = perAmount;
            Source = source;
        }

        /// <summary>
        /// Contribution for a given final value of the per stat:
        /// floor(perStatValue / PerAmount) × Value. Only whole steps count.
        /// Both floats are read with <see cref="StatFormula.Widen"/> and the division gets
        /// <see cref="StatFormula.RoundingEpsilon"/> before flooring, so float noise doesn't cost
        /// a step (1.65 per 0.05 is 33 steps, not 32).
        /// </summary>
        public float Evaluate(float perStatValue)
        {
            double steps = Math.Floor(StatFormula.Widen(perStatValue) / StatFormula.Widen(PerAmount)
                                      + StatFormula.RoundingEpsilon);
            return (float)(steps * StatFormula.Widen(Value));
        }

        public override string ToString() => $"#{StatIndex} {Value} per {PerAmount} #{PerStatIndex} ({Source})";
    }
}