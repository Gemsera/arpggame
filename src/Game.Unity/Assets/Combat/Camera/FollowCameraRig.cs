using Unity.Mathematics;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Put on the scene's camera. <see cref="FollowCameraSystem"/> moves it to follow the local player's ghost.
    /// Client-side presentation only. The settings can be changed in Play Mode; <see cref="Yaw"/> also makes
    /// movement input camera-relative (<see cref="PlayerInputSystem"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FollowCameraRig : MonoBehaviour
    {
        [Tooltip("Downward tilt in degrees: 0 looks level, 90 straight down.")]
        [SerializeField, Range(10f, 89f)] private float pitch = 45f;

        [Tooltip("Rotation around world up in degrees: 0 looks along +Z.")]
        [SerializeField] private float yaw;

        [Tooltip("Distance from the look-at point, in world units.")]
        [SerializeField, Min(1f)] private float distance = 20f;

        [Tooltip("The camera looks at this height above the player's origin.")]
        [SerializeField] private float lookAtHeight = 1f;

        /// <summary>The enabled rig, if any (the last one enabled when there are several).</summary>
        public static FollowCameraRig Active { get; private set; }

        public float Pitch => pitch;
        public float Yaw => yaw;
        public float Distance => distance;
        public float LookAtHeight => lookAtHeight;

        /// <summary>Places the camera for a player at <paramref name="playerPosition"/>.</summary>
        public void Follow(float3 playerPosition)
        {
            CameraPose pose = FollowCameraMath.Pose(playerPosition + new float3(0f, lookAtHeight, 0f), pitch, yaw, distance);
            transform.SetPositionAndRotation(pose.Position, pose.Rotation);
        }

        private void OnEnable()
        {
            if (Active != null && Active != this)
                Debug.LogWarning($"[Combat] More than one Follow Camera Rig is enabled; '{name}' takes over from '{Active.name}'.");
            Active = this;
        }

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }

        // With domain reload off, statics survive between play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlayMode() => Active = null;
    }
}
