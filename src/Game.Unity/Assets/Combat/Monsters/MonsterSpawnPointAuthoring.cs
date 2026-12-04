using Game.Core.Loot;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Put in the combat subscene. The server spawns <see cref="count"/> monsters of <see cref="monsterId"/> once, evenly
    /// on a ring of <see cref="radius"/> around this GameObject. Errors (unknown id, bad level, no prefab) are logged
    /// naming this GameObject, and the point spawns nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MonsterSpawnPointAuthoring : MonoBehaviour
    {
        [Tooltip("The monster prefab: Ghost Authoring Component (Interpolated, no owner) plus Monster Authoring.")]
        public GameObject monsterPrefab;

        [Tooltip("Monster id from data/monsters, e.g. cultist.")]
        public string monsterId = "";

        [Min(1)] public int count = 3;

        [Tooltip("A level the monster level table has.")]
        [Min(1)] public int level = 1;

        public MonsterRarity rarity = MonsterRarity.Normal;

        [Tooltip("Radius of the ring the monsters stand on, in world units.")]
        [Min(0f)] public float radius = 2f;

        private sealed class Baker : Baker<MonsterSpawnPointAuthoring>
        {
            public override void Bake(MonsterSpawnPointAuthoring authoring)
            {
                Entity entity = GetEntity(TransformUsageFlags.None);
                Transform transform = GetComponent<Transform>(); // through the baker, so moving it re-bakes

                var name = new FixedString64Bytes();
                name.CopyFromTruncated(authoring.name);
                var monsterId = new FixedString64Bytes();
                monsterId.CopyFromTruncated(authoring.monsterId?.Trim() ?? "");

                AddComponent(entity, new MonsterSpawnPoint
                {
                    Name = name,
                    Prefab = authoring.monsterPrefab != null
                        ? GetEntity(authoring.monsterPrefab, TransformUsageFlags.Dynamic)
                        : Entity.Null,
                    MonsterId = monsterId,
                    Count = authoring.count,
                    Level = authoring.level,
                    Rarity = authoring.rarity,
                    Position = transform.position,
                    Radius = authoring.radius,
                });
            }
        }
    }
}
