using Game.Core.Combat;
using Game.Core.Skills;
using Unity.Entities;
using Unity.Mathematics;

namespace Game.Combat
{
    /// <summary>
    /// Server only: one hit waiting to be resolved, added by a hit source (a projectile touching a body, a melee swing).
    /// Every hit goes through this one queue and <see cref="HitResolutionSystem"/>, so how hits are resolved, and what
    /// events they make, lives in one place.
    /// </summary>
    public struct HitRequest : IBufferElementData
    {
        /// <summary>Who made the hit; may no longer exist (a projectile's caster can die or leave).</summary>
        public Entity Attacker;

        public Entity Target;

        /// <summary>The hit to resolve: a projectile's snapshot from release, or the swinging caster's current hit.</summary>
        public AttackerHit Hit;

        /// <summary>The skill's index in the game data's skills (runtime only).</summary>
        public int SkillIndex;

        /// <summary>Where the hit landed in the world.</summary>
        public float3 Position;
    }

    /// <summary>
    /// Server only: one resolved hit, for whoever shows or sends it. In U5a a debug log reads these
    /// (<see cref="HitLogSystem"/>); U5b sends them to clients from one event system.
    /// </summary>
    public struct HitEvent : IBufferElementData
    {
        public Entity Attacker;
        public Entity Target;

        /// <summary>Where the hit landed in the world (the target may be gone by the time anyone reads this).</summary>
        public float3 Position;

        /// <summary>False for a miss (accuracy against evasion); then there's no damage.</summary>
        public bool IsHit;

        public bool IsCrit;

        /// <summary>Damage per type after mitigation: what plates and life took between them.</summary>
        public DamageAmounts Damage;

        /// <summary>The damage type that dealt the most.</summary>
        public DamageType MainType;

        /// <summary>This hit killed the target.</summary>
        public bool Killed;

        /// <summary>How it died, when <see cref="Killed"/>.</summary>
        public DeathInfo Death;
    }

    /// <summary>Server only: marks the one entity that holds the <see cref="HitRequest"/> and <see cref="HitEvent"/> buffers.</summary>
    public struct CombatQueues : IComponentData
    {
    }
}
