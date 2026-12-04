using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Marks a connection whose NetworkId has been logged, so it's logged once.</summary>
    public struct ConnectionLogged : IComponentData
    {
    }

    /// <summary>Logs once when the client's connection gets its NetworkId: the client reached the server.</summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    public partial struct ClientConnectionLogSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            var ecb = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (id, entity) in SystemAPI.Query<RefRO<NetworkId>>().WithNone<ConnectionLogged>().WithEntityAccess())
            {
                Debug.Log($"[Combat] Client: connected as NetworkId {id.ValueRO.Value}.");
                ecb.AddComponent<ConnectionLogged>(entity);
            }
            ecb.Playback(state.EntityManager);
            ecb.Dispose();
        }
    }

    /// <summary>Logs once for each client connection the server accepts.</summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    public partial struct ServerConnectionLogSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            var ecb = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (id, entity) in SystemAPI.Query<RefRO<NetworkId>>().WithNone<ConnectionLogged>().WithEntityAccess())
            {
                Debug.Log($"[Combat] Server: client NetworkId {id.ValueRO.Value} connected.");
                ecb.AddComponent<ConnectionLogged>(entity);
            }
            ecb.Playback(state.EntityManager);
            ecb.Dispose();
        }
    }
}
