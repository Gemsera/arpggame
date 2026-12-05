using Game.Core.Movement;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using Unity.Transforms;

namespace Game.Combat
{
    /// <summary>
    /// Moves players by their <see cref="PlayerCommand"/> at their <see cref="MoveSpeed"/>, on the ground plane, and turns
    /// them to face where they move. Runs in the predicted simulation on both sides: the server computes the real
    /// movement, the owning client predicts it (and re-runs it after rollbacks), both through
    /// <see cref="GroundMotion.Step"/>. A player using a skill doesn't move (<see cref="SkillUseSystem"/> runs first and
    /// faces the aim), and a dead player doesn't move (<see cref="Health.IsDead"/>, read the same way on both sides).
    /// Height (y) is kept. No collision yet.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(PredictedSimulationSystemGroup))]
    public partial struct PlayerMovementSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<Player>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            float deltaTime = SystemAPI.Time.DeltaTime;
            foreach (var (transform, input, speed, use, health) in SystemAPI
                         .Query<RefRW<LocalTransform>, RefRO<PlayerCommand>, RefRO<MoveSpeed>, RefRO<SkillUse>, RefRO<Health>>()
                         .WithAll<Simulate, Player>())
            {
                if (use.ValueRO.IsBusy || health.ValueRO.IsDead)
                    continue;

                float3 position = transform.ValueRO.Position;
                GroundVector next = GroundMotion.Step(
                    GroundConvert.ToGround(position), GroundConvert.ToIntent(input.ValueRO), speed.ValueRO.Value, deltaTime);
                float3 moved = GroundConvert.ToFloat3(next, position.y);
                transform.ValueRW.Position = moved;
                if (FacingMath.TryFace(moved.xz - position.xz, out quaternion facing))
                    transform.ValueRW.Rotation = facing;
            }
        }
    }
}
