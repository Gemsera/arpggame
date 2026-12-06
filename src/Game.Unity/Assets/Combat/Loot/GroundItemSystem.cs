using System.Collections.Generic;
using System.Text;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using Game.Core.Movement;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Server: turns this tick's monster deaths into loot on the ground. For each <see cref="DeathEvent"/> that drops
    /// loot, it rolls the pile (<see cref="LootPile.Roll"/>: the monster's level and rarity, plus
    /// <see cref="CombatDebugOptions.ExtraLootRolls"/>), with every seed and the pile's angle from
    /// <see cref="ServerRandom.Loot"/>, so loot never moves the combat rolls. Each item becomes a ground item ghost at its
    /// <see cref="DropScatter"/> spot, and the item itself goes in <see cref="Roster"/>.
    /// </summary>
    /// <remarks>
    /// Runs after <see cref="DeathSystem"/> (which writes the deaths) and before <see cref="CombatEventSystem"/> (which
    /// sends and clears them). Drops land at the dead monster's height; there is no ground or wall check yet.
    /// <see cref="SpawnAt"/> puts single items down for other systems (the dev console).
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(DeathSystem))]
    [UpdateBefore(typeof(CombatEventSystem))]
    public sealed partial class GroundItemSystem : SystemBase
    {
        private const double FallbackSpacing = 0.8; // only when the combat rules have no loot section

        private readonly List<DeathEvent> _drops = new List<DeathEvent>();
        private readonly StringBuilder _log = new StringBuilder();
        private bool _warnedNoPrefab;

        /// <summary>The item behind every ground item ghost.</summary>
        public GroundItemRoster Roster { get; } = new GroundItemRoster();

        /// <summary>
        /// Removes a ground item: its roster entry and its ghost, together. Everything that takes an item off the ground
        /// (pick-up in U7c) goes through here.
        /// </summary>
        public void Despawn(Entity groundItem)
        {
            Roster.Remove(groundItem);
            if (EntityManager.Exists(groundItem))
                EntityManager.DestroyEntity(groundItem);
        }

        /// <summary>
        /// Puts an item on the ground at a position, outside the death flow (the dev console's drop command). The item
        /// goes in the roster like any drop. False, with a reason, when there is no ground item prefab.
        /// </summary>
        public bool SpawnAt(Item item, float3 position, out string error)
        {
            if (item == null)
                throw new System.ArgumentNullException(nameof(item));
            if (!_prefabQuery.TryGetSingleton(out GroundItemPrefab prefab) || prefab.Prefab == Entity.Null)
            {
                error = "no ground item prefab (add Ground Item Settings Authoring to the combat subscene)";
                return false;
            }
            Spawn(prefab.Prefab, position, item);
            error = null;
            return true;
        }

        private EntityQuery _prefabQuery;

        protected override void OnCreate()
        {
            _prefabQuery = GetEntityQuery(ComponentType.ReadOnly<GroundItemPrefab>());
            RequireForUpdate<CombatQueues>();
            RequireForUpdate<ServerRandom>();
        }

        protected override void OnDestroy()
        {
            Roster.Clear();
        }

        protected override void OnUpdate()
        {
            // Copy first: spawning ghosts is a structural change and would invalidate the buffer.
            _drops.Clear();
            DynamicBuffer<DeathEvent> deaths = SystemAPI.GetSingletonBuffer<DeathEvent>(true);
            for (int i = 0; i < deaths.Length; i++)
            {
                if (deaths[i].DropsLoot)
                    _drops.Add(deaths[i]);
            }
            if (_drops.Count == 0)
                return;

            GameData data = GameDataSystem.Get(World);
            if (data == null || data.DropRates.IsEmpty || data.ItemBases.Count == 0)
                return;
            if (!SystemAPI.TryGetSingleton(out GroundItemPrefab prefab) || prefab.Prefab == Entity.Null)
            {
                if (!_warnedNoPrefab)
                    Debug.LogWarning("[Loot] Server: no ground item prefab (add Ground Item Settings Authoring to the " +
                                     "combat subscene); monsters drop nothing.");
                _warnedNoPrefab = true;
                return;
            }

            double spacing = data.CombatRules.Loot.IsSet ? data.CombatRules.Loot.DropSpacing : FallbackSpacing;
            int extraRolls = CombatDebugOptions.ExtraLootRolls;

            // A local copy of the stream: the RefRW would not survive the structural changes below.
            ServerRandom random = SystemAPI.GetSingleton<ServerRandom>();
            RandomState loot = random.Loot;

            foreach (DeathEvent death in _drops)
            {
                LootPile pile = LootPile.Roll(data, death.LootLevel, death.LootRarity, extraRolls, ref loot);
                var centre = new GroundVector(death.Position.x, death.Position.z);
                for (int i = 0; i < pile.Items.Count; i++)
                {
                    GroundVector at = DropScatter.Position(centre, i, spacing, pile.StartAngle);
                    Spawn(prefab.Prefab, new float3(at.X, death.Position.y, at.Z), pile.Items[i]);
                }
                if (CombatDebugOptions.LogLoot)
                    Debug.Log(Describe(death, pile));
            }

            random = SystemAPI.GetSingleton<ServerRandom>();
            random.Loot = loot;
            SystemAPI.SetSingleton(random);
        }

        private void Spawn(Entity prefab, float3 position, Item item)
        {
            Entity entity = EntityManager.Instantiate(prefab);
            LocalTransform transform = EntityManager.GetComponentData<LocalTransform>(entity);
            transform.Position = position;
            EntityManager.SetComponentData(entity, transform);
            EntityManager.SetComponentData(entity, new GroundItem
            {
                BaseIndex = (ushort)item.Base.Index,
                Rarity = (byte)item.Rarity,
            });
            Roster.Add(entity, item);
        }

        private string Describe(in DeathEvent death, LootPile pile)
        {
            _log.Clear();
            _log.Append("[Loot] Server: level ").Append(death.LootLevel).Append(' ').Append(death.LootRarity)
                .Append(" monster dropped ").Append(pile.Items.Count).Append(pile.Items.Count == 1 ? " item" : " items");
            for (int i = 0; i < pile.Items.Count; i++)
            {
                Item item = pile.Items[i];
                _log.Append(i == 0 ? ": " : ", ").Append(item.Base.Id).Append(" (").Append(item.Rarity)
                    .Append(", ").Append(item.Mods.Count).Append(item.Mods.Count == 1 ? " mod)" : " mods)");
            }
            _log.Append(". On the ground: ").Append(Roster.Count).Append('.');
            return _log.ToString();
        }
    }
}
