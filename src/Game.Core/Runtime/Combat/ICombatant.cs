using Game.Core.Stats;

namespace Game.Core.Combat
{
    /// <summary>
    /// Something that can be hit, in ordinary code: its compiled stats (for its defences), its life, and its plates if it
    /// has any. Monsters and the player both are; ECS code holds the same state as plain structs and calls
    /// <see cref="DamageTaken.Apply(ref LifeState, ref PlateState, in PlateRules, bool, in DamageAmounts, Ailment)"/>
    /// directly.
    /// </summary>
    public interface ICombatant
    {
        CompiledStats Stats { get; }
        LifePool Life { get; }

        /// <summary>Null for something without plates (monsters, for now).</summary>
        PlatePool Plates { get; }
    }
}
