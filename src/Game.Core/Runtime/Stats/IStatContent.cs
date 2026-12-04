namespace Game.Core.Stats
{
    /// <summary>
    /// What a <see cref="StatOwner"/> asks its owner for when it rebuilds. A character gives its base, class and
    /// requirement-gated items; a monster its base, rarity and level-scaled grants. The owner's extra sources
    /// (passives, buffs, curses, debug stats) go between the two fill steps, so what depends on them (an item whose
    /// requirement a +strength buff meets) sees them.
    /// </summary>
    public interface IStatContent
    {
        /// <summary>
        /// True if something changed that the owner can't be told about directly (an equipped item was crafted).
        /// Called before every read of <see cref="StatOwner.Version"/> and <see cref="StatOwner.Stats"/>; keep it cheap.
        /// </summary>
        bool PollChanges();

        /// <summary>Adds the fixed grants to an empty collection: the ones that don't depend on anything else.</summary>
        void FillOwn(StatCollection stats);

        /// <summary>
        /// Runs after the extra sources are in: adds what depends on the stats so far (items gated by requirements).
        /// Only called for the owner's own rebuild, never for <see cref="StatOwner.FillWithoutDependents"/>.
        /// </summary>
        void FillDependent(StatCollection stats, StatCompiler compiler);
    }
}
