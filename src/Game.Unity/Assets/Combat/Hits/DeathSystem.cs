using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Monsters;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using Unity.Transforms;
using Monster = Game.Core.Monsters.Monster;

namespace Game.Combat
{
    /// <summary>
    /// Server: acts on this tick's killing hits (<see cref="HitEvent.Killed"/>). Each death becomes a
    /// <see cref="DeathEvent"/> carrying what the client needs after the entity is gone: position, facing,
    /// <see cref="DeathInfo"/> and the gib set. Then:
    /// <list type="bullet">
    /// <item>a monster is removed at once (its Game.Core monster is dropped through <see cref="MonsterLink"/>); its
    /// death event carries its level and rarity, so <see cref="GroundItemSystem"/> can roll its loot;</item>
    /// <item>a player stays, dead: its skill use is cancelled, <see cref="Health.IsDead"/> stops movement and skills on
    /// both sides, monsters stop targeting it, its <see cref="PlayerDeathClock"/> records the server tick, and
    /// <see cref="PlayerRespawnSystem"/> brings it back after the combat rules' respawn delay.</item>
    /// </list>
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(HitResolutionSystem))]
    public sealed partial class DeathSystem : SystemBase
    {
        private readonly List<HitEvent> _kills = new List<HitEvent>();

        protected override void OnCreate()
        {
            RequireForUpdate<CombatQueues>();
            RequireForUpdate<NetworkTime>();
        }

        protected override void OnUpdate()
        {
            // Copy the kills first: the changes below (removing entities, setting the death clock) would invalidate the buffer.
            _kills.Clear();
            DynamicBuffer<HitEvent> hits = SystemAPI.GetSingletonBuffer<HitEvent>();
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].Killed)
                    _kills.Add(hits[i]);
            }
            if (_kills.Count == 0)
                return;

            GameData data = GameDataSystem.Get(World);
            NetworkTick now = SystemAPI.GetSingleton<NetworkTime>().ServerTick;
            MonsterSystem monsters = World.GetExistingSystemManaged<MonsterSystem>();

            foreach (HitEvent kill in _kills)
            {
                Entity target = kill.Target;
                if (!EntityManager.Exists(target) || !EntityManager.HasComponent<LocalTransform>(target))
                    continue;

                LocalTransform transform = EntityManager.GetComponentData<LocalTransform>(target);
                bool isPlayer = EntityManager.HasComponent<Player>(target);
                var death = new DeathEvent
                {
                    Target = target,
                    Position = transform.Position,
                    Facing = FacingMath.Forward(transform.Rotation),
                    Death = kill.Death,
                    GibSet = GibSetOf(target, monsters, data),
                    IsPlayer = isPlayer,
                };
                if (!isPlayer && monsters != null && monsters.TryGetMonster(target, out Monster monster))
                {
                    death.DropsLoot = true;
                    death.LootLevel = monster.Level;
                    death.LootRarity = monster.Rarity;
                }
                SystemAPI.GetSingletonBuffer<DeathEvent>().Add(death);

                if (isPlayer)
                    KillPlayer(target, now);
                else if (EntityManager.HasComponent<MonsterTag>(target))
                    EntityManager.DestroyEntity(target);
            }
        }

        private void KillPlayer(Entity player, NetworkTick now)
        {
            if (EntityManager.HasComponent<SkillUse>(player))
                EntityManager.SetComponentData(player, new SkillUse()); // a dead player's use in progress ends unreleased
            if (EntityManager.HasComponent<PlayerDeathClock>(player))
            {
                // 0 means alive, so a (theoretical) serialized tick of 0 is nudged to 1.
                uint tick = now.IsValid && now.SerializedData != 0 ? now.SerializedData : 1u;
                EntityManager.SetComponentData(player, new PlayerDeathClock { DeathTick = tick });
            }
        }

        /// <summary>A monster's gib set id; empty (the table's default) for players and monsters that don't name one.</summary>
        private static FixedString32Bytes GibSetOf(Entity entity, MonsterSystem monsters, GameData data)
        {
            var id = new FixedString32Bytes();
            if (monsters == null || data == null || !monsters.TryGetMonster(entity, out Monster monster))
                return id;
            int gibSet = monster.Definition.GibSet;
            if (gibSet >= 0 && gibSet < data.DeathEffects.GibSets.Count)
                id.CopyFromTruncated(data.DeathEffects.GibSets[gibSet]);
            return id;
        }
    }
}
