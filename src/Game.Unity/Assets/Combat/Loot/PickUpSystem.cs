using System.Collections.Generic;
using System.Text;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using Game.Core.Movement;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using Unity.Transforms;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Server: handles <see cref="PickUpRequestRpc"/>s. For each, finds the sender's player and character, gathers what is
    /// known about the named entity, and runs <see cref="PickUpRules.TryPickUp"/>: exists, is a ground item, is in the
    /// roster; player alive; within the pick-up range on the ground; room in the inventory. On success the item is in
    /// <see cref="Character.Inventory"/> and the ground item goes through <see cref="GroundItemSystem.Despawn"/> (roster
    /// entry and ghost together, so the label vanishes for every client). The sender gets a <see cref="PickUpResultRpc"/>.
    /// </summary>
    /// <remarks>
    /// Requests are handled one at a time in arrival order, after all have been read: when two players ask for the same
    /// item in one tick, the first gets it and the second finds it gone. Requests from connections without a player (or
    /// a character) are dropped silently.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(GroundItemSystem))]
    public sealed partial class PickUpSystem : SystemBase
    {
        private const double FallbackRange = 2.5; // only when the combat rules have no loot section

        private readonly List<(Entity Item, Entity Connection)> _requests = new List<(Entity, Entity)>();
        private readonly Dictionary<int, Entity> _playerByNetworkId = new Dictionary<int, Entity>();
        private readonly StringBuilder _log = new StringBuilder();

        protected override void OnCreate()
        {
            RequireForUpdate(SystemAPI.QueryBuilder().WithAll<PickUpRequestRpc, ReceiveRpcCommandRequest>().Build());
        }

        protected override void OnUpdate()
        {
            // Read every request first, then handle them: despawning ground items is a structural change.
            _requests.Clear();
            var consumed = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (request, receive, entity) in SystemAPI
                         .Query<RefRO<PickUpRequestRpc>, RefRO<ReceiveRpcCommandRequest>>().WithEntityAccess())
            {
                _requests.Add((request.ValueRO.Item, receive.ValueRO.SourceConnection));
                consumed.DestroyEntity(entity);
            }
            consumed.Playback(EntityManager);
            consumed.Dispose();

            GroundItemSystem ground = World.GetExistingSystemManaged<GroundItemSystem>();
            PlayerCharacterSystem characters = World.GetExistingSystemManaged<PlayerCharacterSystem>();
            if (ground == null || characters == null)
                return;
            GameData data = GameDataSystem.Get(World);
            double range = data != null && data.CombatRules.Loot.IsSet ? data.CombatRules.Loot.PickupRange : FallbackRange;

            _playerByNetworkId.Clear();
            foreach (var (owner, player) in SystemAPI.Query<RefRO<GhostOwner>>().WithAll<Player>().WithEntityAccess())
                _playerByNetworkId[owner.ValueRO.NetworkId] = player;

            foreach ((Entity item, Entity connection) in _requests)
            {
                if (!EntityManager.Exists(connection) || !EntityManager.HasComponent<NetworkId>(connection))
                    continue;
                int networkId = EntityManager.GetComponentData<NetworkId>(connection).Value;
                if (!_playerByNetworkId.TryGetValue(networkId, out Entity player) || !EntityManager.Exists(player)
                    || !characters.TryGetCharacter(player, out Character character))
                    continue;

                PickUpTarget target = TargetOf(item, ground.Roster);
                bool alive = !EntityManager.HasComponent<Health>(player) || !EntityManager.GetComponentData<Health>(player).IsDead;
                GroundVector at = Ground(EntityManager.GetComponentData<LocalTransform>(player));

                PickUpResult result = PickUpRules.TryPickUp(target, alive, at, range, character.Inventory);
                string baseId = null;
                if (result == PickUpResult.PickedUp)
                {
                    baseId = target.Item.Base.Id;
                    ground.Despawn(item);
                    Debug.Log(Describe(networkId, target.Item, character.Inventory));
                }
                if (result != PickUpResult.Dead && result != PickUpResult.NotAGroundItem)
                    Reply(connection, result, baseId);
            }
        }

        private PickUpTarget TargetOf(Entity item, GroundItemRoster roster)
        {
            if (item == Entity.Null || !EntityManager.Exists(item))
                return PickUpTarget.Missing;
            bool isGroundItem = EntityManager.HasComponent<GroundItem>(item);
            roster.TryGet(item, out Item rolled);
            GroundVector position = EntityManager.HasComponent<LocalTransform>(item)
                ? Ground(EntityManager.GetComponentData<LocalTransform>(item))
                : default;
            return new PickUpTarget(true, isGroundItem, rolled, position);
        }

        private static GroundVector Ground(in LocalTransform t) => new GroundVector(t.Position.x, t.Position.z);

        private void Reply(Entity connection, PickUpResult result, string baseId)
        {
            var rpc = new PickUpResultRpc { Result = (byte)result };
            if (baseId != null)
                rpc.BaseId.CopyFromTruncated(baseId);
            Entity e = EntityManager.CreateEntity();
            EntityManager.AddComponentData(e, rpc);
            EntityManager.AddComponentData(e, new SendRpcCommandRequest { TargetConnection = connection });
        }

        private string Describe(int networkId, Item picked, InventoryGrid inventory)
        {
            _log.Clear();
            _log.Append("[Loot] Server: player of NetworkId ").Append(networkId).Append(" picked up ")
                .Append(picked.Base.Id).Append(" (").Append(picked.Rarity).Append("). Inventory, ")
                .Append(inventory.Count).Append(inventory.Count == 1 ? " item:" : " items:");
            foreach (GridPlacement<Item> p in inventory.Items)
            {
                _log.Append("\n  ").Append(p.Item.Base.Id).Append(" (").Append(p.Item.Rarity).Append(") at (")
                    .Append(p.X).Append(", ").Append(p.Y).Append("), ").Append(p.Size.Width).Append('x').Append(p.Size.Height);
            }
            return _log.ToString();
        }
    }
}
