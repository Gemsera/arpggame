using Game.Core.Combat;
using Unity.Entities;
using Unity.Transforms;

namespace Game.Combat
{
    /// <summary>Server only: a dead player's countdown to respawning, added by <see cref="DeathSystem"/>.</summary>
    public struct PlayerRespawnTimer : IComponentData
    {
        /// <summary>Seconds left until the player respawns.</summary>
        public float Remaining;
    }

    /// <summary>
    /// Server: counts down dead players' <see cref="PlayerRespawnTimer"/>s and respawns them at the
    /// <see cref="PlayerSpawner"/>'s position with full life and plates (the maximums stay what the character's stats
    /// make them). The owning client's prediction snaps to the new position with the next snapshot.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(DeathSystem))]
    public sealed partial class PlayerRespawnSystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate<PlayerRespawnTimer>();
        }

        protected override void OnUpdate()
        {
            float deltaTime = SystemAPI.Time.DeltaTime;
            PlayerSpawner spawner;
            bool hasSpawner = SystemAPI.TryGetSingleton(out spawner);
            var ecb = new EntityCommandBuffer(Unity.Collections.Allocator.Temp);

            foreach (var (timer, life, transform, entity) in SystemAPI
                         .Query<RefRW<PlayerRespawnTimer>, RefRW<CombatLife>, RefRW<LocalTransform>>()
                         .WithAll<Player>().WithEntityAccess())
            {
                timer.ValueRW.Remaining -= deltaTime;
                if (timer.ValueRO.Remaining > 0f)
                    continue;

                CombatLife l = life.ValueRO;
                l.Life = LifeMath.Create(l.Life.Maximum);
                l.Plates = PlateMath.Create(l.Plates.Maximum);
                life.ValueRW = l;

                if (hasSpawner)
                    transform.ValueRW.Position = spawner.Position;
                ecb.RemoveComponent<PlayerRespawnTimer>(entity);
            }

            ecb.Playback(EntityManager);
            ecb.Dispose();
        }
    }
}
