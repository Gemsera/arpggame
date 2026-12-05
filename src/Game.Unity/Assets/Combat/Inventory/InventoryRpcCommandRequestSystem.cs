using Unity.Assertions;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Entities;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// Registers and sends <see cref="InventoryRpc"/>, the one RPC with a hand-written serializer. A copy of the request
    /// system Netcode 6.6.0 generates for code-generated RPCs (see the generated PickUpResultRpcRpcCommandRequestSystem).
    /// <see cref="RpcCommandRequest{TActionSerializer,TActionRequest}.OnCreate"/> registers the RPC with the
    /// RpcCollection; each update queues every entity with an InventoryRpc and a SendRpcCommandRequest for sending.
    /// </summary>
    /// <remarks>
    /// RpcCollection.RegisterRpc must run before any connection exists ("Cannot register new RPCs after the RpcSystem has
    /// started running" otherwise). CreateAfter(RpcSystem) plus registering in OnCreate does that: systems are created
    /// with their world, before the RpcSystem first runs. No WorldSystemFilter, like the generated systems: the group's
    /// default puts it in both the client and the server world, so both register the same RPCs, which the handshake's
    /// RPC version hash requires.
    /// </remarks>
    [UpdateInGroup(typeof(RpcCommandRequestSystemGroup))]
    [CreateAfter(typeof(RpcSystem))]
    [BurstCompile]
    public partial struct InventoryRpcCommandRequestSystem : ISystem
    {
        private RpcCommandRequest<InventoryRpcSerializer, InventoryRpc> _request;

        [BurstCompile]
        private struct SendRpc : IJobChunk
        {
            public RpcCommandRequest<InventoryRpcSerializer, InventoryRpc>.SendRpcData Data;

            public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
            {
                Assert.IsFalse(useEnabledMask);
                Data.Execute(chunk, unfilteredChunkIndex);
            }
        }

        public void OnCreate(ref SystemState state)
        {
            _request.OnCreate(ref state);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var sendJob = new SendRpc { Data = _request.InitJobData(ref state) };
            state.Dependency = sendJob.Schedule(_request.Query, state.Dependency);
        }
    }
}
