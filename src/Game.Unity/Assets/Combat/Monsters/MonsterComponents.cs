using Game.Core.Movement;
using Unity.Entities;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// Marks a monster's ghost (baked on monster prefabs, so both worlds have it). Not called Monster: that's the
    /// Game.Core class each monster entity has on the server (<see cref="MonsterSystem"/>).
    /// </summary>
    public struct MonsterTag : IComponentData
    {
    }

    /// <summary>
    /// Server only: the monster's AI numbers and its current target. The numbers are written by
    /// <see cref="MonsterSystem"/> from data whenever the monster changes; <see cref="MonsterAISystem"/> keeps the target.
    /// Stripped from the client's version of the prefab, so clients never have it.
    /// </summary>
    [GhostComponent(PrefabType = GhostPrefabType.Server)]
    public struct MonsterBrain : IComponentData
    {
        /// <summary>How close a player must come to be noticed; 0 never notices anyone.</summary>
        public float AggroRadius;

        /// <summary>How far the target can get before the monster gives up; 0 never gives up.</summary>
        public float LeashRadius;

        /// <summary>How close the chase comes: the skill's reach × the approach fraction.</summary>
        public float ApproachDistance;

        /// <summary>The first skill's reach: the target is in range within it (U4 casts then).</summary>
        public float Reach;

        /// <summary>The player being chased; Entity.Null when idle.</summary>
        public Entity Target;
    }

    /// <summary>Server only: what the AI decided this tick; <see cref="MonsterMovementSystem"/> moves by it.</summary>
    [GhostComponent(PrefabType = GhostPrefabType.Server)]
    public struct MonsterMoveIntent : IComponentData
    {
        public MoveIntent Value;
    }

    /// <summary>
    /// Server only: links a monster entity to its Game.Core monster in <see cref="MonsterSystem"/>'s roster. A cleanup
    /// component, so it outlives the entity: when the monster is destroyed (from U5, when it dies), the system sees the
    /// leftover component, drops the monster and then the component.
    /// </summary>
    public struct MonsterLink : ICleanupComponentData
    {
    }
}
