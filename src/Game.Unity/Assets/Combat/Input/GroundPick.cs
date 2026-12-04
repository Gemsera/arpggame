using Unity.Mathematics;

namespace Game.Combat
{
    /// <summary>Where a ray (the mouse's, from the camera) meets the ground plane.</summary>
    public static class GroundPick
    {
        /// <summary>
        /// The point where the ray from <paramref name="origin"/> along <paramref name="direction"/> meets the horizontal
        /// plane at height <paramref name="planeY"/>. False when the ray is parallel to the plane, points away from it,
        /// or isn't finite.
        /// </summary>
        public static bool TryIntersect(float3 origin, float3 direction, float planeY, out float3 point)
        {
            point = float3.zero;
            if (!math.all(math.isfinite(origin)) || !math.all(math.isfinite(direction)) || !math.isfinite(planeY))
                return false;
            if (math.abs(direction.y) < 1e-6f)
                return false;

            float t = (planeY - origin.y) / direction.y;
            if (!(t >= 0f) || !math.isfinite(t))
                return false;

            point = origin + direction * t;
            point.y = planeY;
            return true;
        }
    }
}
