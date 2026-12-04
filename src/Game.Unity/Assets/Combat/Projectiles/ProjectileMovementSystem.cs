using Game.Core.Movement;
using Game.Core.Skills;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Game.Combat
{
    /// <summary>
    /// Server: flies every projectile in a straight line at its speed (<see cref="ProjectileMath.Step"/>) and removes it
    /// once it has flown its maximum distance; netcode then removes it on clients too. Height (y) is kept. No hits yet
    /// (U5): projectiles pass through everything.
    /// </summary>
    [BurstCompile]
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(SkillReleaseSystem))] // a projectile released this tick starts its first snapshot at the caster
    public partial struct ProjectileMovementSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<Projectile>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            float deltaTime = SystemAPI.Time.DeltaTime;
            var ecb = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (projectile, transform, entity) in SystemAPI
                         .Query<RefRW<Projectile>, RefRW<LocalTransform>>().WithEntityAccess())
            {
                float3 position = transform.ValueRO.Position;
                ProjectileStep step = ProjectileMath.Step(GroundConvert.ToGround(position),
                                                          GroundConvert.ToGround(projectile.ValueRO.Direction),
                                                          projectile.ValueRO.Speed, projectile.ValueRO.RemainingDistance,
                                                          deltaTime);
                transform.ValueRW.Position = GroundConvert.ToFloat3(step.Position, position.y);
                projectile.ValueRW.RemainingDistance = step.Remaining;
                if (step.Expired)
                    ecb.DestroyEntity(entity);
            }

            ecb.Playback(state.EntityManager);
            ecb.Dispose();
        }
    }
}
