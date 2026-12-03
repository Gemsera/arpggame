using System;
using System.Collections.Generic;

namespace Game.Core.Skills
{
    /// <summary>The damage types of the design doc. Each decides which defence applies to it.</summary>
    public enum DamageType : byte
    {
        Physical,
        Fire,
        Cold,
        Lightning,
        Chaos,
    }

    /// <summary>
    /// The stats each damage type uses, by id. A stat that isn't in the data simply gives that type nothing
    /// (only physical and fire have all three so far).
    /// </summary>
    public static class DamageTypes
    {
        /// <summary>Every damage type, in enum order.</summary>
        public static readonly IReadOnlyList<DamageType> All = (DamageType[])Enum.GetValues(typeof(DamageType));

        /// <summary>
        /// The character's added damage of this type (a range stat, e.g. "fire_damage"). For a skill, its entries are
        /// scaled by damage effectiveness, the skill's base damage and an attack's weapon damage are added to it, and
        /// its compiled value is the skill's damage of this type.
        /// </summary>
        public static string AddedStatId(DamageType type) => Prefix(type) + "_damage";

        /// <summary>A spell's base damage of this type, from its level table (a skill stat, e.g. "skill_fire_damage").</summary>
        public static string SkillBaseStatId(DamageType type) => "skill_" + Prefix(type) + "_damage";

        /// <summary>A weapon's damage of this type, a local property (e.g. "local_fire_damage").</summary>
        public static string WeaponStatId(DamageType type) => "local_" + Prefix(type) + "_damage";

        private static string Prefix(DamageType type)
        {
            switch (type)
            {
                case DamageType.Physical: return "physical";
                case DamageType.Fire: return "fire";
                case DamageType.Cold: return "cold";
                case DamageType.Lightning: return "lightning";
                case DamageType.Chaos: return "chaos";
                default: throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown damage type.");
            }
        }
    }
}
