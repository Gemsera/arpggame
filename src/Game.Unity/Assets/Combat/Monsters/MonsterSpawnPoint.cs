using Game.Core.Loot;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Game.Combat
{
    /// <summary>
    /// Baked from <see cref="MonsterSpawnPointAuthoring"/> in the combat subscene: which monsters to spawn there, how many,
    /// and with which prefab. The server spawns each point once (<see cref="MonsterSystem"/>).
    /// </summary>
    public struct MonsterSpawnPoint : IComponentData
    {
        /// <summary>The spawn point's GameObject name, for logs.</summary>
        public FixedString64Bytes Name;

        /// <summary>The baked monster ghost prefab; Entity.Null if none was assigned.</summary>
        public Entity Prefab;

        /// <summary>A monster id from data/monsters.</summary>
        public FixedString64Bytes MonsterId;

        public int Count;
        public int Level;
        public MonsterRarity Rarity;

        /// <summary>The ring's center.</summary>
        public float3 Position;

        /// <summary>The ring's radius; 0 puts them all on the center.</summary>
        public float Radius;
    }

    /// <summary>Server only: added to a spawn point once it has spawned (or failed to), so it's done once.</summary>
    public struct MonsterSpawnPointDone : IComponentData
    {
    }
}
