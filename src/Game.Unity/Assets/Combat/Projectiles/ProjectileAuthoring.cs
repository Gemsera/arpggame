using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Goes on the projectile prefab, next to the Ghost Authoring Component (Interpolated, no owner). Its numbers are
    /// set by the server at release from the skill and the caster.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProjectileAuthoring : MonoBehaviour
    {
        private sealed class Baker : Baker<ProjectileAuthoring>
        {
            public override void Bake(ProjectileAuthoring authoring)
            {
                Entity entity = GetEntity(TransformUsageFlags.Dynamic);
                AddComponent(entity, new Projectile { Owner = Entity.Null, SkillIndex = -1 });
            }
        }
    }
}
