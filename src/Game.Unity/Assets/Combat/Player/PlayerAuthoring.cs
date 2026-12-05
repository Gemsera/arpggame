using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Goes on the player prefab, next to the Ghost Authoring Component. Bakes the player tag, the input, the movement
    /// speed, skill timing and fight numbers (0 and none until the server sets them from the character), the owner's
    /// attributes (likewise), an idle skill use, and the players' side.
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
                AddComponent(entity, new CombatSide { Value = CombatSideKind.Players });
                AddComponent(entity, new Body());
                AddComponent(entity, new CombatLife());
                AddComponent(entity, new CombatDefences());
                AddComponent(entity, new Health());
                AddComponent(entity, new OwnerHealth());
                AddComponent(entity, new OwnerAttributes());
                AddComponent(entity, new PlayerDeathClock());
                AddComponent(entity, new SkillUse());
            }
        }
    }
}
