using Game.Core.Skills;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using Unity.Transforms;

namespace Game.Combat
{
    /// <summary>
    /// Starts and counts down skill uses, in the predicted simulation: the owning client predicts its player's uses
    /// (and re-runs them after rollbacks), the server runs everyone's. A use starts when it's wanted (the player holds
    /// the skill button; a monster's AI asked), nothing is in progress and the skill can be used; the entity turns to
    /// the locked aim point. Held uses chain without a gap (<see cref="SkillUseMath.Tick"/>). Releases are only counted
    /// here, on the server (<see cref="SkillUse.ReleasesThisTick"/>), and <see cref="SkillReleaseSystem"/> acts on them,
    /// so each happens exactly once. Movement waits while a use is in progress (<see cref="PlayerMovementSystem"/>,
    /// <see cref="MonsterMovementSystem"/>).
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(PredictedSimulationSystemGroup))]
    [UpdateBefore(typeof(PlayerMovementSystem))]
    public partial struct SkillUseSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SkillTiming>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            float deltaTime = SystemAPI.Time.DeltaTime;
            bool isServer = state.WorldUnmanaged.IsServer();

            foreach (var (use, timing, input, transform, health) in SystemAPI
                         .Query<RefRW<SkillUse>, RefRO<SkillTiming>, RefRO<PlayerCommand>, RefRW<LocalTransform>, RefRO<Health>>()
                         .WithAll<Simulate, Player>())
            {
                if (health.ValueRO.IsDead)
                    continue; // dead players use no skills (the server cancelled any use in progress)
                Step(ref use.ValueRW, timing.ValueRO, input.ValueRO.UseSkill, input.ValueRO.AimPoint,
                     ref transform.ValueRW, deltaTime, isServer);
            }

            // Monsters exist only on the server's side of this query: their request component is stripped from clients.
            foreach (var (use, timing, request, transform) in SystemAPI
                         .Query<RefRW<SkillUse>, RefRO<SkillTiming>, RefRW<MonsterSkillRequest>, RefRW<LocalTransform>>()
                         .WithAll<Simulate, MonsterTag>())
            {
                Step(ref use.ValueRW, timing.ValueRO, request.ValueRO.Wants, request.ValueRO.Aim,
                     ref transform.ValueRW, deltaTime, isServer);
                request.ValueRW.Wants = false;
            }
        }

        private static void Step(ref SkillUse use, in SkillTiming timing, bool wants, float2 aim,
                                 ref LocalTransform transform, float deltaTime, bool isServer)
        {
            SkillUseState s = use.ToState();
            SkillUseTick tick = SkillUseMath.Tick(ref s, wants, GroundConvert.ToGround(aim), timing.UseTime,
                                                  timing.ReleaseFraction, deltaTime);
            if (tick.Started > 0)
                transform.Rotation = FacingMath.Toward(transform.Rotation, transform.Position, aim);

            use.SetState(s);
            use.ReleasesThisTick = isServer ? (byte)math.min(tick.Releases, byte.MaxValue) : (byte)0;
        }
    }
}
