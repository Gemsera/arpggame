using Unity.Mathematics;

namespace Game.Combat
{
    /// <summary>
    /// Turning on the ground plane: a rotation around world up that faces a ground direction (x, z). Facing +z is no
    /// rotation. Burst-compatible.
    /// </summary>
    public static class FacingMath
    {
        /// <summary>Directions shorter than this (squared) have no facing.</summary>
        public const float MinLengthSquared = 1e-8f;

        /// <summary>The rotation facing <paramref name="directionXZ"/>; false (and no rotation) for a zero or non-finite direction.</summary>
        public static bool TryFace(float2 directionXZ, out quaternion rotation)
        {
            if (!math.all(math.isfinite(directionXZ)) || math.lengthsq(directionXZ) < MinLengthSquared)
            {
                rotation = quaternion.identity;
                return false;
            }
            rotation = quaternion.RotateY(math.atan2(directionXZ.x, directionXZ.y));
            return true;
        }

        /// <summary>The rotation facing from <paramref name="position"/> toward a ground point; <paramref name="current"/> if they coincide.</summary>
        public static quaternion Toward(quaternion current, float3 position, float2 targetXZ)
            => TryFace(targetXZ - position.xz, out quaternion rotation) ? rotation : current;

        /// <summary>The ground direction (x, z) a rotation faces, length 1.</summary>
        public static float2 Forward(quaternion rotation)
        {
            float3 forward = math.mul(rotation, new float3(0f, 0f, 1f));
            float2 xz = forward.xz;
            return math.lengthsq(xz) < MinLengthSquared ? new float2(0f, 1f) : math.normalize(xz);
        }

        /// <summary><paramref name="direction"/> turned by <paramref name="degrees"/> around world up (positive turns from +z toward +x).</summary>
        public static float2 Turn(float2 direction, float degrees)
        {
            math.sincos(math.radians(degrees), out float sin, out float cos);
            return new float2(direction.x * cos + direction.y * sin, direction.y * cos - direction.x * sin);
        }
    }
}
