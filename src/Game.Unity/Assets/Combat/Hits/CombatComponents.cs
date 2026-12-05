using Game.Core.Combat;
using Unity.Entities;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>Which side an entity fights on. Players hit monsters and monsters hit players: no friendly fire, no PvP.</summary>
    public enum CombatSideKind : byte
    {
        None = 0,
        Players = 1,
        Monsters = 2,
    }

    /// <summary>Server only: the side an entity (or a projectile, at release) fights on.</summary>
    [GhostComponent(PrefabType = GhostPrefabType.Server)]
    public struct CombatSide : IComponentData
    {
        public CombatSideKind Value;

        /// <summary>True if one side may hit the other: both are on a side, and not the same one.</summary>
        public static bool AreEnemies(CombatSideKind a, CombatSideKind b)
            => a != CombatSideKind.None && b != CombatSideKind.None && a != b;
    }

    /// <summary>Server only: the body's circle on the ground, what hits test against. From data, with the combat-rules default.</summary>
    [GhostComponent(PrefabType = GhostPrefabType.Server)]
    public struct Body : IComponentData
    {
        public float Radius;
    }

    /// <summary>
    /// Server only: life and plates during a fight, as Game.Core's structs. This is the truth while fighting: hits go
    /// through <see cref="HitMath.Resolve"/> and the struct version of <see cref="DamageTaken.Apply"/>. Stat changes only
    /// update the maximums (<see cref="CombatBake"/>). The Game.Core objects' life and plate pools aren't used here.
    /// </summary>
    [GhostComponent(PrefabType = GhostPrefabType.Server)]
    public struct CombatLife : IComponentData
    {
        public LifeState Life;
        public PlateState Plates;

        /// <summary>The entity has plates at all (plate_count above 0).</summary>
        public bool HasPlates;
    }

    /// <summary>Server only: what a hit is resolved against, from compiled stats (<see cref="CombatBake"/>).</summary>
    [GhostComponent(PrefabType = GhostPrefabType.Server)]
    public struct CombatDefences : IComponentData
    {
        public DefenderDefences Defences;
        public PlateRules PlateRules;
    }

    /// <summary>
    /// For everyone, for health bars: a compact life fraction and the plate count. The server's exact values stay on the
    /// server (<see cref="CombatLife"/>); the owner gets its exact life in <see cref="OwnerHealth"/>. Written every tick
    /// by <see cref="HealthSyncSystem"/>; netcode only sends changes.
    /// </summary>
    public struct Health : IComponentData
    {
        /// <summary>Current life / maximum life, 0 to 1, to the nearest 0.001.</summary>
        [GhostField(Quantization = 1000)] public float LifeFraction;

        /// <summary>Intact plates (capped at 255 on the wire).</summary>
        [GhostField] public byte Plates;

        /// <summary>Maximum plates (capped at 255 on the wire).</summary>
        [GhostField] public byte MaxPlates;

        /// <summary>
        /// Dead (life ran out). Dead players can't move or use skills until they respawn; prediction reads this flag too,
        /// so the owner's client stops at the same moment. Monsters are removed when they die.
        /// </summary>
        [GhostField] public bool IsDead;
    }

    /// <summary>
    /// Only for the owning client: its exact life, for its own life display. Plates are exact in <see cref="Health"/>.
    /// Floats on the wire; the server keeps the doubles.
    /// </summary>
    [GhostComponent(SendTypeOptimization = GhostSendType.OnlyPredictedClients)]
    public struct OwnerHealth : IComponentData
    {
        [GhostField] public float Life;
        [GhostField] public float MaxLife;
    }
}
