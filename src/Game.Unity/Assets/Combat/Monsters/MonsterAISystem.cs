using Game.Core.Monsters;
using Game.Core.Movement;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Game.Combat
{
    /// <summary>
    /// Server: each tick, every monster keeps its target, drops it (the target is gone or beyond the leash), or looks for
    /// the closest player it can notice; then it decides where to walk (<see cref="MonsterAI.ChaseIntent"/>) and writes
    /// <see cref="MonsterMoveIntent"/>. Once it stands at its approach distance with the target in reach, it asks to use
    /// its skill (<see cref="MonsterSkillRequest"/>), aimed at where the target is now, so moving players can dodge.
    /// While a use is in progress it neither walks nor asks again. The decisions are Game.Core's
    /// <see cref="MonsterAI"/>; this system only gathers positions. No line of sight yet.
    /// </summary>
    [BurstCompile]
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial struct MonsterAISystem : ISystem
    {
        private struct PlayerPoint
        {
            public Entity Entity;
            public GroundVector Position;
        }

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<MonsterTag>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var players = new NativeList<PlayerPoint>(8, Allocator.Temp);
            // Living players only: a dead player is dropped as a target (it isn't found below) and can't be noticed.
            foreach (var (transform, life, entity) in SystemAPI.Query<RefRO<LocalTransform>, RefRO<CombatLife>>()
                         .WithAll<Player>().WithEntityAccess())
            {
                if (!life.ValueRO.Life.IsDead)
                    players.Add(new PlayerPoint { Entity = entity, Position = GroundConvert.ToGround(transform.ValueRO.Position) });
            }

            foreach (var (brain, intent, request, transform, use, timing) in SystemAPI
                         .Query<RefRW<MonsterBrain>, RefRW<MonsterMoveIntent>, RefRW<MonsterSkillRequest>,
                                RefRO<LocalTransform>, RefRO<SkillUse>, RefRO<SkillTiming>>()
                         .WithAll<MonsterTag>())
            {
                GroundVector self = GroundConvert.ToGround(transform.ValueRO.Position);
                ref MonsterBrain b = ref brain.ValueRW;

                // Keep the target, or drop it when it's gone or beyond the leash.
                int targetSlot = -1;
                if (b.Target != Entity.Null)
                {
                    targetSlot = Find(players, b.Target);
                    if (targetSlot < 0 || MonsterAI.ShouldDrop(self, players[targetSlot].Position, b.LeashRadius))
                    {
                        b.Target = Entity.Null;
                        targetSlot = -1;
                    }
                }

                // Idle: the closest player it can notice (ties go to the lower entity index).
                if (targetSlot < 0)
                {
                    bool hasBest = false;
                    float bestDistanceSquared = 0f;
                    int bestKey = 0;
                    for (int i = 0; i < players.Length; i++)
                    {
                        GroundVector candidate = players[i].Position;
                        if (!MonsterAI.CanNotice(self, candidate, b.AggroRadius))
                            continue;
                        float distanceSquared = (candidate - self).LengthSquared;
                        int key = players[i].Entity.Index;
                        if (MonsterAI.IsBetterTarget(distanceSquared, key, hasBest, bestDistanceSquared, bestKey))
                        {
                            hasBest = true;
                            bestDistanceSquared = distanceSquared;
                            bestKey = key;
                            targetSlot = i;
                        }
                    }
                    b.Target = targetSlot >= 0 ? players[targetSlot].Entity : Entity.Null;
                }

                request.ValueRW.Wants = false;
                if (targetSlot < 0 || use.ValueRO.IsBusy)
                {
                    intent.ValueRW.Value = MoveIntent.None;
                    continue;
                }

                GroundVector targetPosition = players[targetSlot].Position;
                MoveIntent chase = MonsterAI.ChaseIntent(self, targetPosition, b.ApproachDistance);
                intent.ValueRW.Value = chase;

                // Standing at the approach distance with the target in reach: use the skill at where the target is now.
                if (chase.Kind == MoveIntentKind.None && timing.ValueRO.CanUse
                                                      && MonsterAI.InReach(self, targetPosition, b.Reach))
                {
                    request.ValueRW.Wants = true;
                    request.ValueRW.Aim = GroundConvert.ToFloat2(targetPosition);
                }
            }

            players.Dispose();
        }

        private static int Find(NativeList<PlayerPoint> players, Entity entity)
        {
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i].Entity == entity)
                    return i;
            }
            return -1;
        }
    }
}
