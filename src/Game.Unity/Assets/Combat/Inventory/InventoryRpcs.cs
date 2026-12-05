using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// Client to server: "move my item". Everything here is checked on the server (Game.Core's InventoryMoveRequest)
    /// before any move runs. Code-generated serialization.
    /// </summary>
    public struct InventoryMoveRpc : IRpcCommand
    {
        /// <summary>The client's own counter, echoed back in the MoveResult so the cursor can match it.</summary>
        public ushort Sequence;

        /// <summary>The item's handle, from the server's ItemData/ItemPlaced messages.</summary>
        public uint Handle;

        /// <summary>Game.Core's MoveTargetKind as a byte: 1 grid, 2 slot, 3 auto. 0 is never valid.</summary>
        public byte TargetKind;

        /// <summary>Grid only: the cell for the item's top-left corner.</summary>
        public short X;
        public short Y;

        /// <summary>Slot only: container and slot ids, e.g. "equipment" and "ring_1".</summary>
        public FixedString64Bytes ContainerId;
        public FixedString64Bytes SlotId;
    }

    /// <summary>
    /// Server to one client: one Game.Core.Net.InventoryMessage (Reset, ItemData, ItemPlaced, ItemGone or MoveResult),
    /// encoded by InventoryWire into <see cref="Payload"/>. Not an <see cref="IRpcCommand"/>: it uses the hand-written
    /// <see cref="InventoryRpcSerializer"/> (registered by <see cref="InventoryRpcCommandRequestSystem"/>), which copies
    /// the payload's length and bytes and nothing else.
    /// </summary>
    /// <remarks>Sent only through <see cref="InventoryOutbox"/>, which always sets the target connection.</remarks>
    public struct InventoryRpc : IComponentData
    {
        /// <summary>
        /// The encoded message: at most InventoryWire.MaxPayload (1000) bytes. The list holds up to 4094; Unity.Collections
        /// has no fixed list between 512 and 4096 bytes. The component is 4 KB, which only matters per RPC entity in flight.
        /// </summary>
        public FixedList4096Bytes<byte> Payload;
    }

    /// <summary>
    /// The hand-written serializer for <see cref="InventoryRpc"/>, laid out like the serializers Netcode 6.6.0 generates
    /// (see the generated PickUpResultRpcSerializer): length (u16), then the payload bytes. Deserialize reads exactly what
    /// Serialize writes; a length over the list's capacity keeps only what fits, and the client's decoder then refuses
    /// the message.
    /// </summary>
    [BurstCompile]
    public struct InventoryRpcSerializer : IComponentData, IRpcCommandSerializer<InventoryRpc>
    {
        public void Serialize(ref DataStreamWriter writer, in RpcSerializerState state, in InventoryRpc data)
        {
            // One copy out of the readonly 'in' value, so the loop doesn't copy the 4 KB list on every index.
            FixedList4096Bytes<byte> payload = data.Payload;
            int length = payload.Length;
            writer.WriteUShort((ushort)length);
            for (int i = 0; i < length; i++)
                writer.WriteByte(payload[i]);
        }

        public void Deserialize(ref DataStreamReader reader, in RpcDeserializerState state, ref InventoryRpc data)
        {
            int length = reader.ReadUShort();
            var payload = new FixedList4096Bytes<byte>();
            for (int i = 0; i < length; i++)
            {
                byte b = reader.ReadByte();
                if (i < payload.Capacity)
                    payload.Add(b);
            }
            data.Payload = payload;
        }

        [BurstCompile(DisableDirectCall = true)]
        [AOT.MonoPInvokeCallback(typeof(RpcExecutor.ExecuteDelegate))]
        private static void InvokeExecute(ref RpcExecutor.Parameters parameters)
        {
            RpcExecutor.ExecuteCreateRequestComponent<InventoryRpcSerializer, InventoryRpc>(ref parameters);
        }

        private static readonly PortableFunctionPointer<RpcExecutor.ExecuteDelegate> InvokeExecuteFunctionPointer =
            new PortableFunctionPointer<RpcExecutor.ExecuteDelegate>(InvokeExecute);

        public PortableFunctionPointer<RpcExecutor.ExecuteDelegate> CompileExecute() => InvokeExecuteFunctionPointer;
    }
}
