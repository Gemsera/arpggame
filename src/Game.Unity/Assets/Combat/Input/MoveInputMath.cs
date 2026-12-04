using Game.Core.Movement;
using Unity.Mathematics;

namespace Game.Combat
{
    /// <summary>
    /// Turns a stick or WASD vector into a movement intent, relative to the camera's yaw, so "up" on the stick
    /// (W) always moves toward the top of the screen whichever way the camera faces.
    /// </summary>
    public static class MoveInputMath
    {
        /// <summary>Sticks shorter than this (squared length) count as released.</summary>
        public const float MinLengthSquared = 1e-6f;

        /// <param name="stick">The Move action's value: x right, y up. Longer than 1 is clamped to 1.</param>
        /// <param name="cameraYawDegrees">The camera's rotation around world up; 0 looks along +z. Non-finite counts as 0.</param>
        /// <returns>
        /// The movement part of a <see cref="PlayerCommand"/>: a Direction intent in world space (x, z), or no intent for a
        /// released or non-finite stick. The skill fields are left empty for the caller.
        /// </returns>
        public static PlayerCommand FromStick(float2 stick, float cameraYawDegrees)
        {
            if (!math.all(math.isfinite(stick)))
                return default;

            float lengthSquared = math.lengthsq(stick);
            if (lengthSquared < MinLengthSquared)
                return default;
            if (lengthSquared > 1f)
                stick *= math.rsqrt(lengthSquared);

            float yaw = math.isfinite(cameraYawDegrees) ? math.radians(cameraYawDegrees) : 0f;
            math.sincos(yaw, out float sin, out float cos);

            // The camera's right is (cos, -sin) and its forward (sin, cos) on the ground (x, z).
            float2 world = new float2(stick.x * cos + stick.y * sin, stick.y * cos - stick.x * sin);
            return new PlayerCommand { Kind = MoveIntentKind.Direction, Value = world };
        }
    }
}
