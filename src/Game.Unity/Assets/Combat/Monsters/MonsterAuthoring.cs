using Game.Core.Movement;
using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Goes on a monster prefab, next to the Ghost Authoring Component (Interpolated, no owner). Which monster it is comes
    /// from the spawn point, so one prefab can serve several monster types for now. Speed, AI numbers and skill timing
    /// start at 0 and none; the server sets them from data when the monster spawns.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MonsterAuthoring : MonoBehaviour
    {
        private sealed class Baker : Baker<MonsterAuthoring>
        {
            public override void Bake(MonsterAuthoring authoring)
            {
                Entity entity = GetEntity(TransformUsageFlags.Dynamic);
                AddComponent<MonsterTag>(entity);
                AddComponent(entity, new MoveSpeed { Value = 0f });
                AddComponent(entity, new MonsterBrain { Target = Entity.Null });
                AddComponent(entity, new MonsterMoveIntent { Value = MoveIntent.None });
                AddComponent(entity, SkillTiming.None);
                AddComponent(entity, SkillHit.None);
                AddComponent(entity, new CombatSide { Value = CombatSideKind.Monsters });
                AddComponent(entity, new Body());
                AddComponent(entity, new CombatLife());
                AddComponent(entity, new CombatDefences());
                AddComponent(entity, new Health());
                AddComponent(entity, new SkillUse());
                AddComponent(entity, new MonsterSkillRequest());
            }
        }
    }
}
