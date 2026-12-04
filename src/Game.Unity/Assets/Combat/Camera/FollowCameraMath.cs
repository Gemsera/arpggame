using Unity.Mathematics;

namespace Game.Combat
{
    /// <summary>A camera position and rotation.</summary>
    public readonly struct CameraPose
    {
        public readonly float3 Position;
        public readonly quaternion Rotation;

        public CameraPose(float3 position, quaternion rotation)
        {
            Position = position;
            Rotation = rotation;
        }
    }

    /// <summary>Where a follow camera sits for a look-at point, pitch, yaw and distance.</summary>
    public static class FollowCameraMath
    {
        /// <param name="lookAt">The point the camera looks at.</param>
        /// <param name="pitchDegrees">Downward tilt: 0 looks level, 90 straight down.</param>
        /// <param name="yawDegrees">Rotation around world up: 0 looks along +z.</param>
        /// <param name="distance">How far back from <paramref name="lookAt"/> along the view direction.</param>
        public static CameraPose Pose(float3 lookAt, float pitchDegrees, float yawDegrees, float distance)
        {
            // Same order as a Transform's Euler angles (ZXY): pitch around x, then yaw around world up.
            quaternion rotation = quaternion.Euler(math.radians(pitchDegrees), math.radians(yawDegrees), 0f);
            float3 forward = math.mul(rotation, new float3(0f, 0f, 1f));
            return new CameraPose(lookAt - forward * distance, rotation);
        }
    }
}
