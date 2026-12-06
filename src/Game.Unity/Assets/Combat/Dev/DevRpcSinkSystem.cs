using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// Server: the last stop for dev RPCs, in every build. Each tick it destroys every <see cref="DevCommandRpc"/> still
    /// there (none are left when Game.Unity.Dev's DevCommandServerSystem runs them; all of them when dev commands are off
    /// or that assembly isn't compiled) and answers each sender with <see cref="DevRpcText.Off"/>, at most once per
    /// connection per <see cref="ReplySeconds"/>. It also destroys every <see cref="DevReplyRpc"/> a client sent (those only
    /// go the other way).
    /// </summary>
    /// <remarks>
    /// OrderLast in the server's SimulationSystemGroup, the same group as DevCommandServerSystem, so it always runs after
    /// it in the same tick. No request entity outlives the tick, so a client spamming dev RPCs can't grow server memory,
    /// and the answers are rate-limited so it can't make the server spam back.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
    public sealed partial class DevRpcSinkSystem : SystemBase
    {
        /// <summary>Shortest time between two "off" answers to one connection.</summary>
        public const double ReplySeconds = 1.0;

        private readonly Dictionary<Entity, double> _answeredAt = new Dictionary<Entity, double>();
        private readonly List<Entity> _senders = new List<Entity>();
        private readonly List<Entity> _gone = new List<Entity>();
        private EntityQuery _commands;
        private EntityQuery _replies;

        /// <summary>How many leftover dev RPC entities this system has destroyed. For checks.</summary>
        public int Destroyed { get; private set; }

        protected override void OnCreate()
        {
            _commands = GetEntityQuery(ComponentType.ReadOnly<DevCommandRpc>(), ComponentType.ReadOnly<ReceiveRpcCommandRequest>());
            _replies = GetEntityQuery(ComponentType.ReadOnly<DevReplyRpc>(), ComponentType.ReadOnly<ReceiveRpcCommandRequest>());
            RequireAnyForUpdate(_commands, _replies);
        }

        protected override void OnUpdate()
        {
            _senders.Clear();
            using (NativeArray<ReceiveRpcCommandRequest> receives = _commands.ToComponentDataArray<ReceiveRpcCommandRequest>(Allocator.Temp))
            {
                foreach (ReceiveRpcCommandRequest receive in receives)
                {
                    if (!_senders.Contains(receive.SourceConnection))
                        _senders.Add(receive.SourceConnection);
                }
            }
            Destroyed += _commands.CalculateEntityCount() + _replies.CalculateEntityCount();
            EntityManager.DestroyEntity(_commands);
            EntityManager.DestroyEntity(_replies);

            double now = SystemAPI.Time.ElapsedTime;
            if (_answeredAt.Count >= 64)
                Prune();
            foreach (Entity connection in _senders)
            {
                if (!EntityManager.Exists(connection) || !EntityManager.HasComponent<NetworkId>(connection))
                    continue;
                if (_answeredAt.TryGetValue(connection, out double last) && now - last < ReplySeconds)
                    continue;
                _answeredAt[connection] = now;

                Entity reply = EntityManager.CreateEntity();
                EntityManager.AddComponentData(reply, new DevReplyRpc { Ok = false, Text = DevRpcText.ToFixed(DevRpcText.OffForThisBuild()) });
                EntityManager.AddComponentData(reply, new SendRpcCommandRequest { TargetConnection = connection });
            }
        }

        /// <summary>Forgets connections that are gone, so the table can't grow without limit.</summary>
        private void Prune()
        {
            _gone.Clear();
            foreach (Entity connection in _answeredAt.Keys)
            {
                if (!EntityManager.Exists(connection))
                    _gone.Add(connection);
            }
            foreach (Entity connection in _gone)
                _answeredAt.Remove(connection);
        }
    }
}
