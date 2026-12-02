namespace Game.Core.Items
{
    /// <summary>
    /// One final item property: a local flat or range stat (local_armour, local_physical_damage...)
    /// compiled from the item alone. Base and added values stay separate so a tooltip can show
    /// what mods changed. For a flat stat, each Max equals its Min.
    /// </summary>
    public readonly struct ItemProperty
    {
        public int StatIndex { get; }

        /// <summary>From the base's properties (0 if the base sets none).</summary>
        public float BaseMin { get; }
        public float BaseMax { get; }

        /// <summary>Local flat added by implicits and mods.</summary>
        public float AddedMin { get; }
        public float AddedMax { get; }

        /// <summary>Sum of local increased percent from implicits and mods.</summary>
        public float IncreasedPercent { get; }

        /// <summary>
        /// Final value: (base + added) × (1 + increased / 100), clamped at 0 and rounded down to the
        /// stat's decimals. This is also what the item gives the character through a global target.
        /// <para>
        /// Already rounded down, but stored as float, so it may sit just under the step it was
        /// rounded to (1.65 is stored as 1.6499999). Display code must round to nearest at the
        /// stat's decimals (<see cref="Game.Core.Stats.StatFormula.Format"/>), never round down again, or 1.65
        /// shows as 1.64.
        /// </para>
        /// </summary>
        public float Min { get; }
        public float Max { get; }

        /// <summary>True if implicits or mods changed the value (shown as modified in a tooltip).</summary>
        public bool IsModified => AddedMin != 0f || AddedMax != 0f || IncreasedPercent != 0f;

        internal ItemProperty(int statIndex, float baseMin, float baseMax, float addedMin, float addedMax,
                              float increasedPercent, float min, float max)
        {
            StatIndex = statIndex;
            BaseMin = baseMin;
            BaseMax = baseMax;
            AddedMin = addedMin;
            AddedMax = addedMax;
            IncreasedPercent = increasedPercent;
            Min = min;
            Max = max;
        }

        public override string ToString()
            => Min == Max ? $"stat {StatIndex}: {Min}" : $"stat {StatIndex}: {Min}-{Max}";
    }
}