using Game.Core.Combat;
using Unity.Burst;
using Unity.Entities;

namespace Game.Combat
{
    /// <summary>Server: regrows broken plates over time (<see cref="PlateMath.Tick"/>), for everything alive that has plates.</summary>
    [BurstCompile]
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(HitResolutionSystem))]
    public partial struct PlateRegrowSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<CombatLife>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            double seconds = SystemAPI.Time.DeltaTime;
            foreach (var (life, defences) in SystemAPI.Query<RefRW<CombatLife>, RefRO<CombatDefences>>())
            {
                if (!life.ValueRO.HasPlates || life.ValueRO.Life.IsDead)
                    continue;
                PlateMath.Tick(ref life.ValueRW.Plates, seconds, defences.ValueRO.PlateRules);
            }
        }
    }
}
