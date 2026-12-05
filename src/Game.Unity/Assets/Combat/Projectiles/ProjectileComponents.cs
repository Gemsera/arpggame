using Game.Core.Combat;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// Server only: a flying projectile's state. Clients only see its replicated transform (position, rotation, and the
    /// scale set from the skill's radius) and interpolate it.
    /// </summary>
    [GhostComponent(PrefabType = GhostPrefabType.Server)]
    public struct Projectile : IComponentData
    {
        /// <summary>Who cast it, for the hit's attacker. May no longer exist (the caster can die or leave).</summary>
        public Entity Owner;

        /// <summary>The caster's side at release: it hits only bodies of the other side, so never its caster.</summary>
        public CombatSideKind Side;

        /// <summary>The skill's index in the game data's skills (runtime only).</summary>
        public int SkillIndex;

        /// <summary>The ground direction (x, z) it flies in, length 1.</summary>
        public float2 Direction;

        /// <summary>World units per second.</summary>
        public float Speed;

        /// <summary>Its radius on the ground, for hits; the visual scale is twice this.</summary>
        public float Radius;

        /// <summary>How much farther it may fly before it's removed.</summary>
        public float RemainingDistance;

        /// <summary>
        /// The caster's hit at release, a snapshot: hits are resolved from this, not from the caster's current skill,
        /// so gear changes, death or leaving after the cast don't change what's already in flight.
        /// </summary>
        public AttackerHit Hit;

        /// <summary>False when the caster had no usable hit at release: the projectile flies but deals no damage.</summary>
        public bool HasHit;
    }

    /// <summary>A singleton baked from <see cref="ProjectileSettingsAuthoring"/>: the projectile prefab every skill uses for now.</summary>
    public struct ProjectilePrefab : IComponentData
    {
        /// <summary>The baked projectile ghost prefab; Entity.Null if none was assigned.</summary>
        public Entity Prefab;
    }
}
