using Game.Combat;
using Unity.Collections;
using Unity.Entities;
using Unity.Rendering;

namespace Game.Presentation
{
    /// <summary>
    /// Client: hides dead players. A player ghost's meshes may sit on child entities, so this adds
    /// <see cref="DisableRendering"/> to every entity in the ghost's <see cref="LinkedEntityGroup"/> that renders (has
    /// <see cref="MaterialMeshInfo"/>), or to the ghost itself when it has no group, while <see cref="Health.IsDead"/> is
    /// set, and removes it again after the respawn.
    /// </summary>
    /// <remarks>
    /// Runs in the presentation group, outside prediction, so a prediction rollback can't undo it, and only acts when a
    /// player's shown state differs from its IsDead (tracked with <see cref="HiddenWhileDead"/>), so there is no structural
    /// change on ordinary frames. Runs only in worlds with presentation.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.Presentation)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public sealed partial class DeadPlayerVisibilitySystem : SystemBase
    {
        /// <summary>Client-only marker: this player's rendering is currently disabled because it is dead.</summary>
        public struct HiddenWhileDead : IComponentData
        {
        }

        protected override void OnCreate()
        {
            RequireForUpdate<Player>();
        }

        protected override void OnUpdate()
        {
            var ecb = new EntityCommandBuffer(Allocator.Temp);
            ComponentLookup<MaterialMeshInfo> renders = SystemAPI.GetComponentLookup<MaterialMeshInfo>(true);
            ComponentLookup<DisableRendering> disabled = SystemAPI.GetComponentLookup<DisableRendering>(true);
            BufferLookup<LinkedEntityGroup> groups = SystemAPI.GetBufferLookup<LinkedEntityGroup>(true);

            // Died: hide.
            foreach (var (health, entity) in SystemAPI.Query<RefRO<Health>>()
                         .WithAll<Player>().WithNone<HiddenWhileDead>().WithEntityAccess())
            {
                if (!health.ValueRO.IsDead)
                    continue;
                SetHidden(entity, true, groups, renders, disabled, ecb);
                ecb.AddComponent<HiddenWhileDead>(entity);
            }

            // Respawned: show.
            foreach (var (health, entity) in SystemAPI.Query<RefRO<Health>>()
                         .WithAll<Player, HiddenWhileDead>().WithEntityAccess())
            {
                if (health.ValueRO.IsDead)
                    continue;
                SetHidden(entity, false, groups, renders, disabled, ecb);
                ecb.RemoveComponent<HiddenWhileDead>(entity);
            }

            ecb.Playback(EntityManager);
            ecb.Dispose();
        }

        private static void SetHidden(Entity root, bool hide, BufferLookup<LinkedEntityGroup> groups,
                                      ComponentLookup<MaterialMeshInfo> renders, ComponentLookup<DisableRendering> disabled,
                                      EntityCommandBuffer ecb)
        {
            if (!groups.TryGetBuffer(root, out DynamicBuffer<LinkedEntityGroup> group) || group.Length == 0)
            {
                SetHiddenOne(root, hide, renders, disabled, ecb);
                return;
            }
            for (int i = 0; i < group.Length; i++) // the group includes the root itself
                SetHiddenOne(group[i].Value, hide, renders, disabled, ecb);
        }

        private static void SetHiddenOne(Entity e, bool hide, ComponentLookup<MaterialMeshInfo> renders,
                                         ComponentLookup<DisableRendering> disabled, EntityCommandBuffer ecb)
        {
            if (!renders.HasComponent(e))
                return;
            bool isDisabled = disabled.HasComponent(e);
            if (hide && !isDisabled)
                ecb.AddComponent<DisableRendering>(e);
            else if (!hide && isDisabled)
                ecb.RemoveComponent<DisableRendering>(e);
        }
    }
}
