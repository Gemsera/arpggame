using System.Globalization;
using Game.Core.Data;
using Game.Core.Monsters;
using Game.Core.Skills;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using Unity.Transforms;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Server: acts on skill releases marked by <see cref="SkillUseSystem"/> this tick, then clears the mark. For now a
    /// melee swing is drawn as a short-lived debug arc (range and arc from skill data) and a projectile release does
    /// nothing visible; U4b spawns projectiles here, and U5 adds hit tests (keeping the hit path in one place).
    /// Releases can be logged with <see cref="CombatDebugOptions"/>.
    /// </summary>
    /// <remarks>Runs in SimulationSystemGroup after the predicted simulation, in the same tick.</remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public sealed partial class SkillReleaseSystem : SystemBase
    {
        private const int ArcSegments = 12;
        private static readonly Color ArcColor = new Color(1f, 0.55f, 0.1f);

        protected override void OnCreate()
        {
            RequireForUpdate<SkillUse>();
        }

        protected override void OnUpdate()
        {
            GameData data = GameDataSystem.Get(World);
            bool log = CombatDebugOptions.LogSkillReleases;
            bool drawArcs = CombatDebugOptions.DrawMeleeArcs;
            float arcSeconds = CombatDebugOptions.MeleeArcSeconds;

            foreach (var (use, timing, transform, entity) in SystemAPI
                         .Query<RefRW<SkillUse>, RefRO<SkillTiming>, RefRO<LocalTransform>>().WithEntityAccess())
            {
                int releases = use.ValueRO.ReleasesThisTick;
                if (releases == 0)
                    continue;
                use.ValueRW.ReleasesThisTick = 0;

                float3 position = transform.ValueRO.Position;
                float2 direction = AimDirection(position, use.ValueRO.Aim, transform.ValueRO.Rotation);

                // Several releases in one tick (a skill faster than the tick) all share this tick's aim.
                for (int i = 0; i < releases; i++)
                {
                    if (timing.ValueRO.Delivery == SkillDelivery.Melee && drawArcs)
                        DrawArc(position, direction, timing.ValueRO.MeleeRange, timing.ValueRO.MeleeArcDegrees, arcSeconds);

                    if (log)
                    {
                        float2 aim = use.ValueRO.Aim;
                        Debug.Log($"[Combat] Server: {Describe(entity)} released {SkillName(data, timing.ValueRO.SkillIndex)} " +
                                  $"toward ({aim.x.ToString("0.0", CultureInfo.InvariantCulture)}, " +
                                  $"{aim.y.ToString("0.0", CultureInfo.InvariantCulture)}).");
                    }
                }
            }
        }

        private static float2 AimDirection(float3 position, float2 aim, quaternion rotation)
        {
            float2 toAim = aim - position.xz;
            return math.lengthsq(toAim) >= FacingMath.MinLengthSquared ? math.normalize(toAim) : FacingMath.Forward(rotation);
        }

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

        private string Describe(Entity entity)
        {
            if (EntityManager.HasComponent<Player>(entity) && EntityManager.HasComponent<GhostOwner>(entity))
                return $"player of NetworkId {EntityManager.GetComponentData<GhostOwner>(entity).NetworkId}";

            MonsterSystem monsters = World.GetExistingSystemManaged<MonsterSystem>();
            if (monsters != null && monsters.TryGetMonster(entity, out Monster monster))
                return $"{monster.Id} {entity}";
            return entity.ToString();
        }

        private static string SkillName(GameData data, int skillIndex)
            => data != null && skillIndex >= 0 && skillIndex < data.Skills.Count ? data.Skills[skillIndex].Id : "a skill";
    }
}
