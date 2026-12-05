using System;
using System.Collections.Generic;
using Game.Core.Net;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Server: the only way inventory messages leave. Each message is queued for exactly one connection (the owner for
    /// Reset and deltas, the sender for move results) and sent as an <see cref="InventoryRpc"/> with that connection as
    /// its TargetConnection, so nothing is ever broadcast. Each connection's queue (<see cref="OutgoingQueue"/>) sends at
    /// most <see cref="BytesPerTick"/> per <see cref="Flush"/>, in order, so a full inventory spreads over a few ticks.
    /// </summary>
    /// <remarks>
    /// Netcode retries reliable sends that hit the 32-packet reliable window, so the budget isn't needed for delivery; it
    /// keeps a big burst from crowding out other reliable traffic. 2 KB a tick (about two packets) stays inside the window
    /// up to about 250 ms round trip at 60 ticks a second.
    /// </remarks>
    public sealed class InventoryOutbox
    {
        /// <summary>Bytes each connection may send per tick (a message bigger than this still goes, alone).</summary>
        public const int BytesPerTick = 2 * 1024;

        private readonly Dictionary<Entity, OutgoingQueue> _queues = new Dictionary<Entity, OutgoingQueue>();
        private readonly byte[] _buffer = new byte[InventoryWire.MaxPayload];
        private readonly List<Entity> _gone = new List<Entity>();

        /// <summary>Bytes waiting for a connection (0 if it has no queue).</summary>
        public int QueuedBytes(Entity connection) => _queues.TryGetValue(connection, out OutgoingQueue q) ? q.QueuedBytes : 0;

        /// <summary>
        /// Encodes the message and queues it for the connection. False (with an error logged) when the message breaks a
        /// wire limit; nothing is queued then.
        /// </summary>
        public bool Enqueue(Entity connection, InventoryMessage message)
        {
            if (connection == Entity.Null)
                throw new ArgumentException("Inventory messages always go to one connection; got Entity.Null.", nameof(connection));
            if (message == null)
                throw new ArgumentNullException(nameof(message));

            if (!InventoryWire.TryEncode(message, _buffer, out int length, out string error))
            {
                Debug.LogError($"[Inventory] Server: can't send {message}: {error}");
                return false;
            }
            var payload = new byte[length];
            Array.Copy(_buffer, payload, length);

            if (!_queues.TryGetValue(connection, out OutgoingQueue queue))
            {
                queue = new OutgoingQueue();
                _queues.Add(connection, queue);
            }
            queue.Enqueue(payload);
            return true;
        }

        /// <summary>Forgets a connection's queue (its record was dropped).</summary>
        public void Drop(Entity connection)
        {
            if (_queues.TryGetValue(connection, out OutgoingQueue queue))
            {
                queue.Clear();
                _queues.Remove(connection);
            }
        }

        /// <summary>
        /// Sends up to <see cref="BytesPerTick"/> from each connection's queue. Queues of connections that no longer exist
        /// are dropped (with a warning if they still held messages).
        /// </summary>
        public void Flush(EntityManager em)
        {
            _gone.Clear();
            foreach (KeyValuePair<Entity, OutgoingQueue> pair in _queues)
            {
                Entity connection = pair.Key;
                OutgoingQueue queue = pair.Value;
                if (!em.Exists(connection) || !em.HasComponent<NetworkId>(connection))
                {
                    if (queue.Count > 0)
                        Debug.LogWarning($"[Inventory] Server: dropping {queue.Count} unsent message(s) for a closed connection.");
                    _gone.Add(connection);
                    continue;
                }
                queue.Drain(BytesPerTick, payload => Send(em, connection, payload));
            }
            foreach (Entity connection in _gone)
                Drop(connection);
        }

        private static void Send(EntityManager em, Entity connection, byte[] payload)
        {
            var rpc = new InventoryRpc();
            for (int i = 0; i < payload.Length; i++)
                rpc.Payload.Add(payload[i]);
            Entity e = em.CreateEntity();
            em.AddComponentData(e, rpc);
            em.AddComponentData(e, new SendRpcCommandRequest { TargetConnection = connection });
        }
    }
}
