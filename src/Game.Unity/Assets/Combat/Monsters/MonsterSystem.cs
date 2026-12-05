using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Monsters;
using Game.Core.Movement;
using Game.Core.Skills;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using Monster = Game.Core.Monsters.Monster;

namespace Game.Combat
{
    /// <summary>
    /// Server: spawns monsters from the <see cref="MonsterSpawnPoint"/>s and keeps each monster entity's Game.Core
    /// <see cref="Monster"/> in a <see cref="MonsterRoster{TKey}"/> keyed by the entity. Monsters are plain C# objects and
    /// Unity 6.6 deprecates managed components, so they live here, in a managed system. Every frame it:
    /// <list type="number">
    /// <item>drops the monsters of entities that were destroyed (their <see cref="MonsterLink"/> is left);</item>
    /// <item>spawns each spawn point once, when the game data is there;</item>
    /// <item>for every monster that's new or whose Version changed, writes <see cref="MoveSpeed"/> from movement_speed
    /// and the <see cref="MonsterBrain"/> numbers (aggro radius, leash, approach distance, reach), keeping its target,
    /// and <see cref="SkillTiming"/> and <see cref="SkillHit"/> from its first skill, compiled, and its fight numbers
    /// (<see cref="CombatBake"/>: defences, body, life and plate maximums).</item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// Runs in SimulationSystemGroup before <see cref="MonsterAISystem"/>. In host mode tools may read a server monster
    /// through <see cref="TryGetMonster"/>.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(MonsterAISystem))]
    public sealed partial class MonsterSystem : SystemBase
    {
        private struct PendingSpawnPoint
        {
            public Entity Entity;
            public MonsterSpawnPoint Point;
        }

        private readonly MonsterRoster<Entity> _roster = new MonsterRoster<Entity>();
        private readonly List<KeyValuePair<Entity, Monster>> _changed = new List<KeyValuePair<Entity, Monster>>();
        private readonly List<PendingSpawnPoint> _pending = new List<PendingSpawnPoint>();
        private GameData _indicesData;
        private CombatStatIndices _indices;
        private bool _reportedNoData;
        private readonly HashSet<string> _reportedUnusable = new HashSet<string>();

        /// <summary>A monster entity's Game.Core monster; false if it has none.</summary>
        public bool TryGetMonster(Entity entity, out Monster monster) => _roster.TryGet(entity, out monster);

        public int MonsterCount => _roster.Count;

        protected override void OnUpdate()
        {
            DropDestroyedMonsters();

            GameData data = GameDataSystem.Get(World);
            if (data == null)
            {
                ReportNoDataOnce();
                return;
            }
            if (!ReferenceEquals(data, _indicesData))
            {
                _indices = CombatStatIndices.Create(data.Stats);
                _indicesData = data;
            }

            SpawnPending(data);
            SyncChanged(data.CombatRules.MonsterAI, data.CombatRules.SkillUse, data.CombatRules.Bodies);
        }

        private void DropDestroyedMonsters()
        {
            EntityQuery destroyed = SystemAPI.QueryBuilder().WithAll<MonsterLink>().WithNone<MonsterTag>().Build();
            if (destroyed.IsEmpty)
                return;

            NativeArray<Entity> entities = destroyed.ToEntityArray(Allocator.Temp);
            foreach (Entity entity in entities)
                _roster.Remove(entity);
            EntityManager.RemoveComponent<MonsterLink>(entities);
            entities.Dispose();
        }

        private void ReportNoDataOnce()
        {
            if (_reportedNoData)
                return;
            if (SystemAPI.QueryBuilder().WithAll<MonsterSpawnPoint>().WithNone<MonsterSpawnPointDone>().Build().IsEmpty)
                return;
            Debug.LogError("[Combat] Server: no monsters spawned: the server has no game data.");
            _reportedNoData = true;
        }

        private void SpawnPending(GameData data)
        {
            _pending.Clear();
            foreach (var (point, entity) in SystemAPI.Query<RefRO<MonsterSpawnPoint>>().WithNone<MonsterSpawnPointDone>().WithEntityAccess())
                _pending.Add(new PendingSpawnPoint { Entity = entity, Point = point.ValueRO });
            if (_pending.Count == 0)
                return;

            // Structural changes (instantiating, adding components) happen after the query, never inside it.
            foreach (PendingSpawnPoint pending in _pending)
            {
                EntityManager.AddComponent<MonsterSpawnPointDone>(pending.Entity);
                Spawn(data, pending.Point);
            }
        }

        private void Spawn(GameData data, in MonsterSpawnPoint point)
        {
            string pointName = point.Name.ToString();
            string monsterId = point.MonsterId.ToString();

            if (point.Prefab == Entity.Null || !EntityManager.HasComponent<LocalTransform>(point.Prefab)
                                            || !EntityManager.HasComponent<MonsterTag>(point.Prefab))
            {
                Debug.LogError($"[Combat] Server: spawn point '{pointName}' spawns nothing: its monster prefab is missing or " +
                               "not set up (it needs a Ghost Authoring Component and Monster Authoring).");
                return;
            }
            if (point.Count < 1)
            {
                Debug.LogError($"[Combat] Server: spawn point '{pointName}' spawns nothing: its count is {point.Count}.");
                return;
            }
            if (!(point.Radius >= 0f) || float.IsInfinity(point.Radius))
            {
                Debug.LogError($"[Combat] Server: spawn point '{pointName}' spawns nothing: its radius is {point.Radius}.");
                return;
            }

            // Check the id, level and rarity by making the first monster: Monster's constructor says what's wrong.
            Monster first;
            try
            {
                first = new Monster(data, monsterId, point.Level, point.Rarity);
            }
            catch (ArgumentException e)
            {
                Debug.LogError($"[Combat] Server: spawn point '{pointName}' spawns nothing: {FirstLine(e.Message)}");
                return;
            }

            LocalTransform prefabTransform = EntityManager.GetComponentData<LocalTransform>(point.Prefab);
            for (int i = 0; i < point.Count; i++)
            {
                Monster monster = i == 0 ? first : new Monster(data, monsterId, point.Level, point.Rarity);

                Entity entity = EntityManager.Instantiate(point.Prefab);
                LocalTransform transform = prefabTransform;
                transform.Position = SpawnLayout.Ring(point.Position, point.Count, point.Radius, i);
                EntityManager.SetComponentData(entity, transform);
                EntityManager.AddComponent<MonsterLink>(entity);
                _roster.Add(entity, monster);
            }

            Debug.Log($"[Combat] Server: spawned {point.Count} {monsterId} (level {point.Level}, {point.Rarity}) " +
                      $"at spawn point '{pointName}'.");
        }

        private void SyncChanged(in MonsterAIRules rules, in SkillUseRules skillUse, in BodyRules bodies)
        {
            _roster.CollectChanged(_changed);
            foreach (KeyValuePair<Entity, Monster> pair in _changed)
            {
                Entity entity = pair.Key;
                if (!EntityManager.HasComponent<MonsterBrain>(entity))
                    continue; // destroyed this frame; dropped next frame

                Monster monster = pair.Value;
                MonsterDefinition definition = monster.Definition;
                double reach = MonsterAI.Reach(definition);

                EntityManager.SetComponentData(entity, new MoveSpeed { Value = GroundMotion.SpeedFrom(monster.Stats, _indices) });

                MonsterBrain brain = EntityManager.GetComponentData<MonsterBrain>(entity);
                brain.AggroRadius = ToFloat(definition.AggroRadius);
                brain.LeashRadius = ToFloat(MonsterAI.LeashRadius(definition, rules));
                brain.ApproachDistance = ToFloat(MonsterAI.ApproachDistance(reach, rules));
                brain.Reach = ToFloat(reach);
                EntityManager.SetComponentData(entity, brain);

                CompiledSkill skill = definition.Skills.Count > 0 ? monster.GetCompiledSkill(definition.Skills[0].Skill.Id) : null;
                EntityManager.SetComponentData(entity, SkillTiming.From(skill, skillUse));
                EntityManager.SetComponentData(entity, SkillHit.From(skill));
                CombatBake.Apply(EntityManager, entity, monster.Stats, _indices, (float)bodies.RadiusOr(definition.BodyRadius));
                if (skill != null && !skill.Usable && _reportedUnusable.Add(definition.Id + "/" + skill.Skill.Id))
                    Debug.LogWarning($"[Combat] Server: {definition.Id}'s {skill.Skill.Id} can't be used ({skill.UnusableReason}).");
            }
        }

        private static float ToFloat(double value)
        {
            float f = (float)value;
            return math.isfinite(f) && f > 0f ? f : 0f;
        }

        // ArgumentException messages end with "(Parameter 'x')" on a second line; the first line says it all.
        private static string FirstLine(string message)
        {
            int newline = message.IndexOfAny(new[] { '\r', '\n' });
            return newline < 0 ? message : message.Substring(0, newline);
        }
    }
}
