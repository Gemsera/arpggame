using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// On the ground item prefab, next to its Ghost Authoring Component (Interpolated, no owner, Optimization Mode
    /// Static). The server fills in which item it is when it spawns one.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GroundItemAuthoring : MonoBehaviour
    {
        private sealed class Baker : Baker<GroundItemAuthoring>
        {
            public override void Bake(GroundItemAuthoring authoring)
            {
                Entity entity = GetEntity(TransformUsageFlags.Dynamic);
                AddComponent(entity, new GroundItem());
            }
        }
    }
}
