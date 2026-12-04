using Game.Core.Movement;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Game.Combat
{
    /// <summary>
    /// Server: moves monsters by their <see cref="MonsterMoveIntent"/> at their <see cref="MoveSpeed"/>, with the same
    /// <see cref="GroundMotion.Step"/> players use. Monsters aren't predicted: clients interpolate the replicated
    /// transform. Height (y) is kept. No collision yet, so monsters can overlap each other and the player.
    /// </summary>
    [BurstCompile]
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(MonsterAISystem))]
    public partial struct MonsterMovementSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<MonsterTag>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            float deltaTime = SystemAPI.Time.DeltaTime;
            foreach (var (transform, intent, speed) in SystemAPI
                         .Query<RefRW<LocalTransform>, RefRO<MonsterMoveIntent>, RefRO<MoveSpeed>>()
                         .WithAll<MonsterTag>())
            {
                float3 position = transform.ValueRO.Position;
                GroundVector next = GroundMotion.Step(GroundConvert.ToGround(position), intent.ValueRO.Value,
                                                      speed.ValueRO.Value, deltaTime);
                transform.ValueRW.Position = GroundConvert.ToFloat3(next, position.y);
            }
        }
    }
}
