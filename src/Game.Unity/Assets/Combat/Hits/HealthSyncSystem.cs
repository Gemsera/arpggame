using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace Game.Combat
{
    /// <summary>
    /// Server: copies the fight's life and plates (<see cref="CombatLife"/>) into what clients see: the compact
    /// <see cref="Health"/> for everyone and the exact <see cref="OwnerHealth"/> for the owner. Runs after everything that
    /// changes life in a tick; netcode only sends what changed.
    /// </summary>
    [BurstCompile]
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(PlateRegrowSystem))]
    [UpdateAfter(typeof(PlayerCharacterSystem))]
    [UpdateAfter(typeof(MonsterSystem))]
    [UpdateAfter(typeof(DeathSystem))]
    [UpdateAfter(typeof(PlayerRespawnSystem))]
    public partial struct HealthSyncSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<CombatLife>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            foreach (var (life, health) in SystemAPI.Query<RefRO<CombatLife>, RefRW<Health>>())
            {
                CombatLife l = life.ValueRO;
                health.ValueRW = new Health
                {
                    LifeFraction = (float)math.clamp(l.Life.Fraction, 0.0, 1.0),
                    Plates = (byte)math.clamp(l.Plates.Intact, 0, 255),
                    MaxPlates = (byte)math.clamp(l.Plates.Maximum, 0, 255),
                    IsDead = l.Life.IsDead,
                };
            }

            foreach (var (life, owner) in SystemAPI.Query<RefRO<CombatLife>, RefRW<OwnerHealth>>())
            {
                owner.ValueRW = new OwnerHealth
                {
                    Life = (float)life.ValueRO.Life.Current,
                    MaxLife = (float)life.ValueRO.Life.Maximum,
                };
            }
        }
    }
}
