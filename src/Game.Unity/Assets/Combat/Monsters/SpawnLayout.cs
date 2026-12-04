using System;
using Unity.Mathematics;

namespace Game.Combat
{
    /// <summary>Where spawned monsters stand. No randomness, so spawning uses none of the server's random streams.</summary>
    public static class SpawnLayout
    {
        /// <summary>
        /// Position <paramref name="index"/> of <paramref name="count"/> spread evenly on a ring around
        /// <paramref name="center"/> on the ground plane, the first one on the +z side, going clockwise seen from above
        /// (+z, then +x). One monster, or a radius of 0, stands on the center. The center's height is kept.
        /// </summary>
        public static float3 Ring(float3 center, int count, float radius, int index)
        {
            if (count < 1)
                throw new ArgumentOutOfRangeException(nameof(count), count, "At least one position.");
            if (index < 0 || index >= count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"Index must be 0 to {count - 1}.");
            if (!(radius >= 0f) || float.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "Radius must be a finite number, 0 or more.");

            if (count == 1 || radius == 0f)
                return center;

            float angle = 2f * math.PI * index / count;
            math.sincos(angle, out float sin, out float cos);
            return center + new float3(sin * radius, 0f, cos * radius);
        }
    }
}
