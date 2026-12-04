using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using Unity.Transforms;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// RPC from a client to the server: "I'm ready, put me in game". Before a connection is in game the server sends
    /// it no snapshots and reads no input from it.
    /// </summary>
    public struct GoInGameRequest : IRpcCommand
    {
    }

    /// <summary>
    /// Client: once the connection has its NetworkId and the combat subscene has loaded (the
    /// <see cref="PlayerSpawner"/> singleton exists), marks the connection in game and asks the server to do the same.
    /// </summary>
    [BurstCompile]
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    public partial struct GoInGameClientSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<PlayerSpawner>();
            state.RequireForUpdate(SystemAPI.QueryBuilder().WithAll<NetworkId>().WithNone<NetworkStreamInGame>().Build());
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var ecb = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (id, connection) in SystemAPI.Query<RefRO<NetworkId>>().WithNone<NetworkStreamInGame>().WithEntityAccess())
            {
                ecb.AddComponent<NetworkStreamInGame>(connection);
                Entity request = ecb.CreateEntity();
                ecb.AddComponent<GoInGameRequest>(request);
                ecb.AddComponent(request, new SendRpcCommandRequest { TargetConnection = connection });
            }
            ecb.Playback(state.EntityManager);
            ecb.Dispose();
        }
    }

    /// <summary>
    /// Server: for each <see cref="GoInGameRequest"/>, marks the sending connection in game and spawns its player
    /// ghost from the <see cref="PlayerSpawner"/>, owned by that connection. The player goes into the connection's
    /// LinkedEntityGroup, so it's destroyed when the connection closes; its <see cref="PlayerCharacterLink"/> lets
    /// <see cref="PlayerCharacterSystem"/> notice that and drop the character. A connection is spawned for once:
    /// repeated requests are ignored. With no game data, nothing is spawned.
    /// </summary>
    /// <remarks>
    /// Runs in SimulationSystemGroup after the predicted simulation (PredictedSimulationSystemGroup goes first in
    /// the group, and ordering a system before it isn't allowed), so a new player first moves on the next tick.
    /// Not Burst-compiled: it logs errors with managed strings.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial struct GoInGameServerSystem : ISystem
    {
        private ComponentLookup<NetworkId> _networkIds;
        private ComponentLookup<NetworkStreamInGame> _inGame;

        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<PlayerSpawner>();
            state.RequireForUpdate(SystemAPI.QueryBuilder().WithAll<GoInGameRequest, ReceiveRpcCommandRequest>().Build());
            _networkIds = state.GetComponentLookup<NetworkId>(isReadOnly: true);
            _inGame = state.GetComponentLookup<NetworkStreamInGame>(isReadOnly: true);
        }

        public void OnUpdate(ref SystemState state)
        {
            PlayerSpawner spawner = SystemAPI.GetSingleton<PlayerSpawner>();
            bool hasData = !SystemAPI.HasSingleton<GameDataMissing>();
            bool prefabReady = spawner.Prefab != Entity.Null
                               && state.EntityManager.HasComponent<LocalTransform>(spawner.Prefab)
                               && state.EntityManager.HasComponent<GhostOwner>(spawner.Prefab);
            bool canSpawn = hasData && prefabReady;
            _networkIds.Update(ref state);
            _inGame.Update(ref state);

            var ecb = new EntityCommandBuffer(Allocator.Temp);
            var handled = new NativeHashSet<Entity>(4, Allocator.Temp);

            foreach (var (receive, request) in SystemAPI.Query<RefRO<ReceiveRpcCommandRequest>>()
                         .WithAll<GoInGameRequest>().WithEntityAccess())
            {
                ecb.DestroyEntity(request);

                Entity connection = receive.ValueRO.SourceConnection;
                if (!_networkIds.HasComponent(connection) || _inGame.HasComponent(connection) || !handled.Add(connection))
                    continue; // gone already, or already in game: one player per connection

                int networkId = _networkIds[connection].Value;
                ecb.AddComponent<NetworkStreamInGame>(connection);

                if (!canSpawn)
                {
                    Debug.LogError(!hasData
                        ? $"[Combat] Server: no player for NetworkId {networkId}: the server has no game data."
                        : $"[Combat] Server: no player for NetworkId {networkId}: the Player Spawner's prefab is missing or " +
                          "not set up (it needs a Ghost Authoring Component with Has Owner checked).");
                    continue;
                }

                LocalTransform transform = state.EntityManager.GetComponentData<LocalTransform>(spawner.Prefab);
                transform.Position = spawner.Position;

                Entity player = ecb.Instantiate(spawner.Prefab);
                ecb.SetComponent(player, transform);
                ecb.SetComponent(player, new GhostOwner { NetworkId = networkId });
                ecb.AddComponent(player, new PlayerCharacterLink { NetworkId = networkId });
                ecb.AppendToBuffer(connection, new LinkedEntityGroup { Value = player });
            }

            ecb.Playback(state.EntityManager);
            ecb.Dispose();
            handled.Dispose();
        }
    }
}
