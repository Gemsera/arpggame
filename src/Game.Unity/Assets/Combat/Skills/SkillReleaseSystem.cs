using System.Collections.Generic;
using System.Globalization;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Movement;
using Game.Core.Skills;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Server: acts on skill releases counted by <see cref="SkillUseSystem"/> this tick, then clears the count.
    /// <list type="bullet">
    /// <item>A projectile skill spawns a projectile (<see cref="ProjectilePrefab"/>) at the caster, flying toward the
    /// locked aim, scaled to the skill's radius, on the caster's side and carrying a snapshot of the caster's hit
    /// (<see cref="SkillHit"/>). <see cref="ProjectileMovementSystem"/> finds what it hits.</item>
    /// <item>A melee swing hits the bodies of the other side within its range (to their edge) and arc (any part of the
    /// body; <see cref="GroundCollision.InMeleeReach"/>), the closest first, up to the skill's max targets, with the
    /// caster's current hit; each becomes a <see cref="HitRequest"/>. The swing can also be drawn as a debug arc.</item>
    /// </list>
    /// Releases can be logged with <see cref="CombatDebugOptions"/>.
    /// </summary>
    /// <remarks>Runs in SimulationSystemGroup after the predicted simulation, in the same tick, before hits are resolved.</remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public sealed partial class SkillReleaseSystem : SystemBase
    {
        private const int ArcSegments = 12;
        private static readonly Color ArcColor = new Color(1f, 0.55f, 0.1f);

        private struct BodyInfo
        {
            public Entity Entity;
            public float3 Position;
            public float Radius;
            public CombatSideKind Side;
        }

        private readonly List<BodyInfo> _bodies = new List<BodyInfo>();
        private readonly List<TargetCandidate> _candidates = new List<TargetCandidate>();
        private bool _reportedNoPrefab;

        protected override void OnCreate()
        {
            RequireForUpdate<SkillUse>();
            RequireForUpdate<CombatQueues>();
        }

        protected override void OnUpdate()
        {
            GameData data = GameDataSystem.Get(World);
            bool log = CombatDebugOptions.LogSkillReleases;
            bool drawArcs = CombatDebugOptions.DrawMeleeArcs;
            float arcSeconds = CombatDebugOptions.MeleeArcSeconds;

            ProjectilePrefab prefabs;
            Entity projectilePrefab = Entity.Null;
            if (SystemAPI.TryGetSingleton(out prefabs))
                projectilePrefab = prefabs.Prefab;
            bool canSpawn = projectilePrefab != Entity.Null && EntityManager.HasComponent<Projectile>(projectilePrefab)
                                                            && EntityManager.HasComponent<LocalTransform>(projectilePrefab);
            LocalTransform prefabTransform = canSpawn
                ? EntityManager.GetComponentData<LocalTransform>(projectilePrefab)
                : LocalTransform.Identity;

            CollectBodies();
            DynamicBuffer<HitRequest> requests = SystemAPI.GetSingletonBuffer<HitRequest>();
            var ecb = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (use, timing, hit, side, transform, entity) in SystemAPI
                         .Query<RefRW<SkillUse>, RefRO<SkillTiming>, RefRO<SkillHit>, RefRO<CombatSide>, RefRO<LocalTransform>>()
                         .WithEntityAccess())
            {
                int releases = use.ValueRO.ReleasesThisTick;
                if (releases == 0)
                    continue;
                use.ValueRW.ReleasesThisTick = 0;

                float3 position = transform.ValueRO.Position;
                float2 direction = AimDirection(position, use.ValueRO.Aim, transform.ValueRO.Rotation);

                // Several releases in one tick (a skill faster than the tick) all share this tick's aim and, for now,
                // start from the same spot. Later: have SkillUseMath.Tick report when in the tick each release happened
                // and give each projectile a head start for the rest of the tick, so they spread along the path.
                for (int i = 0; i < releases; i++)
                {
                    if (timing.ValueRO.Delivery == SkillDelivery.Melee)
                    {
                        if (drawArcs)
                            DrawArc(position, direction, timing.ValueRO.MeleeRange, timing.ValueRO.MeleeArcDegrees, arcSeconds);
                        if (hit.ValueRO.HasHit)
                            Swing(requests, entity, side.ValueRO.Value, position, direction, timing.ValueRO, hit.ValueRO);
                    }
                    else if (timing.ValueRO.Delivery == SkillDelivery.Projectile)
                    {
                        if (canSpawn)
                            SpawnProjectile(ecb, projectilePrefab, prefabTransform, entity, side.ValueRO.Value, position,
                                            direction, timing.ValueRO, hit.ValueRO);
                        else
                            ReportNoPrefabOnce();
                    }

                    if (log)
                    {
                        float2 aim = use.ValueRO.Aim;
                        Debug.Log($"[Combat] Server: {CombatNames.Describe(World, entity)} released " +
                                  $"{SkillName(data, timing.ValueRO.SkillIndex)} toward " +
                                  $"({aim.x.ToString("0.0", CultureInfo.InvariantCulture)}, " +
                                  $"{aim.y.ToString("0.0", CultureInfo.InvariantCulture)}).");
                    }
                }
            }

            ecb.Playback(EntityManager);
            ecb.Dispose();
        }

        /// <summary>Everything alive that a swing could hit, with its position, radius and side.</summary>
        private void CollectBodies()
        {
            _bodies.Clear();
            foreach (var (body, side, life, transform, entity) in SystemAPI
                         .Query<RefRO<Body>, RefRO<CombatSide>, RefRO<CombatLife>, RefRO<LocalTransform>>().WithEntityAccess())
            {
                if (life.ValueRO.Life.IsDead)
                    continue;
                _bodies.Add(new BodyInfo
                {
                    Entity = entity,
                    Position = transform.ValueRO.Position,
                    Radius = body.ValueRO.Radius,
                    Side = side.ValueRO.Value,
                });
            }
        }

        /// <summary>A melee swing: the closest bodies of the other side in range and arc, up to the skill's max targets.</summary>
        private void Swing(DynamicBuffer<HitRequest> requests, Entity attacker, CombatSideKind attackerSide, float3 position,
                           float2 direction, in SkillTiming timing, in SkillHit hit)
        {
            GroundVector from = GroundConvert.ToGround(position);
            GroundVector facing = GroundConvert.ToGround(direction);

            _candidates.Clear();
            for (int i = 0; i < _bodies.Count; i++)
            {
                BodyInfo body = _bodies[i];
                if (!CombatSide.AreEnemies(attackerSide, body.Side))
                    continue;
                if (GroundCollision.InMeleeReach(from, facing, timing.MeleeRange, timing.MeleeArcDegrees,
                                                 GroundConvert.ToGround(body.Position), body.Radius, out float edgeDistance))
                    _candidates.Add(new TargetCandidate(body.Entity.Index, i, edgeDistance));
            }
            if (_candidates.Count == 0)
                return;

            GroundCollision.SelectClosest(_candidates, timing.MeleeMaxTargets);
            foreach (TargetCandidate candidate in _candidates)
            {
                BodyInfo body = _bodies[candidate.Index];
                requests.Add(new HitRequest
                {
                    Attacker = attacker,
                    Target = body.Entity,
                    Hit = hit.Hit,
                    SkillIndex = timing.SkillIndex,
                    Position = EdgeToward(body.Position, body.Radius, position),
                });
            }
        }

        /// <summary>The point on a body's edge facing <paramref name="from"/>, at the body's height: where a swing lands.</summary>
        private static float3 EdgeToward(float3 center, float radius, float3 from)
        {
            float2 toAttacker = from.xz - center.xz;
            if (math.lengthsq(toAttacker) < FacingMath.MinLengthSquared)
                return center;
            float2 edge = center.xz + math.normalize(toAttacker) * radius;
            return new float3(edge.x, center.y, edge.y);
        }

        private static void SpawnProjectile(EntityCommandBuffer ecb, Entity prefab, LocalTransform prefabTransform,
                                            Entity owner, CombatSideKind side, float3 position, float2 direction,
                                            in SkillTiming timing, in SkillHit hit)
        {
            Entity projectile = ecb.Instantiate(prefab);

            LocalTransform transform = prefabTransform;
            transform.Position = position;
            transform.Scale = timing.ProjectileRadius > 0f ? timing.ProjectileRadius * 2f : prefabTransform.Scale;
            if (FacingMath.TryFace(direction, out quaternion facing))
                transform.Rotation = facing;
            ecb.SetComponent(projectile, transform);

            ecb.SetComponent(projectile, new Projectile
            {
                Owner = owner,
                Side = side,
                SkillIndex = timing.SkillIndex,
                Direction = direction,
                Speed = timing.ProjectileSpeed,
                Radius = timing.ProjectileRadius,
                RemainingDistance = timing.ProjectileMaxDistance,
                Hit = hit.Hit,
                HasHit = hit.HasHit,
            });
        }

        private void ReportNoPrefabOnce()
        {
            if (_reportedNoPrefab)
                return;
            Debug.LogError("[Combat] Server: a projectile skill released, but there's no projectile prefab. Add Projectile " +
                           "Settings Authoring with a prefab to the combat subscene.");
            _reportedNoPrefab = true;
        }

        /// <summary>Toward the locked aim; the caster's facing when the aim is on top of it.</summary>
        private static float2 AimDirection(float3 position, float2 aim, quaternion rotation)
            => GroundConvert.ToFloat2(ProjectileMath.LaunchDirection(GroundConvert.ToGround(position),
                                                                    GroundConvert.ToGround(aim),
                                                                    GroundConvert.ToGround(FacingMath.Forward(rotation))));

        private static void DrawArc(float3 center, float2 direction, float range, float arcDegrees, float seconds)
        {
            if (!(range > 0f) || !(arcDegrees > 0f))
                return;

            float span = math.min(arcDegrees, 360f);
            float half = span * 0.5f;
            Vector3 previous = Point(center, FacingMath.Turn(direction, -half), range);
            if (span < 360f)
                Debug.DrawLine(center, previous, ArcColor, seconds);
            for (int i = 1; i <= ArcSegments; i++)
            {
                float degrees = -half + span * i / ArcSegments;
                Vector3 next = Point(center, FacingMath.Turn(direction, degrees), range);
                Debug.DrawLine(previous, next, ArcColor, seconds);
                previous = next;
            }
            if (span < 360f)
                Debug.DrawLine(center, previous, ArcColor, seconds);
        }

        private static Vector3 Point(float3 center, float2 direction, float range)
            => new Vector3(center.x + direction.x * range, center.y, center.z + direction.y * range);

        private static string SkillName(GameData data, int skillIndex)
            => data != null && skillIndex >= 0 && skillIndex < data.Skills.Count ? data.Skills[skillIndex].Id : "a skill";
    }
}
