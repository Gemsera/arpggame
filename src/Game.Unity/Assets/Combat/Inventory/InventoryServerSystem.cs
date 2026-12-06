using System.Collections.Generic;
using System.Text;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Net;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Server: inventory moves and inventory sync. Each tick:
    /// <list type="number">
    /// <item>reads and destroys every <see cref="InventoryMoveRpc"/> (all of them, answered or not), and destroys every
    /// <see cref="InventoryRpc"/> a client sent (those only go the other way);</item>
    /// <item>drops the sync record of every connection that left or was replaced, releasing its items' handles;</item>
    /// <item>handles at most <see cref="MaxMovesPerTick"/> requests per player: InventoryMoveRequest checks them, then
    /// InventoryMoves runs them; the rest are dropped unanswered;</item>
    /// <item>syncs each player: a new record gets Reset and the full inventory; otherwise a delta is sent when the
    /// character or its backpack changed, or a move was handled;</item>
    /// <item>queues each move result behind that player's delta, and flushes the <see cref="InventoryOutbox"/>.</item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// Sync records are keyed by NetworkId and remember their connection entity: a respawn keeps the same player entity
    /// and connection (U6's respawn resets life and position in place), so it never resends anything. NetworkIds are
    /// reused after a disconnect, so a NetworkId turning up with a different connection entity counts as a new
    /// connection: the old record's handles are released and the new one gets a fresh Reset.
    /// </para>
    /// <para>
    /// Requests are answered only for connections in game, with a player, a character and a sync record (a client has no
    /// handles before its first sync). Everything else is destroyed silently.
    /// </para>
    /// <para>
    /// TODO (sync trigger): a delta is only computed when Character.Version or Inventory.Version changes, or a move was
    /// handled. Three changes bump neither: crafting a backpack item (Item.Revision; the character only watches equipped
    /// items), Identify/MarkUnidentified, and SetModCap. Nothing in U8 does these to a held item; when identifying or
    /// crafting held items arrives, it must mark the player for a sync (or those calls must bump Item.Revision).
    /// </para>
    /// <para>
    /// Stray InventoryRpcs: the RPC is registered in both worlds (the handshake needs the same RPC set on both sides), so
    /// a modified client can send one to the server. Nothing on the server reads it, and each would otherwise stay as a
    /// 4 KB entity, so spamming them would grow server memory without limit. Every one is destroyed on arrival; the
    /// warning naming the sender is rate-limited so the spam can't flood the log either.
    /// </para>
    /// <para>
    /// A SystemBase with queries only updates while one of them matches something; with no connections, players or
    /// requests left it idles, and stale records are dropped on its next update.
    /// </para>
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(PickUpSystem))]
    [UpdateAfter(typeof(PlayerCharacterSystem))]
    public sealed partial class InventoryServerSystem : SystemBase
    {
        /// <summary>Most move requests handled per player per tick; the client only ever has one in flight.</summary>
        public const int MaxMovesPerTick = 8;

        /// <summary>Shortest time between two warnings about stray InventoryRpcs from one connection.</summary>
        public const double StrayWarningSeconds = 1.0;

        private sealed class Record
        {
            public Entity Connection;
            public InventoryState LastSent = InventoryState.Empty;
            public int CharacterVersion = int.MinValue;
            public int InventoryVersion = int.MinValue;
            public bool MovedThisTick;
            public readonly List<InventoryMessage> Results = new List<InventoryMessage>();
        }

        private readonly ItemHandleTable _handles = new ItemHandleTable();
        private readonly InventoryOutbox _outbox = new InventoryOutbox();
        private readonly Dictionary<int, Record> _records = new Dictionary<int, Record>();

        private readonly List<(InventoryMoveRpc Request, Entity Connection)> _requests = new List<(InventoryMoveRpc, Entity)>();
        private readonly Dictionary<int, Entity> _connections = new Dictionary<int, Entity>();
        private readonly Dictionary<int, Entity> _players = new Dictionary<int, Entity>();
        private readonly Dictionary<int, int> _movesThisTick = new Dictionary<int, int>();
        private readonly List<int> _dropped = new List<int>();
        private readonly Dictionary<Entity, double> _strayWarnedAt = new Dictionary<Entity, double>();
        private readonly List<Entity> _strayGone = new List<Entity>();
        private readonly StringBuilder _log = new StringBuilder();

        /// <summary>Items with a handle now. For checks and tests.</summary>
        public int HandleCount => _handles.Count;

        /// <summary>
        /// Forgets the handle of an item that left the game for good outside a move (the dev console's clear), so the table
        /// doesn't keep it alive. Safe to call for an item without a handle, or twice: DropGoneRecords later releases the
        /// last-sent items again, and releasing a released item does nothing. The next sync still sends ItemGone for it,
        /// because the last-sent state keeps the handle number.
        /// </summary>
        public bool ReleaseHandle(Item item) => item != null && _handles.Release(item);

        protected override void OnUpdate()
        {
            ReadRequests();

            GameData data = GameDataSystem.Get(World);
            PlayerCharacterSystem characters = World.GetExistingSystemManaged<PlayerCharacterSystem>();
            if (data == null || characters == null)
            {
                _requests.Clear();
                return;
            }

            _connections.Clear();
            foreach (var (id, connection) in SystemAPI.Query<RefRO<NetworkId>>().WithAll<NetworkStreamInGame>().WithEntityAccess())
                _connections[id.ValueRO.Value] = connection;
            _players.Clear();
            foreach (var (owner, player) in SystemAPI.Query<RefRO<GhostOwner>>().WithAll<Player>().WithEntityAccess())
                _players[owner.ValueRO.NetworkId] = player;

            DropGoneRecords();
            HandleMoves(characters);
            Sync(data, characters);
            _outbox.Flush(EntityManager);
        }

        /// <summary>
        /// Copies every move request out and destroys every request entity. Also destroys every
        /// <see cref="InventoryRpc"/> a client sent (see the remarks), warning at most once per connection per
        /// <see cref="StrayWarningSeconds"/>.
        /// </summary>
        private void ReadRequests()
        {
            _requests.Clear();
            var consumed = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (request, receive, entity) in SystemAPI
                         .Query<RefRO<InventoryMoveRpc>, RefRO<ReceiveRpcCommandRequest>>().WithEntityAccess())
            {
                _requests.Add((request.ValueRO, receive.ValueRO.SourceConnection));
                consumed.DestroyEntity(entity);
            }

            double now = SystemAPI.Time.ElapsedTime;
            foreach (var (receive, entity) in SystemAPI.Query<RefRO<ReceiveRpcCommandRequest>>()
                         .WithAll<InventoryRpc>().WithEntityAccess())
            {
                consumed.DestroyEntity(entity);
                WarnStray(receive.ValueRO.SourceConnection, now);
            }

            consumed.Playback(EntityManager);
            consumed.Dispose();
        }

        /// <summary>Warns about an InventoryRpc from a client, at most once per connection per StrayWarningSeconds.</summary>
        private void WarnStray(Entity connection, double now)
        {
            if (_strayWarnedAt.TryGetValue(connection, out double last) && now - last < StrayWarningSeconds)
                return;
            if (_strayWarnedAt.Count >= 64)
                PruneStrayWarnings();
            _strayWarnedAt[connection] = now;

            string who = EntityManager.Exists(connection) && EntityManager.HasComponent<NetworkId>(connection)
                ? "NetworkId " + EntityManager.GetComponentData<NetworkId>(connection).Value
                : "a closed connection";
            Debug.LogWarning($"[Inventory] Server: {who} sent an InventoryRpc, which only the server sends; destroyed it " +
                             $"(further ones from it are destroyed without a warning for {StrayWarningSeconds:0} s).");
        }

        /// <summary>Forgets the warning times of connections that are gone, so the table can't grow without limit.</summary>
        private void PruneStrayWarnings()
        {
            _strayGone.Clear();
            foreach (Entity connection in _strayWarnedAt.Keys)
            {
                if (!EntityManager.Exists(connection))
                    _strayGone.Add(connection);
            }
            foreach (Entity connection in _strayGone)
                _strayWarnedAt.Remove(connection);
        }

        private void DropGoneRecords()
        {
            _dropped.Clear();
            foreach (KeyValuePair<int, Record> pair in _records)
            {
                if (!_connections.TryGetValue(pair.Key, out Entity connection) || connection != pair.Value.Connection)
                    _dropped.Add(pair.Key);
            }
            foreach (int networkId in _dropped)
            {
                Record record = _records[networkId];
                foreach (InventoryEntry entry in record.LastSent.Entries)
                    _handles.Release(entry.Item);
                _outbox.Drop(record.Connection);
                _records.Remove(networkId);
                if (CombatDebugOptions.LogInventory)
                    Debug.Log($"[Inventory] Server: NetworkId {networkId} left; released {record.LastSent.Count} handle(s).");
            }
        }

        private void HandleMoves(PlayerCharacterSystem characters)
        {
            _movesThisTick.Clear();
            foreach ((InventoryMoveRpc rpc, Entity connection) in _requests)
            {
                if (!EntityManager.Exists(connection) || !EntityManager.HasComponent<NetworkId>(connection))
                    continue;
                int networkId = EntityManager.GetComponentData<NetworkId>(connection).Value;
                if (!_connections.TryGetValue(networkId, out Entity inGame) || inGame != connection)
                    continue; // not in game
                if (!_records.TryGetValue(networkId, out Record record) || record.Connection != connection)
                    continue; // never synced: it holds no handles yet
                if (!_players.TryGetValue(networkId, out Entity player) || !characters.TryGetCharacter(player, out Character character))
                    continue;

                int handled = _movesThisTick.TryGetValue(networkId, out int n) ? n : 0;
                if (handled >= MaxMovesPerTick)
                    continue; // over the limit: dropped unanswered
                _movesThisTick[networkId] = handled + 1;

                bool alive = !EntityManager.HasComponent<Health>(player) || !EntityManager.GetComponentData<Health>(player).IsDead;
                MoveResult result = InventoryMoveRequest.TryResolve(_handles, character, alive, rpc.Handle, rpc.TargetKind,
                                                                    rpc.X, rpc.Y, rpc.ContainerId.ToString(), rpc.SlotId.ToString(),
                                                                    out Item item, out MoveTarget target, out MoveOutcome failure)
                    ? InventoryMoves.Move(character, item, target)
                    : MoveResult.Of(failure);

                record.MovedThisTick = true;
                record.Results.Add(InventoryMessage.MoveResult(rpc.Sequence, rpc.Handle, result.Outcome, FirstUnmet(result.Unmet)));
                if (CombatDebugOptions.LogInventory)
                    Debug.Log($"[Inventory] Server: NetworkId {networkId} move #{rpc.Handle} " +
                              $"(kind {rpc.TargetKind}, {rpc.X},{rpc.Y} {rpc.ContainerId}/{rpc.SlotId}, seq {rpc.Sequence}): {result.Outcome}.");
            }
            _requests.Clear();
        }

        private static IReadOnlyList<UnmetRequirement> FirstUnmet(IReadOnlyList<UnmetRequirement> unmet)
        {
            if (unmet.Count <= InventoryWire.MaxUnmet)
                return unmet;
            var first = new UnmetRequirement[InventoryWire.MaxUnmet];
            for (int i = 0; i < first.Length; i++)
                first[i] = unmet[i];
            return first;
        }

        private void Sync(GameData data, PlayerCharacterSystem characters)
        {
            foreach (KeyValuePair<int, Entity> pair in _players)
            {
                int networkId = pair.Key;
                if (!_connections.TryGetValue(networkId, out Entity connection))
                    continue;
                if (!characters.TryGetCharacter(pair.Value, out Character character))
                    continue;

                bool fresh = !_records.TryGetValue(networkId, out Record record);
                if (fresh)
                {
                    record = new Record { Connection = connection };
                    _records.Add(networkId, record);
                    _outbox.Enqueue(connection, InventoryMessage.Reset());
                }

                if (fresh || record.MovedThisTick || character.Version != record.CharacterVersion
                    || character.Inventory.Version != record.InventoryVersion)
                {
                    InventoryState now = InventoryState.Capture(character, _handles);
                    InventoryDelta delta = InventoryDelta.Compute(record.LastSent, now);
                    foreach (InventoryMessage m in InventoryMessage.FromDelta(delta, data))
                        _outbox.Enqueue(connection, m);
                    record.LastSent = now;
                    record.CharacterVersion = character.Version; // after Capture, which may rebuild the character
                    record.InventoryVersion = character.Inventory.Version;
                    if (CombatDebugOptions.LogInventory && (fresh || !delta.IsEmpty))
                        Debug.Log(Describe(networkId, fresh, delta, connection));
                }

                foreach (InventoryMessage result in record.Results)
                    _outbox.Enqueue(connection, result);
                record.Results.Clear();
                record.MovedThisTick = false;
            }
        }

        private string Describe(int networkId, bool fresh, InventoryDelta delta, Entity connection)
        {
            _log.Clear();
            _log.Append("[Inventory] Server: NetworkId ").Append(networkId).Append(fresh ? " full send: " : " delta: ")
                .Append(delta.Gone.Count).Append(" gone, ").Append(delta.Data.Count).Append(" data, ")
                .Append(delta.Placed.Count).Append(" placed; ").Append(_outbox.QueuedBytes(connection))
                .Append(" bytes queued, ").Append(_handles.Count).Append(" handles in all.");
            return _log.ToString();
        }
    }
}
