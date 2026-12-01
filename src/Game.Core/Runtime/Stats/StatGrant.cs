using System;

namespace Game.Core.Stats
{
    public enum StatGrantKind : byte
    {
        /// <summary>A single value for a flat, increased, more or flag stat.</summary>
        Value,
        /// <summary>A min–max pair for a range stat.</summary>
        Range,
        /// <summary>"+Value per PerAmount of another stat".</summary>
        Per,
    }

    /// <summary>
    /// One stat a data row grants: the character base, and later passives and mods.
    /// Indices refer to the registry the grant was read against; apply it only to
    /// collections that use that registry.
    /// </summary>
    public readonly struct StatGrant
    {
        public const int NoPerStat = -1;

        public StatGrantKind Kind { get; }
        public int StatIndex { get; }
        /// <summary>The value; the minimum for a range grant.</summary>
        public float Value { get; }
        /// <summary>The maximum for a range grant; equals Value otherwise.</summary>
        public float Max { get; }
        /// <summary>The stat a per grant reads; <see cref="NoPerStat"/> otherwise.</summary>
        public int PerStatIndex { get; }
        /// <summary>The step size of a per grant; 0 otherwise.</summary>
        public float PerAmount { get; }

        private StatGrant(StatGrantKind kind, int statIndex, float value, float max, int perStatIndex, float perAmount)
        {
            Kind = kind;
            StatIndex = statIndex;
            Value = value;
            Max = max;
            PerStatIndex = perStatIndex;
            PerAmount = perAmount;
        }

        public static StatGrant Plain(int statIndex, float value)
            => new StatGrant(StatGrantKind.Value, statIndex, value, value, NoPerStat, 0f);

        public static StatGrant Range(int statIndex, float min, float max)
            => new StatGrant(StatGrantKind.Range, statIndex, min, max, NoPerStat, 0f);

        public static StatGrant Per(int statIndex, float value, int perStatIndex, float perAmount)
            => new StatGrant(StatGrantKind.Per, statIndex, value, value, perStatIndex, perAmount);

        /// <summary>Adds this grant to a collection under the given source.</summary>
        public void ApplyTo(StatCollection stats, StatSource source)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            switch (Kind)
            {
                case StatGrantKind.Value:
                    stats.Add(StatIndex, Value, source);
                    break;
                case StatGrantKind.Range:
                    stats.AddRange(StatIndex, Value, Max, source);
                    break;
                case StatGrantKind.Per:
                    stats.AddPer(StatIndex, Value, PerStatIndex, PerAmount, source);
                    break;
            }
        }

        public override string ToString()
        {
            switch (Kind)
            {
                case StatGrantKind.Range: return $"#{StatIndex} {Value}-{Max}";
                case StatGrantKind.Per: return $"#{StatIndex} {Value} per {PerAmount} #{PerStatIndex}";
                default: return $"#{StatIndex} {Value}";
            }
        }
    }
}