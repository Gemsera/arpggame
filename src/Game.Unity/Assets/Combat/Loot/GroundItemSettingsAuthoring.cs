using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Put one in the combat subscene: the prefab every dropped item spawns as for now.</summary>
    [DisallowMultipleComponent]
    public sealed class GroundItemSettingsAuthoring : MonoBehaviour
    {
        [Tooltip("The ground item prefab: Ghost Authoring Component (Interpolated, no owner, Optimization Mode Static) " +
                 "plus Ground Item Authoring, with a small placeholder mesh.")]
        public GameObject groundItemPrefab;

        private sealed class Baker : Baker<GroundItemSettingsAuthoring>
        {
            public override void Bake(GroundItemSettingsAuthoring authoring)
            {
                Entity entity = GetEntity(TransformUsageFlags.None);
                AddComponent(entity, new GroundItemPrefab
                {
                    Prefab = authoring.groundItemPrefab != null
                        ? GetEntity(authoring.groundItemPrefab, TransformUsageFlags.Dynamic)
                        : Entity.Null,
                });
            }
        }
    }
}
