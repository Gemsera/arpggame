using Game.Core.Movement;
using Unity.Mathematics;

namespace Game.Combat
{
    /// <summary>
    /// Converts between Unity.Mathematics vectors and Game.Core's <see cref="GroundVector"/>. The ground plane is
    /// world x and z: a float3 keeps its y outside, a float2 holds (x, z). Burst-compatible.
    /// </summary>
    public static class GroundConvert
    {
        public static GroundVector ToGround(float3 position) => new GroundVector(position.x, position.z);

        /// <summary>A float2 holding (x, z), as <see cref="PlayerCommand.Value"/> and <see cref="PlayerCommand.AimPoint"/> do.</summary>
        public static GroundVector ToGround(float2 xz) => new GroundVector(xz.x, xz.y);

        public static float2 ToFloat2(GroundVector v) => new float2(v.X, v.Z);

        public static float3 ToFloat3(GroundVector v, float y) => new float3(v.X, y, v.Z);

        public static MoveIntent ToIntent(in PlayerCommand command) => new MoveIntent(command.Kind, ToGround(command.Value));
    }
}
