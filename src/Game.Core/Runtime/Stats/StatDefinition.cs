using System.Collections.Generic;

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
        /// Indices of the flat or range stats this stat scales (Increased and More only,
        /// at least one); empty for other kinds.
        /// </summary>
        public IReadOnlyList<int> TargetIndices { get; }

        /// <summary>First target index, or <see cref="NoTarget"/>. Use TargetIndices for all of them.</summary>
        public int TargetIndex => TargetIndices.Count > 0 ? TargetIndices[0] : NoTarget;

        /// <summary>
        /// Tags the compile context must have for this stat to count
        /// (e.g. projectile). Empty means it always counts.
        /// </summary>
        public TagSet Requires { get; }

        public bool HasTarget => TargetIndices.Count > 0;

        /// <summary>
        /// True for a stat that belongs to one item (e.g. local_armour): it is compiled with
        /// that item's values and never added to a character's <see cref="StatCollection"/>.
        /// </summary>
        public bool IsLocal { get; }

        /// <summary>
        /// For a local flat or range stat, the global stat of the same kind its final value
        /// becomes on the character (local_armour → armour); otherwise <see cref="NoTarget"/>.
        /// </summary>
        public int GlobalTargetIndex { get; }

        public bool HasGlobalTarget => GlobalTargetIndex != NoTarget;

        /// <summary>
        /// For a flat or range stat, how many decimals its final value keeps (rounded down):
        /// 0 for armour, life and damage, 2 for attack speed. Local stats round their item value;
        /// global stats round their compiled character value. A local stat's global target keeps
        /// at least as many. Always 0 for increased, more and flag stats.
        /// </summary>
        public int Decimals { get; }

        /// <summary>
        /// How many decimals displays show (<see cref="StatText"/>, <see cref="Game.Core.Items.ItemText"/>), rounding
        /// to nearest: 0 to <see cref="Decimals"/>, by default equal to it. Damage keeps 2 decimals so a hit rounds once
        /// at the end, but shows as whole numbers. Display only; values never change.
        /// </summary>
        public int DisplayDecimals { get; }

        /// <summary>
        /// True for a stat that only skill data may grant (damage_effectiveness, base_cast_time, a spell's
        /// base damage). Item bases, mods, the character base and class grants refuse it, so no item can
        /// grant one; supports will be allowed to later. Never local.
        /// </summary>
        public bool IsSkillStat { get; }

        /// <summary>
        /// Text documenting the stat for people (what 0 means, what it's for), or null. Shown by the dev sheet on hover
        /// and later by a data editor; game rules never read it.
        /// </summary>
        public string Description { get; }

        internal StatDefinition(int index, string id, StatKind kind, StatStage stage, int[] targetIndices, TagSet requires,
                                bool isLocal = false, int globalTargetIndex = NoTarget, int decimals = 0,
                                bool isSkillStat = false, int? displayDecimals = null, string description = null)
        {
            Index = index;
            Id = id;
            Kind = kind;
            Stage = stage;
            TargetIndices = targetIndices;
            Requires = requires;
            IsLocal = isLocal;
            GlobalTargetIndex = globalTargetIndex;
            Decimals = decimals;
            IsSkillStat = isSkillStat;
            DisplayDecimals = displayDecimals ?? decimals;
            Description = description;
        }

        public override string ToString() => Id;
    }
}