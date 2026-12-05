using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// Server to clients: one resolved hit (<see cref="HitEvent"/>). Sent only by <see cref="CombatEventSystem"/>. The
    /// target is a ghost reference; it can arrive as Entity.Null when the target is already gone (a monster killed by
    /// the same hit), so the hit's world position is sent too. Damage is per type, as floats. There's no main type
    /// field: clients work it out from these floats with Game.Core's rule (DamageAmounts.MainType), the same rule and
    /// the same values the server used (<see cref="CombatEventMath.AsSent"/>).
    /// </summary>
    public struct HitEventRpc : IRpcCommand
    {
        /// <summary>
        /// Who made the hit (for a projectile, its caster), as a ghost reference: Entity.Null when the attacker is gone
        /// or isn't a ghost. Clients use it to tell hits the local player dealt.
        /// </summary>
        public Entity Attacker;

        public Entity Target;
        public float3 Position;
        public bool IsHit;
        public bool IsCrit;
        /// <summary>
        /// Damage per type after mitigation (HitResult.Final): what plates and life took between them, so plate
        /// absorption is included.
        /// </summary>
        public float Physical;
        public float Fire;
        public float Cold;
        public float Lightning;
        public float Chaos;

        /// <summary>This hit killed the target (a death event follows in the same batch).</summary>
        public bool Killed;
    }

    /// <summary>
    /// Server to clients: one death (<see cref="DeathEvent"/>). Sent only by <see cref="CombatEventSystem"/>. A dead
    /// monster is removed at once, so everything needed to show the death travels with it: where, facing which way,
    /// how (main damage type, ailment, overkill, also as a fraction of maximum life), and the gib set id for the layered death effect.
    /// </summary>
    public struct DeathEventRpc : IRpcCommand
    {
        public Entity Target;
        public float3 Position;

        /// <summary>The ground direction (x, z) the dead entity faced.</summary>
        public float2 Facing;

        /// <summary>Game.Core's DamageType value.</summary>
        public byte MainDamageType;

        /// <summary>Game.Core's Ailment value.</summary>
        public byte Ailment;

        public float Overkill;

        /// <summary>Overkill divided by the dead entity's maximum life (0 or more; can be above 1).</summary>
        public float OverkillFraction;

        /// <summary>Gib set id from data/death_effects; empty for the table's default.</summary>
        public FixedString32Bytes GibSet;

        public bool IsPlayer;
    }
}
