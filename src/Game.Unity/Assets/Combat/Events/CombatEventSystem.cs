using Game.Core.Combat;
using Game.Core.Skills;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// Server: the single path combat events take to clients. Each tick it turns the queued <see cref="HitEvent"/>s and
    /// <see cref="DeathEvent"/>s into RPCs (<see cref="HitEventRpc"/>, <see cref="DeathEventRpc"/>), sent to every
    /// connection, then clears both queues. Limiting events to nearby clients, or combining them, later changes only
    /// this system.
    /// </summary>
    [BurstCompile]
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(DeathSystem))]
    [UpdateAfter(typeof(HitLogSystem))]
    public partial struct CombatEventSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<CombatQueues>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            DynamicBuffer<HitEvent> hits = SystemAPI.GetSingletonBuffer<HitEvent>();
            DynamicBuffer<DeathEvent> deaths = SystemAPI.GetSingletonBuffer<DeathEvent>();
            if (hits.Length == 0 && deaths.Length == 0)
                return;

            var ecb = new EntityCommandBuffer(Allocator.Temp);
            for (int i = 0; i < hits.Length; i++)
            {
                HitEvent e = hits[i];
                DamageAmounts sent = CombatEventMath.AsSent(e.Damage);
                Entity rpc = ecb.CreateEntity();
                ecb.AddComponent(rpc, new HitEventRpc
                {
                    Attacker = e.Attacker,
                    Target = e.Target,
                    Position = e.Position,
                    IsHit = e.IsHit,
                    IsCrit = e.IsCrit,
                    Physical = (float)sent.Get(DamageType.Physical),
                    Fire = (float)sent.Get(DamageType.Fire),
                    Cold = (float)sent.Get(DamageType.Cold),
                    Lightning = (float)sent.Get(DamageType.Lightning),
                    Chaos = (float)sent.Get(DamageType.Chaos),
                    Killed = e.Killed,
                });
                ecb.AddComponent(rpc, new SendRpcCommandRequest()); // no target connection: to everyone
            }
            for (int i = 0; i < deaths.Length; i++)
            {
                DeathEvent e = deaths[i];
                Entity rpc = ecb.CreateEntity();
                ecb.AddComponent(rpc, new DeathEventRpc
                {
                    Target = e.Target,
                    Position = e.Position,
                    Facing = e.Facing,
                    MainDamageType = (byte)e.Death.MainDamageType,
                    Ailment = (byte)e.Death.Ailment,
                    Overkill = (float)e.Death.Overkill,
                    OverkillFraction = (float)e.Death.OverkillFraction,
                    GibSet = e.GibSet,
                    IsPlayer = e.IsPlayer,
                });
                ecb.AddComponent(rpc, new SendRpcCommandRequest());
            }

            hits.Clear();
            deaths.Clear();
            ecb.Playback(state.EntityManager);
            ecb.Dispose();
        }
    }
}
