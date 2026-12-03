using System;

namespace Game.Core.Skills
{
    /// <summary>
    /// The base damage a skill compiles from, apart from the entries: the attack weapon for attacks, and a multiplier
    /// on a spell's base damage. A character uses its main hand and a multiplier of 1; a monster uses the attack from
    /// its data and its level's damage multiplier for both.
    /// </summary>
    /// <remarks>
    /// The multiplier scales only the spell's own base damage (skill_fire_damage...), like a weapon is an attack's base.
    /// Added damage, the character's or the skill's own, isn't touched by it; increased and more damage come only through stats.
    /// </remarks>
    public readonly struct SkillBase
    {
        /// <summary>The weapon attacks use, or null for none. Spells ignore it.</summary>
        public AttackWeapon Weapon { get; }

        /// <summary>
        /// Multiplies a spell's base damage; attacks ignore it. Greater than 0. <c>default(SkillBase)</c> has 0 here, so
        /// the compiler refuses it: build one with the constructor.
        /// </summary>
        public double SpellBaseMultiplier { get; }

        public SkillBase(AttackWeapon weapon, double spellBaseMultiplier = 1.0)
        {
            if (!(spellBaseMultiplier > 0.0) || double.IsInfinity(spellBaseMultiplier))
                throw new ArgumentOutOfRangeException(nameof(spellBaseMultiplier), spellBaseMultiplier,
                    "The spell base multiplier must be finite and greater than 0.");
            Weapon = weapon;
            SpellBaseMultiplier = spellBaseMultiplier;
        }

        /// <summary>No weapon, multiplier 1: what a character without a main hand uses.</summary>
        public static SkillBase None => new SkillBase(null);

        /// <summary>False for <c>default(SkillBase)</c>.</summary>
        public bool IsValid => SpellBaseMultiplier > 0.0;
    }
}
