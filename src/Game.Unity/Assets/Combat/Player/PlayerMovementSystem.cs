using Game.Core.Movement;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using Unity.Transforms;

namespace Game.Combat
{
    /// <summary>
    /// Moves players by their <see cref="PlayerMoveInput"/> at their <see cref="MoveSpeed"/>, on the ground plane.
    /// Runs in the predicted simulation on both sides: the server computes the real movement, the owning client
    /// predicts it (and re-runs it after rollbacks), both through <see cref="GroundMotion.Step"/>. Height (y) is kept.
    /// No collision yet.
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
            foreach (var (transform, input, speed) in SystemAPI
                         .Query<RefRW<LocalTransform>, RefRO<PlayerMoveInput>, RefRO<MoveSpeed>>()
                         .WithAll<Simulate, Player>())
            {
                float3 position = transform.ValueRO.Position;
                GroundVector next = GroundMotion.Step(
                    GroundConvert.ToGround(position), GroundConvert.ToIntent(input.ValueRO), speed.ValueRO.Value, deltaTime);
                transform.ValueRW.Position = GroundConvert.ToFloat3(next, position.y);
            }
        }
    }
}
