using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Goes on the player prefab, next to the Ghost Authoring Component. Bakes the player tag, the input, the movement
    /// speed and the skill timing (0 and none until the server sets them from the character), and an idle skill use.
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
                AddComponent<PlayerCommand>(entity);
                AddComponent(entity, new MoveSpeed { Value = 0f });
                AddComponent(entity, SkillTiming.None);
                AddComponent(entity, SkillHit.None);
                AddComponent(entity, new SkillUse());
            }
        }
    }
}
