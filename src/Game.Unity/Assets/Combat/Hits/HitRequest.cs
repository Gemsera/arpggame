using Game.Core.Combat;
using Game.Core.Loot;
using Game.Core.Skills;
using Unity.Collections;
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
    /// Server only: one resolved hit, for whoever shows or sends it: <see cref="CombatEventSystem"/> sends it to clients
    /// (and clears the buffer), <see cref="HitLogSystem"/> can log it, <see cref="DeathSystem"/> acts on kills.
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

        /// <summary>
        /// The damage type that dealt the most, from <see cref="Damage"/> as clients receive it
        /// (<see cref="CombatEventMath.AsSent"/>). Server only: clients work it out from the sent amounts.
        /// </summary>
        public DamageType MainType;

        /// <summary>This hit killed the target.</summary>
        public bool Killed;

        /// <summary>
        /// How it died, when <see cref="Killed"/>: <see cref="MainType"/>, the ailment, the overkill and the overkill as a
        /// fraction of the target's maximum life.
        /// </summary>
        public DeathInfo Death;
    }

    /// <summary>
    /// Server only: one death, for whoever shows or sends it, with everything the client needs to show it after the
    /// entity is gone (a dead monster is removed at once): where it was, which way it faced, how it died, and its gib
    /// set for the layered death effect.
    /// </summary>
    public struct DeathEvent : IBufferElementData
    {
        public Entity Target;

        /// <summary>The dead entity's world position.</summary>
        public float3 Position;

        /// <summary>The ground direction (x, z) it faced, length 1.</summary>
        public float2 Facing;

        /// <summary>How it died, including <see cref="DeathInfo.OverkillFraction"/> (overkill / maximum life).</summary>
        public DeathInfo Death;

        /// <summary>The gib set id (data/death_effects); empty means the table's default (players, monsters without one).</summary>
        public FixedString32Bytes GibSet;

        /// <summary>A player died (it respawns) rather than a monster (it's removed).</summary>
        public bool IsPlayer;

        /// <summary>Server only: a monster died, so <see cref="GroundItemSystem"/> rolls its loot.</summary>
        public bool DropsLoot;

        /// <summary>Server only: the dead monster's level (the loot's item level), when <see cref="DropsLoot"/>.</summary>
        public int LootLevel;

        /// <summary>Server only: the dead monster's rarity, when <see cref="DropsLoot"/>.</summary>
        public MonsterRarity LootRarity;
    }

    /// <summary>
    /// Server only: marks the one entity that holds the <see cref="HitRequest"/>, <see cref="HitEvent"/> and
    /// <see cref="DeathEvent"/> buffers.
    /// </summary>
    public struct CombatQueues : IComponentData
    {
    }
}
