using Game.Combat;
using Game.Core.Data;
using Game.Core.Net;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// Client: receives every <see cref="InventoryRpc"/> (sent only to this client), decodes it with InventoryWire and
    /// applies it to <see cref="Mirror"/>, this world's copy of its own inventory. Consumes every message, panel or not.
    /// With Log Inventory on, logs each Reset and the whole copy after each tick that changed it.
    /// </summary>
    /// <remarks>
    /// In the client simulation group, like <see cref="PickUpResultReceiveSystem"/>, so every client world has its own
    /// mirror. A message that doesn't decode is logged and skipped; the server only sends what it encoded.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public sealed partial class InventoryReceiveSystem : SystemBase
    {
        private readonly byte[] _bytes = new byte[1024]; // FixedList1024Bytes holds at most 1022

        /// <summary>This client world's copy of its inventory.</summary>
        public InventoryMirror Mirror { get; } = new InventoryMirror();

        protected override void OnCreate()
        {
            RequireForUpdate(SystemAPI.QueryBuilder().WithAll<InventoryRpc, ReceiveRpcCommandRequest>().Build());
        }

        protected override void OnUpdate()
        {
            GameData data = GameDataSystem.Get(World);
            int versionBefore = Mirror.Version;
            bool log = CombatDebugOptions.LogInventory;

            var ecb = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (rpc, entity) in SystemAPI.Query<RefRO<InventoryRpc>>()
                         .WithAll<ReceiveRpcCommandRequest>().WithEntityAccess())
            {
                FixedList1024Bytes<byte> payload = rpc.ValueRO.Payload;
                int length = payload.Length;
                for (int i = 0; i < length; i++)
                    _bytes[i] = payload[i];
                ecb.DestroyEntity(entity);

                if (!InventoryWire.TryDecode(_bytes, length, out InventoryMessage message, out string error))
                {
                    Debug.LogWarning($"[Inventory] Client ({World.Name}): skipped a message that doesn't decode: {error}");
                    continue;
                }
                string problem = Mirror.Apply(message, data);
                if (problem != null)
                    Debug.LogWarning($"[Inventory] Client ({World.Name}): {problem}");
                if (log && message.Kind == InventoryMessageKind.Reset)
                    Debug.Log($"[Inventory] Client ({World.Name}): Reset (number {Mirror.ResetCount}).");
                if (log && message.Kind == InventoryMessageKind.MoveResult)
                    Debug.Log($"[Inventory] Client ({World.Name}): {message}.");
            }
            ecb.Playback(EntityManager);
            ecb.Dispose();

            if (log && Mirror.Version != versionBefore)
                Debug.Log($"[Inventory] Client ({World.Name}): {Mirror.Describe()}");
        }
    }
}
