using Game.Core.Combat;
using Game.Core.Data;
using Unity.Entities;
using Unity.NetCode;
using Unity.Transforms;

namespace Game.Combat
{
    /// <summary>
    /// A player's death time, replicated to everyone: the server tick it died on (its serialized value), 0 while alive.
    /// The server respawns the player when the combat rules' delay has passed since then; clients show the same
    /// countdown from it (<see cref="RespawnTiming"/>), so the countdown follows the server's clock.
    /// </summary>
    public struct PlayerDeathClock : IComponentData
    {
        [GhostField] public uint DeathTick;

        public bool IsDead => DeathTick != 0;

        public NetworkTick Tick => new NetworkTick { SerializedData = DeathTick };
    }

    /// <summary>
    /// Server: respawns dead players once the respawn delay (combat rules, in ticks) has passed since their
    /// <see cref="PlayerDeathClock"/> tick: at the <see cref="PlayerSpawner"/>'s position with full life and plates (the
    /// maximums stay what the character's stats make them). The owning client's prediction snaps to the new position
    /// with the next snapshot.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(DeathSystem))]
    public sealed partial class PlayerRespawnSystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate<PlayerDeathClock>();
            RequireForUpdate<NetworkTime>();
        }

        protected override void OnUpdate()
        {
            GameData data = GameDataSystem.Get(World);
            double delay = data != null && data.CombatRules.Player.IsSet ? data.CombatRules.Player.RespawnSeconds : 3.0;
            ClientServerTickRate tickRates;
            int tickRate = SystemAPI.TryGetSingleton(out tickRates) && tickRates.SimulationTickRate > 0
                ? tickRates.SimulationTickRate
                : RespawnTiming.DefaultTickRate;
            NetworkTick now = SystemAPI.GetSingleton<NetworkTime>().ServerTick;

            PlayerSpawner spawner;
            bool hasSpawner = SystemAPI.TryGetSingleton(out spawner);

            foreach (var (clock, life, transform) in SystemAPI
                         .Query<RefRW<PlayerDeathClock>, RefRW<CombatLife>, RefRW<LocalTransform>>().WithAll<Player>())
            {
                if (!clock.ValueRO.IsDead)
                    continue;
                NetworkTick died = clock.ValueRO.Tick;
                int ticksSince = now.IsValid && died.IsValid ? now.TicksSince(died) : int.MaxValue;
                if (!RespawnTiming.IsDue(ticksSince, delay, tickRate))
                    continue;

                CombatLife l = life.ValueRO;
                l.Life = LifeMath.Create(l.Life.Maximum);
                l.Plates = PlateMath.Create(l.Plates.Maximum);
                life.ValueRW = l;

                if (hasSpawner)
                    transform.ValueRW.Position = spawner.Position;
                clock.ValueRW.DeathTick = 0;
            }
        }
    }
}
