using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Put one in the combat subscene. Players appear at this GameObject's position. The class and level settings
    /// stand in for class choice, which comes later.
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

        private sealed class Baker : Baker<PlayerSpawnerAuthoring>
        {
            public override void Bake(PlayerSpawnerAuthoring authoring)
            {
                Entity entity = GetEntity(TransformUsageFlags.None);
                Transform transform = GetComponent<Transform>(); // through the baker, so moving it re-bakes

                var classId = new FixedString64Bytes();
                classId.CopyFromTruncated(authoring.defaultClassId?.Trim() ?? "");

                AddComponent(entity, new PlayerSpawner
                {
                    Prefab = authoring.playerPrefab != null
                        ? GetEntity(authoring.playerPrefab, TransformUsageFlags.Dynamic)
                        : Entity.Null,
                    Position = transform.position,
                    DefaultClassId = classId,
                    Level = authoring.level,
                });
            }
        }
    }
}
