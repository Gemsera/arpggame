using System;
using System.Collections.Generic;

namespace Game.Core.Items
{
    /// <summary>Derived from mod count: 0 normal, 1–2 magic, 3+ rare. Never a crafting state.</summary>
    public enum ItemRarity : byte
    {
        Normal,
        Magic,
        Rare,
    }

    /// <summary>
    /// One rolled value of a mod tier. High is used only by range stats
    /// (e.g. "adds 3 to 9 fire damage" is Low 3, High 9).
    /// </summary>
    public readonly struct RolledValue
    {
        public float Low { get; }
        public float High { get; }

        public RolledValue(float low, float high = 0f)
        {
            Low = low;
            High = high;
        }

        public override string ToString() => High == 0f ? $"{Low}" : $"{Low}-{High}";
    }

    /// <summary>
    /// A mod on an item: which mod, which tier, and the values rolled for each of the
    /// tier's grants (same order as <see cref="ModTier.Rolls"/>). Immutable.
    /// </summary>
    public sealed class RolledMod
    {
        private readonly RolledValue[] _values;

        public int ModIndex { get; }
        public int TierIndex { get; }
        public IReadOnlyList<RolledValue> Values => _values;

        public RolledMod(int modIndex, int tierIndex, IReadOnlyList<RolledValue> values)
        {
            if (values == null)
                throw new ArgumentNullException(nameof(values));

            ModIndex = modIndex;
            TierIndex = tierIndex;
            _values = new RolledValue[values.Count];
            for (int i = 0; i < values.Count; i++)
                _values[i] = values[i];
        }

        public RolledMod(int modIndex, int tierIndex, params RolledValue[] values)
            : this(modIndex, tierIndex, (IReadOnlyList<RolledValue>)values)
        {
        }

        public override string ToString() => $"mod #{ModIndex} T{TierIndex} [{string.Join(", ", _values)}]";
    }
}