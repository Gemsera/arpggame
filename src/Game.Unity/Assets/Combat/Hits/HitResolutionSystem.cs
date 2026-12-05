using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Skills;
using Unity.Entities;

namespace Game.Combat
{
    /// <summary>
    /// Server: the one place hits are resolved. Each tick it takes the queued <see cref="HitRequest"/>s in order and, for
    /// each target still alive: resolves the hit (<see cref="HitMath.Resolve"/>, rolls from the combat random stream),
    /// applies the damage to plates and life (<see cref="DamageTaken.Apply"/>), and adds a <see cref="HitEvent"/>. Misses
    /// make an event too. Owns the entity that holds the request and event buffers.
    /// </summary>
    /// <remarks>Runs after the hit sources (<see cref="ProjectileMovementSystem"/>, <see cref="SkillReleaseSystem"/>), in the same tick.</remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(SkillReleaseSystem))]
    public sealed partial class HitResolutionSystem : SystemBase
    {
        protected override void OnCreate()
        {
            Entity queues = EntityManager.CreateEntity(typeof(CombatQueues));
            EntityManager.AddBuffer<HitRequest>(queues);
            EntityManager.AddBuffer<HitEvent>(queues);
            EntityManager.AddBuffer<DeathEvent>(queues);
            EntityManager.SetName(queues, "CombatQueues");

            RequireForUpdate<CombatQueues>();
            RequireForUpdate<ServerRandom>();
        }

        protected override void OnUpdate()
        {
            DynamicBuffer<HitRequest> requests = SystemAPI.GetSingletonBuffer<HitRequest>();
            if (requests.Length == 0)
                return;

            GameData data = GameDataSystem.Get(World);
            if (data == null)
            {
                requests.Clear();
                return;
            }

            CombatRules rules = data.CombatRules;
            DynamicBuffer<HitEvent> events = SystemAPI.GetSingletonBuffer<HitEvent>();
            RefRW<ServerRandom> random = SystemAPI.GetSingletonRW<ServerRandom>();

            for (int i = 0; i < requests.Length; i++)
            {
                HitRequest request = requests[i];
                Entity target = request.Target;
                if (!EntityManager.HasComponent<CombatLife>(target) || !EntityManager.HasComponent<CombatDefences>(target))
                    continue; // gone, or not something that can be hit

                CombatLife life = EntityManager.GetComponentData<CombatLife>(target);
                if (life.Life.IsDead)
                    continue; // already dead: no roll, no event
                CombatDefences defences = EntityManager.GetComponentData<CombatDefences>(target);

                HitResult result = HitMath.Resolve(request.Hit, defences.Defences, rules, ref random.ValueRW.Combat);
                DamageTakenResult taken = default;
                if (result.IsHit)
                {
                    taken = DamageTaken.Apply(ref life.Life, ref life.Plates, defences.PlateRules, life.HasPlates,
                                              result.Final, Ailment.None);
                    EntityManager.SetComponentData(target, life);
                }

                // The main type comes from the whole hit (plates and life), as clients will receive it, so the death
                // overlay and the client's damage number colour always agree (CombatEventMath.AsSent). LifeMath's own
                // DeathInfo only saw what got past the plates, so its main type is replaced.
                DamageType mainType = CombatEventMath.AsSent(result.Final).MainType;
                DeathInfo death = taken.Life.Died ? taken.Life.Death.WithMainDamageType(mainType) : default;

                events.Add(new HitEvent
                {
                    Attacker = request.Attacker,
                    Target = target,
                    Position = request.Position,
                    IsHit = result.IsHit,
                    IsCrit = result.IsCrit,
                    Damage = result.Final,
                    MainType = mainType,
                    Killed = taken.Life.Died,
                    Death = death,
                });
            }

            requests.Clear();
        }
    }
}
