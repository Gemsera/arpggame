using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Put one in the combat subscene: the projectile prefab every projectile skill spawns for now (per-skill looks come
    /// later).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProjectileSettingsAuthoring : MonoBehaviour
    {
        [Tooltip("The projectile prefab: Ghost Authoring Component (Interpolated, no owner) plus Projectile Authoring. " +
                 "A sphere of diameter 1: it's scaled to the skill's projectile radius.")]
        public GameObject projectilePrefab;

        private sealed class Baker : Baker<ProjectileSettingsAuthoring>
        {
            public override void Bake(ProjectileSettingsAuthoring authoring)
            {
                Entity entity = GetEntity(TransformUsageFlags.None);
                AddComponent(entity, new ProjectilePrefab
                {
                    Prefab = authoring.projectilePrefab != null
                        ? GetEntity(authoring.projectilePrefab, TransformUsageFlags.Dynamic)
                        : Entity.Null,
                });
            }
        }
    }
}
