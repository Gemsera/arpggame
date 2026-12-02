using System;
using Game.Core.Stats;

namespace Game.Core.Items
{
    /// <summary>
    /// One slot in one container (see <see cref="ContainerRegistry"/>): equipment/ring_1, charms/charm_2.
    /// Indices are runtime-only, like every registry index: persist and send the container and slot
    /// ids, never a SlotRef.
    /// </summary>
    /// <remarks>
    /// An equipped item's stats go under <see cref="ToStatSource"/>: kind <see cref="StatSourceKind.Item"/>
    /// with the container index in the high 16 bits of the id and the slot index in the low 16.
    /// New containers (league mechanics, tree sockets) need no code change.
    /// </remarks>
    public readonly struct SlotRef : IEquatable<SlotRef>
    {
        /// <summary>Most containers a registry may have (indices 0 to 32767, so the packed id stays positive).</summary>
        public const int MaxContainers = 1 << 15;

        /// <summary>Most slots one container may have (indices 0 to 65535).</summary>
        public const int MaxSlots = 1 << 16;

        public int ContainerIndex { get; }
        public int SlotIndex { get; }

        public SlotRef(int containerIndex, int slotIndex)
        {
            if ((uint)containerIndex >= MaxContainers)
                throw new ArgumentOutOfRangeException(nameof(containerIndex), containerIndex, $"Container index must be 0 to {MaxContainers - 1}.");
            if ((uint)slotIndex >= MaxSlots)
                throw new ArgumentOutOfRangeException(nameof(slotIndex), slotIndex, $"Slot index must be 0 to {MaxSlots - 1}.");
            ContainerIndex = containerIndex;
            SlotIndex = slotIndex;
        }

        /// <summary>The stat source for the item in this slot.</summary>
        public StatSource ToStatSource() => new StatSource(StatSourceKind.Item, (ContainerIndex << 16) | SlotIndex);

        /// <summary>The slot an item stat source stands for; false for any other kind or a negative id.</summary>
        public static bool TryFromStatSource(StatSource source, out SlotRef slot)
        {
            if (source.Kind != StatSourceKind.Item || source.Id < 0)
            {
                slot = default;
                return false;
            }
            slot = new SlotRef(source.Id >> 16, source.Id & 0xFFFF);
            return true;
        }

        public bool Equals(SlotRef other) => ContainerIndex == other.ContainerIndex && SlotIndex == other.SlotIndex;
        public override bool Equals(object obj) => obj is SlotRef other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ContainerIndex, SlotIndex);
        public static bool operator ==(SlotRef a, SlotRef b) => a.Equals(b);
        public static bool operator !=(SlotRef a, SlotRef b) => !a.Equals(b);

        /// <summary>Indices only; <see cref="ContainerRegistry.Describe"/> gives "equipment/ring_1".</summary>
        public override string ToString() => $"{ContainerIndex}/{SlotIndex}";
    }
}
