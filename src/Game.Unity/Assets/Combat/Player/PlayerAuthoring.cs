using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Goes on the player prefab, next to the Ghost Authoring Component. Bakes the player tag, the movement input
    /// and the movement speed (0 until the server sets it from the character's stats).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerAuthoring : MonoBehaviour
    {
        private sealed class Baker : Baker<PlayerAuthoring>
        {
            public override void Bake(PlayerAuthoring authoring)
            {
                Entity entity = GetEntity(TransformUsageFlags.Dynamic);
                AddComponent<Player>(entity);
                AddComponent<PlayerMoveInput>(entity);
                AddComponent(entity, new MoveSpeed { Value = 0f });
            }
        }
    }
}
