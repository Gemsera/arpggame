using Unity.Entities;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>Marks a player character's ghost (baked on the player prefab, so both worlds have it).</summary>
    public struct Player : IComponentData
    {
    }

    /// <summary>
    /// How fast the player moves, in world units per second: the server writes it from the character's
    /// movement_speed stat whenever the character changes (<see cref="PlayerCharacterSystem"/>). It's a ghost
    /// field, so the owning client gets it in the snapshot and predicts with exactly the server's value; on a
    /// rollback it's restored with the transform. Only the owner predicts the player, so only the owner gets it.
    /// </summary>
    [GhostComponent(SendTypeOptimization = GhostSendType.OnlyPredictedClients)]
    public struct MoveSpeed : IComponentData
    {
        [GhostField] public float Value;
    }

    /// <summary>
    /// Only for the owning client: the character's level and compiled (rounded down) attributes, which the inventory UI
    /// compares item requirements with. The server writes it whenever the character changes
    /// (<see cref="PlayerCharacterSystem"/>). Only the owner predicts the player, so only the owner gets it.
    /// </summary>
    [GhostComponent(SendTypeOptimization = GhostSendType.OnlyPredictedClients)]
    public struct OwnerAttributes : IComponentData
    {
        [GhostField] public int Level;
        [GhostField] public int Strength;
        [GhostField] public int Dexterity;
        [GhostField] public int Intelligence;
    }

    /// <summary>
    /// Server only: links a player entity to its character in <see cref="PlayerCharacterSystem"/>'s roster.
    /// A cleanup component, so it outlives the entity: when the player is destroyed (its connection closed), the
    /// system sees the leftover component, removes the character and then the component.
    /// </summary>
    public struct PlayerCharacterLink : ICleanupComponentData
    {
        public int NetworkId;
    }
}
