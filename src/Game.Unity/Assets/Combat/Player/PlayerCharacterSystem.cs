using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Characters;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Movement;
using Game.Core.Skills;
using Game.Core.Stats;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Server: each player entity's <see cref="Character"/>, in a <see cref="CharacterRoster{TKey}"/> keyed by the
    /// player entity (NetworkIds are reused after a disconnect; entities aren't). Characters are plain C# objects and
    /// Unity 6.6 deprecates managed components, so they live here, in a managed system. Every frame it:
    /// <list type="number">
    /// <item>drops the characters of players that were destroyed (their <see cref="PlayerCharacterLink"/> is left);</item>
    /// <item>makes a character for each new player (the spawner's default class, level and skill);</item>
    /// <item>for every character whose Version changed, writes <see cref="MoveSpeed"/> from movement_speed and
    /// <see cref="SkillTiming"/> and <see cref="SkillHit"/> from its first skill, compiled, and its fight numbers
    /// (<see cref="CombatBake"/>: defences, body, life and plate maximums), and <see cref="OwnerAttributes"/> (level and
    /// compiled strength, dexterity and intelligence) for the owner's inventory UI.</item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// Runs after <see cref="GoInGameServerSystem"/>, in SimulationSystemGroup after the predicted simulation (see the
    /// remark there), so a speed change applies from the next tick. In host mode the dev sheet may read a server
    /// character through <see cref="TryGetCharacter"/>.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(GoInGameServerSystem))]
    public sealed partial class PlayerCharacterSystem : SystemBase
    {
        private readonly CharacterRoster<Entity> _roster = new CharacterRoster<Entity>();
        private readonly List<KeyValuePair<Entity, Character>> _changed = new List<KeyValuePair<Entity, Character>>();
        private readonly List<Entity> _newPlayers = new List<Entity>();
        private readonly HashSet<Entity> _justSpawned = new HashSet<Entity>();
        private GameData _indicesData;
        private CombatStatIndices _indices;
        private float _bodyRadius;

        /// <summary>A player entity's character; false if it has none (not a player, or not set up yet).</summary>
        public bool TryGetCharacter(Entity player, out Character character) => _roster.TryGet(player, out character);

        public int CharacterCount => _roster.Count;

        protected override void OnUpdate()
        {
            var ecb = new EntityCommandBuffer(Allocator.Temp);

            DropDestroyedPlayers(ecb);

            GameData data = GameDataSystem.Get(World);
            if (data != null)
            {
                if (!ReferenceEquals(data, _indicesData))
                {
                    _indices = CombatStatIndices.Create(data.Stats);
                    _bodyRadius = (float)data.CombatRules.Bodies.RadiusOr(data.CharacterBodyRadius);
                    _indicesData = data;
                }
                AddNewPlayers(data, ecb);
                SyncChanged(data.CombatRules.SkillUse);
            }

            ecb.Playback(EntityManager);
            ecb.Dispose();
        }

        private void DropDestroyedPlayers(EntityCommandBuffer ecb)
        {
            foreach (var (link, entity) in SystemAPI.Query<RefRO<PlayerCharacterLink>>().WithNone<Player>().WithEntityAccess())
            {
                _roster.Remove(entity);
                _justSpawned.Remove(entity);
                ecb.RemoveComponent<PlayerCharacterLink>(entity);
                Debug.Log($"[Combat] Server: player of NetworkId {link.ValueRO.NetworkId} despawned.");
            }
        }

        private void AddNewPlayers(GameData data, EntityCommandBuffer ecb)
        {
            _newPlayers.Clear();
            foreach (var (link, entity) in SystemAPI.Query<RefRO<PlayerCharacterLink>>().WithAll<Player>().WithEntityAccess())
            {
                if (!_roster.Contains(entity))
                    _newPlayers.Add(entity);
            }
            if (_newPlayers.Count == 0)
                return;

            PlayerSpawner spawner;
            if (!SystemAPI.TryGetSingleton(out spawner))
                spawner = new PlayerSpawner { Level = 1 };

            foreach (Entity player in _newPlayers)
            {
                int networkId = EntityManager.GetComponentData<PlayerCharacterLink>(player).NetworkId;

                int classIndex = DefaultCharacterClass.Resolve(data.CharacterClasses, spawner.DefaultClassId.ToString(), out string error);
                if (error != null)
                    Debug.LogError($"[Combat] Server: {error}");
                if (classIndex < 0)
                {
                    Debug.LogError($"[Combat] Server: removing the player of NetworkId {networkId}: it can't have a character.");
                    ecb.DestroyEntity(player);
                    continue;
                }

                int level = spawner.Level;
                if (level < 1)
                {
                    Debug.LogError($"[Combat] Server: the Player Spawner's level is {level}; using 1.");
                    level = 1;
                }

                var character = new Character(data, data.CharacterClasses[classIndex].Id, level);
                GiveDefaultSkill(character, spawner);
                _roster.Add(player, character);
                _justSpawned.Add(player);
            }
        }

        private static void GiveDefaultSkill(Character character, in PlayerSpawner spawner)
        {
            string skillId = spawner.DefaultSkillId.ToString();
            if (string.IsNullOrWhiteSpace(skillId))
            {
                Debug.LogWarning("[Combat] Server: the Player Spawner has no Default Skill Id; the player has no skill.");
                return;
            }
            try
            {
                character.SetSkill(skillId, spawner.SkillLevel);
            }
            catch (ArgumentException e) // unknown skill, or a level it doesn't have
            {
                Debug.LogError($"[Combat] Server: the player gets no skill: {FirstLine(e.Message)}");
            }
        }

        private void SyncChanged(in SkillUseRules skillUse)
        {
            _roster.CollectChanged(_changed);
            foreach (KeyValuePair<Entity, Character> pair in _changed)
            {
                Entity player = pair.Key;
                if (!EntityManager.HasComponent<MoveSpeed>(player))
                    continue; // destroyed this frame; dropped next frame

                Character character = pair.Value;
                float speed = GroundMotion.SpeedFrom(character.Stats, _indices);
                EntityManager.SetComponentData(player, new MoveSpeed { Value = speed });

                CompiledSkill skill = character.Skills.Count > 0 ? character.GetCompiledSkill(character.Skills[0].Skill.Id) : null;
                EntityManager.SetComponentData(player, SkillTiming.From(skill, skillUse));
                EntityManager.SetComponentData(player, SkillHit.From(skill));
                CombatBake.Apply(EntityManager, player, character.Stats, _indices, _bodyRadius);
                if (EntityManager.HasComponent<OwnerAttributes>(player))
                    EntityManager.SetComponentData(player, AttributesOf(character));
                if (skill != null && !skill.Usable)
                    Debug.LogWarning($"[Combat] Server: the player's {skill.Skill.Id} can't be used ({skill.UnusableReason}).");

                if (_justSpawned.Remove(player))
                {
                    int networkId = EntityManager.GetComponentData<PlayerCharacterLink>(player).NetworkId;
                    Debug.Log($"[Combat] Server: spawned player for NetworkId {networkId} " +
                              $"(class {character.ClassId}, level {character.Level}, " +
                              $"speed {speed.ToString("0.00", CultureInfo.InvariantCulture)}, " +
                              $"skill {(skill != null ? $"{skill.Skill.Id} {skill.Level}" : "none")}).");
                }
            }
        }

        /// <summary>The character's level and compiled attributes (already rounded down per stat); 0 for a missing stat.</summary>
        private static OwnerAttributes AttributesOf(Character character)
        {
            CompiledStats stats = character.Stats;
            return new OwnerAttributes
            {
                Level = character.Level,
                Strength = Attribute(stats, RequirementResolver.StrengthStat),
                Dexterity = Attribute(stats, RequirementResolver.DexterityStat),
                Intelligence = Attribute(stats, RequirementResolver.IntelligenceStat),
            };
        }

        private static int Attribute(CompiledStats stats, string statId)
            => stats.Registry.TryGetIndex(statId, out int index) ? (int)Math.Floor(stats[index]) : 0;

        // ArgumentException messages end with "(Parameter 'x')" on a second line; the first line says it all.
        private static string FirstLine(string message)
        {
            int newline = message.IndexOfAny(new[] { '\r', '\n' });
            return newline < 0 ? message : message.Substring(0, newline);
        }
    }
}
