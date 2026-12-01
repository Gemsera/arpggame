using System;
using Game.Core.Stats;

namespace Game.Core.Items
{
    /// <summary>
    /// A stat a mod tier grants, with the bounds its value rolls within. Rolling turns it
    /// into a <see cref="StatGrant"/>. Non-range stats roll one value in [LowFrom, LowTo].
    /// Range stats roll their low end in [LowFrom, LowTo] and their high end in
    /// [HighFrom, HighTo], with LowTo ≤ HighFrom so the low end never exceeds the high end.
    /// </summary>
    public readonly struct StatRoll
    {
        public int StatIndex { get; }
        public bool IsRange { get; }
        public float LowFrom { get; }
        public float LowTo { get; }
        /// <summary>Range stats only; equals LowFrom otherwise.</summary>
        public float HighFrom { get; }
        /// <summary>Range stats only; equals LowTo otherwise.</summary>
        public float HighTo { get; }

        private StatRoll(int statIndex, bool isRange, float lowFrom, float lowTo, float highFrom, float highTo)
        {
            StatIndex = statIndex;
            IsRange = isRange;
            LowFrom = lowFrom;
            LowTo = lowTo;
            HighFrom = highFrom;
            HighTo = highTo;
        }

        public static StatRoll Value(int statIndex, float from, float to)
            => new StatRoll(statIndex, false, from, to, from, to);

        public static StatRoll Range(int statIndex, float lowFrom, float lowTo, float highFrom, float highTo)
            => new StatRoll(statIndex, true, lowFrom, lowTo, highFrom, highTo);

        /// <summary>
        /// The grant for rolled values. <paramref name="high"/> is ignored for non-range stats.
        /// Throws if a value is outside its bounds (e.g. a stale saved item).
        /// </summary>
        public StatGrant ToGrant(float low, float high = 0f)
        {
            if (low < LowFrom || low > LowTo)
                throw new ArgumentOutOfRangeException(nameof(low), low, $"Roll must be within {LowFrom}..{LowTo}.");
            if (!IsRange)
                return StatGrant.Plain(StatIndex, low);

            if (high < HighFrom || high > HighTo)
                throw new ArgumentOutOfRangeException(nameof(high), high, $"Roll must be within {HighFrom}..{HighTo}.");
            return StatGrant.Range(StatIndex, low, high);
        }

        public override string ToString()
            => IsRange ? $"#{StatIndex} ({LowFrom}-{LowTo})-({HighFrom}-{HighTo})" : $"#{StatIndex} {LowFrom}-{LowTo}";
    }
}