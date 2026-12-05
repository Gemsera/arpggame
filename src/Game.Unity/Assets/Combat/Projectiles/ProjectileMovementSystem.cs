using Game.Core.Combat;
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
    /// Server: flies every projectile in a straight line at its speed (<see cref="ProjectileMath.Step"/>) and checks the
    /// whole step against the bodies of the other side (<see cref="GroundCollision.SweepCircle"/>), so fast projectiles
    /// can't pass through a body between ticks. The first body touched along the step is hit: the projectile queues a
    /// <see cref="HitRequest"/> with its snapshot and is removed. No piercing or chaining yet, so a projectile never hits
    /// the same target twice. A projectile that hits nothing is removed once it has flown its maximum distance; netcode
    /// then removes it on clients too. Height (y) is kept; bodies are circles on the ground.
    /// </summary>
    [BurstCompile]
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(SkillReleaseSystem))] // a projectile released this tick starts its first snapshot at the caster
    public partial struct ProjectileMovementSystem : ISystem
    {
        private struct BodyPoint
        {
            public Entity Entity;
            public GroundVector Position;
            public float Radius;
            public CombatSideKind Side;
        }

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<Projectile>();
            state.RequireForUpdate<CombatQueues>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            float deltaTime = SystemAPI.Time.DeltaTime;

            // Everything alive that can be hit.
            var bodies = new NativeList<BodyPoint>(32, Allocator.Temp);
            foreach (var (body, side, life, bodyTransform, bodyEntity) in SystemAPI
                         .Query<RefRO<Body>, RefRO<CombatSide>, RefRO<CombatLife>, RefRO<LocalTransform>>().WithEntityAccess())
            {
                if (life.ValueRO.Life.IsDead)
                    continue;
                bodies.Add(new BodyPoint
                {
                    Entity = bodyEntity,
                    Position = GroundConvert.ToGround(bodyTransform.ValueRO.Position),
                    Radius = body.ValueRO.Radius,
                    Side = side.ValueRO.Value,
                });
            }

            DynamicBuffer<HitRequest> requests = SystemAPI.GetSingletonBuffer<HitRequest>();
            var ecb = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (projectile, transform, entity) in SystemAPI
                         .Query<RefRW<Projectile>, RefRW<LocalTransform>>().WithEntityAccess())
            {
                Projectile p = projectile.ValueRO;
                float3 position = transform.ValueRO.Position;
                GroundVector start = GroundConvert.ToGround(position);
                ProjectileStep step = ProjectileMath.Step(start, GroundConvert.ToGround(p.Direction), p.Speed,
                                                          p.RemainingDistance, deltaTime);

                // The first body of the other side touched along this step (ties to the lower entity index).
                int hitSlot = -1;
                float hitT = 0f;
                for (int i = 0; i < bodies.Length; i++)
                {
                    BodyPoint b = bodies[i];
                    if (!CombatSide.AreEnemies(p.Side, b.Side))
                        continue;
                    if (!GroundCollision.SweepCircle(start, step.Position, p.Radius, b.Position, b.Radius, out float t))
                        continue;
                    if (hitSlot < 0 || t < hitT || (t == hitT && b.Entity.Index < bodies[hitSlot].Entity.Index))
                    {
                        hitSlot = i;
                        hitT = t;
                    }
                }

                if (hitSlot >= 0)
                {
                    GroundVector contact = start + (step.Position - start) * hitT;
                    float3 contactPosition = GroundConvert.ToFloat3(contact, position.y);
                    transform.ValueRW.Position = contactPosition;
                    if (p.HasHit)
                    {
                        requests.Add(new HitRequest
                        {
                            Attacker = p.Owner,
                            Target = bodies[hitSlot].Entity,
                            Hit = p.Hit,
                            SkillIndex = p.SkillIndex,
                            Position = contactPosition,
                        });
                    }
                    ecb.DestroyEntity(entity);
                    continue;
                }

                transform.ValueRW.Position = GroundConvert.ToFloat3(step.Position, position.y);
                projectile.ValueRW.RemainingDistance = step.Remaining;
                if (step.Expired)
                    ecb.DestroyEntity(entity);
            }

            ecb.Playback(state.EntityManager);
            ecb.Dispose();
            bodies.Dispose();
        }
    }
}
