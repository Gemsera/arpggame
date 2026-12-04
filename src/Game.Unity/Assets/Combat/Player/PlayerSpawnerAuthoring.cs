using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Put one in the combat subscene. Players appear at this GameObject's position. The class, level and skill
    /// settings stand in for class choice and class starting skills, which come later.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerSpawnerAuthoring : MonoBehaviour
    {
        [Tooltip("The player prefab: Ghost Authoring Component (Owner Predicted, Has Owner) plus Player Authoring.")]
        public GameObject playerPrefab;

        [Tooltip("Class id from data/character_classes. Empty: the first class. An unknown id logs an error and uses the first class.")]
        public string defaultClassId = "";

        [Tooltip("Level of new characters.")]
        [Min(1)] public int level = 1;

        [Tooltip("Skill id from data/skills that new characters get, e.g. fireball. Empty: no skill. An unknown id or level logs an error.")]
        public string defaultSkillId = "fireball";

        [Tooltip("Level of that skill.")]
        [Min(1)] public int skillLevel = 1;

        private sealed class Baker : Baker<PlayerSpawnerAuthoring>
        {
            public override void Bake(PlayerSpawnerAuthoring authoring)
            {
                Entity entity = GetEntity(TransformUsageFlags.None);
                Transform transform = GetComponent<Transform>(); // through the baker, so moving it re-bakes

                var classId = new FixedString64Bytes();
                classId.CopyFromTruncated(authoring.defaultClassId?.Trim() ?? "");
                var skillId = new FixedString64Bytes();
                skillId.CopyFromTruncated(authoring.defaultSkillId?.Trim() ?? "");

                AddComponent(entity, new PlayerSpawner
                {
                    Prefab = authoring.playerPrefab != null
                        ? GetEntity(authoring.playerPrefab, TransformUsageFlags.Dynamic)
                        : Entity.Null,
                    Position = transform.position,
                    DefaultClassId = classId,
                    Level = authoring.level,
                    DefaultSkillId = skillId,
                    SkillLevel = authoring.skillLevel,
                });
            }
        }
    }
}
