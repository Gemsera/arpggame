using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Dev;
using Game.Core.Items;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using Unity.Transforms;
using UnityEngine;

namespace Game.Dev
{
    /// <summary>
    /// Server: runs dev console lines (<see cref="DevCommandRpc"/>) with Game.Core's <see cref="DevCommands"/>, on the
    /// sender's own character only, and answers the sender only, one <see cref="DevReplyRpc"/> per line.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Safety: Game.Unity.Dev is compiled only in the editor and in builds with the ARPG_DEV_TOOLS scripting symbol, and
    /// this system reads <see cref="DevCommandPolicy"/> in OnCreate, when the server world is created (each play session,
    /// even with domain reload off). When it says no, the system disables itself and DevRpcSinkSystem answers "off" instead.
    /// </para>
    /// <para>
    /// Each tick: every request entity is read and destroyed; at most <see cref="DevCommandBudget.PerConnectionPerTick"/>
    /// lines per connection run, and the sender is told once about the rest. A connection without a player or character
    /// gets "you have no character yet". Commands never throw (DevCommands.Run answers its own failures); anything else
    /// that throws is caught per line, logged and answered. Dev rolls use <see cref="ServerRandom.Dev"/>.
    /// </para>
    /// <para>
    /// Order: after PlayerCharacterSystem (the characters exist) and PickUpSystem, before InventoryServerSystem, so a
    /// give, fill or clear reaches the client in this tick's inventory sync. Same group as DevRpcSinkSystem (the server's
    /// SimulationSystemGroup), which is OrderLast, so it always runs after this one.
    /// </para>
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(PlayerCharacterSystem))]
    [UpdateAfter(typeof(PickUpSystem))]
    [UpdateBefore(typeof(InventoryServerSystem))]
    public sealed partial class DevCommandServerSystem : SystemBase
    {
        /// <summary>The world hooks the commands use: drop at the player's feet, forget deleted items.</summary>
        private sealed class ServerDevWorld : IDevWorld
        {
            public EntityManager EntityManager;
            public GroundItemSystem Ground;
            public InventoryServerSystem Inventory;
            public Entity Player;

            public bool TryDropAtFeet(Item item, out string error)
            {
                if (Ground == null)
                {
                    error = "the server has no ground item system";
                    return false;
                }
                if (!EntityManager.HasComponent<LocalTransform>(Player))
                {
                    error = "your character has no position";
                    return false;
                }
                return Ground.SpawnAt(item, EntityManager.GetComponentData<LocalTransform>(Player).Position, out error);
            }

            public void Forget(Item item) => Inventory?.ReleaseHandle(item);
        }

        private readonly List<(string Line, Entity Connection)> _requests = new List<(string, Entity)>();
        private readonly Dictionary<int, Entity> _players = new Dictionary<int, Entity>();
        private readonly DevCommandBudget _budget = new DevCommandBudget();
        private readonly ServerDevWorld _world = new ServerDevWorld();
        private EntityQuery _requestQuery;
        private DevCommandAccess _access;
        private GameRandom _fallbackRandom;

        /// <summary>Whether this server runs dev commands, read when its world was created. For checks.</summary>
        public DevCommandAccess Access => _access;

        protected override void OnCreate()
        {
            _requestQuery = GetEntityQuery(ComponentType.ReadOnly<DevCommandRpc>(), ComponentType.ReadOnly<ReceiveRpcCommandRequest>());
            RequireForUpdate(_requestQuery);

            _access = DevCommandPolicy.ForThisProcess();
            Debug.Log($"[Dev] Server ({World.Name}): dev commands are {(_access.Allowed ? "ON" : "off")} ({_access.Reason}).");
            if (!_access.Allowed)
                Enabled = false; // DevRpcSinkSystem answers "off"
        }

        protected override void OnUpdate()
        {
            ReadRequests();

            GameData data = GameDataSystem.Get(World);
            PlayerCharacterSystem characters = World.GetExistingSystemManaged<PlayerCharacterSystem>();
            _world.EntityManager = EntityManager;
            _world.Ground = World.GetExistingSystemManaged<GroundItemSystem>();
            _world.Inventory = World.GetExistingSystemManaged<InventoryServerSystem>();

            _players.Clear();
            foreach (var (owner, player) in SystemAPI.Query<RefRO<GhostOwner>>().WithAll<Player>().WithEntityAccess())
                _players[owner.ValueRO.NetworkId] = player;

            GameRandom random = TakeRandom();
            _budget.NextTick();
            foreach ((string line, Entity connection) in _requests)
            {
                if (!EntityManager.Exists(connection) || !EntityManager.HasComponent<NetworkId>(connection))
                    continue; // the sender left
                int networkId = EntityManager.GetComponentData<NetworkId>(connection).Value;
                if (!_budget.TryTake(networkId, out bool firstRefusal))
                {
                    if (firstRefusal)
                        Reply(connection, false, $"too many dev commands at once (at most {DevCommandBudget.PerConnectionPerTick} " +
                                                 "per tick); the rest were dropped");
                    continue;
                }
                Run(line, connection, networkId, data, characters, random);
            }
            _requests.Clear();
            PutRandomBack(random);
        }

        /// <summary>Copies every request out and destroys every request entity, answered or not.</summary>
        private void ReadRequests()
        {
            _requests.Clear();
            using (NativeArray<DevCommandRpc> rpcs = _requestQuery.ToComponentDataArray<DevCommandRpc>(Allocator.Temp))
            using (NativeArray<ReceiveRpcCommandRequest> receives = _requestQuery.ToComponentDataArray<ReceiveRpcCommandRequest>(Allocator.Temp))
            {
                for (int i = 0; i < rpcs.Length; i++)
                    _requests.Add((rpcs[i].Line.ToString(), receives[i].SourceConnection));
            }
            EntityManager.DestroyEntity(_requestQuery);
        }

        private void Run(string line, Entity connection, int networkId, GameData data, PlayerCharacterSystem characters,
                         GameRandom random)
        {
            if (data == null)
            {
                Reply(connection, false, "the server has no game data");
                return;
            }
            if (characters == null || !_players.TryGetValue(networkId, out Entity player)
                || !characters.TryGetCharacter(player, out Character character))
            {
                Reply(connection, false, "you have no character yet");
                return;
            }

            DevResult result;
            try
            {
                _world.Player = player;
                result = DevCommands.Run(line, new DevContext(character, data, random, _world));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                result = DevResult.Error($"the server failed to run that: {e.Message}");
            }

            foreach (string text in result.Lines)
                Reply(connection, result.Ok, text);
            Debug.Log($"[Dev] Server: NetworkId {networkId} '{line}': {result}");
        }

        private void Reply(Entity connection, bool ok, string text)
        {
            Entity reply = EntityManager.CreateEntity();
            EntityManager.AddComponentData(reply, new DevReplyRpc { Ok = ok, Text = DevRpcText.ToFixed(text) });
            EntityManager.AddComponentData(reply, new SendRpcCommandRequest { TargetConnection = connection });
        }

        /// <summary>The server's dev stream as a GameRandom; a time-seeded one if there is no ServerRandom.</summary>
        private GameRandom TakeRandom()
        {
            if (!SystemAPI.HasSingleton<ServerRandom>())
                return _fallbackRandom ??= new GameRandom((ulong)DateTime.UtcNow.Ticks, RandomStreams.DevStream);
            var random = new GameRandom(0);
            random.State = SystemAPI.GetSingleton<ServerRandom>().Dev;
            return random;
        }

        /// <summary>Writes the advanced dev stream back (read again: commands made structural changes).</summary>
        private void PutRandomBack(GameRandom random)
        {
            if (random == _fallbackRandom || !SystemAPI.HasSingleton<ServerRandom>())
                return;
            ServerRandom server = SystemAPI.GetSingleton<ServerRandom>();
            server.Dev = random.State;
            SystemAPI.SetSingleton(server);
        }
    }
}
