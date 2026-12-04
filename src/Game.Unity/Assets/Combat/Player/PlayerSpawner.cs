using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Game.Combat
{
    /// <summary>
    /// A singleton baked from <see cref="PlayerSpawnerAuthoring"/> in the combat subscene: the player prefab, where
    /// players appear, and the character and skill every new player gets until class choice exists.
    /// </summary>
    public struct PlayerSpawner : IComponentData
    {
        /// <summary>The baked player ghost prefab; Entity.Null if none was assigned.</summary>
        public Entity Prefab;

        /// <summary>Where new players appear.</summary>
        public float3 Position;

        /// <summary>The class id new characters get; empty means the first class in data order.</summary>
        public FixedString64Bytes DefaultClassId;

        /// <summary>The level new characters get; below 1 is an error and becomes 1.</summary>
        public int Level;

        /// <summary>The skill id new characters get; empty means no skill (a warning).</summary>
        public FixedString64Bytes DefaultSkillId;

        /// <summary>The level of that skill.</summary>
        public int SkillLevel;
    }
}
