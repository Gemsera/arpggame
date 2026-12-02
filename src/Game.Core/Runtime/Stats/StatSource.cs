using System;

namespace Game.Core.Stats
{
    /// <summary>What kind of thing granted a stat.</summary>
    public enum StatSourceKind : byte
    {
        /// <summary>Character base values (class, level).</summary>
        Base,
        Item,
        Passive,
        Buff,
        Skill,
    }

    /// <summary>
    /// Identifies who granted a stat, so a source's stats can be removed together
    /// (unequipping, a buff expiring) and shown in tooltip breakdowns.
    /// What Id means depends on Kind: for Item, the container slot the item is in, packed by
    /// <see cref="Game.Core.Items.SlotRef.ToStatSource"/> (container index in the high 16 bits,
    /// slot index in the low 16); passive node index for Passive; buff instance for Buff.
    /// Runtime-only, like the indices it's built from: never persist a StatSource.
    /// </summary>
    public readonly struct StatSource : IEquatable<StatSource>
    {
        public StatSourceKind Kind { get; }
        public int Id { get; }

        public StatSource(StatSourceKind kind, int id)
        {
            Kind = kind;
            Id = id;
        }

        public bool Equals(StatSource other) => Kind == other.Kind && Id == other.Id;
        public override bool Equals(object obj) => obj is StatSource other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Kind, Id);
        public static bool operator ==(StatSource a, StatSource b) => a.Equals(b);
        public static bool operator !=(StatSource a, StatSource b) => !a.Equals(b);
        public override string ToString() => $"{Kind}:{Id}";
    }
}