namespace Game.Core.Stats
{
    /// <summary>How a stat combines with other stats.</summary>
    public enum StatKind : byte
    {
        /// <summary>Summed into the base value.</summary>
        Flat,
        /// <summary>Summed, then applied once to its target as (1 + sum / 100).</summary>
        Increased,
        /// <summary>Each source multiplies its target separately by (1 + value / 100).</summary>
        More,
        /// <summary>Present or not; enables behaviour.</summary>
        Flag,
        /// <summary>
        /// A min–max pair (e.g. base damage). Entries give both ends; increased and
        /// more stats can target it and scale both ends by the same factor.
        /// </summary>
        Range,
    }

    /// <summary>
    /// Compile stages, in compile order. A "per" modifier may only read
    /// final values from a stage earlier than its own.
    /// </summary>
    public enum StatStage : byte
    {
        Attributes = 0,
        Defences = 1,
        Offence = 2,
    }

    /// <summary>One stat as defined in data, linked to registry indices.</summary>
    public sealed class StatDefinition
    {
        public const int NoTarget = -1;

        public int Index { get; }
        public string Id { get; }
        public StatKind Kind { get; }
        public StatStage Stage { get; }

        /// <summary>
        /// Index of the flat or range stat this stat scales (Increased and More only);
        /// <see cref="NoTarget"/> otherwise.
        /// </summary>
        public int TargetIndex { get; }

        /// <summary>
        /// Tags the compile context must have for this stat to count
        /// (e.g. projectile). Empty means it always counts.
        /// </summary>
        public TagSet Requires { get; }

        public bool HasTarget => TargetIndex != NoTarget;

        internal StatDefinition(int index, string id, StatKind kind, StatStage stage, int targetIndex, TagSet requires)
        {
            Index = index;
            Id = id;
            Kind = kind;
            Stage = stage;
            TargetIndex = targetIndex;
            Requires = requires;
        }

        public override string ToString() => Id;
    }
}