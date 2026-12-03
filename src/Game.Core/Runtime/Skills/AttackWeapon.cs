using System;
using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Skills
{
    /// <summary>
    /// What an attack reads from its weapon: damage per type, attack speed, crit chance, and the item tags that decide
    /// which attack skills can use it (<see cref="SkillDefinition.WeaponTags"/>) and which skill tags it adds to the
    /// skill's context. A character's comes from its main-hand item (<see cref="FromItem"/>); a monster's from its
    /// data. The skill compiler only sees this, so attacks compile the same way for both.
    /// </summary>
    /// <remarks>Immutable. The values are final: the item's local mods, or a monster's level scaling, are already in.</remarks>
    public sealed class AttackWeapon
    {
        private readonly double[] _min;
        private readonly double[] _max;

        /// <summary>Item tags (axe, melee_weapon...), from the item tag registry.</summary>
        public TagSet ItemTags { get; }

        /// <summary>False for an equipped item whose requirements aren't met: attacks with it are unusable.</summary>
        public bool IsActive { get; }

        /// <summary>Attacks per second before the character's attack speed modifiers.</summary>
        public double AttackSpeed { get; }

        /// <summary>Crit chance in percent before the character's crit modifiers.</summary>
        public double CriticalChance { get; }

        /// <param name="itemTags">Item tags, from the item tag registry.</param>
        /// <param name="damageMin">Minimum damage by <see cref="DamageType"/> (one value per type, in enum order). Copied.</param>
        /// <param name="damageMax">Maximum damage by type, each at least its minimum. Copied.</param>
        /// <param name="attackSpeed">0 or more.</param>
        /// <param name="criticalChance">0 or more.</param>
        /// <param name="isActive">False if the weapon is equipped but inactive.</param>
        public AttackWeapon(TagSet itemTags, IReadOnlyList<double> damageMin, IReadOnlyList<double> damageMax,
                            double attackSpeed, double criticalChance, bool isActive = true)
        {
            if (damageMin == null)
                throw new ArgumentNullException(nameof(damageMin));
            if (damageMax == null)
                throw new ArgumentNullException(nameof(damageMax));
            int types = DamageTypes.All.Count;
            if (damageMin.Count != types)
                throw new ArgumentException($"Expected {types} minimums (one per damage type), got {damageMin.Count}.", nameof(damageMin));
            if (damageMax.Count != types)
                throw new ArgumentException($"Expected {types} maximums (one per damage type), got {damageMax.Count}.", nameof(damageMax));

            _min = new double[types];
            _max = new double[types];
            for (int t = 0; t < types; t++)
            {
                double min = damageMin[t], max = damageMax[t];
                if (!IsFiniteNonNegative(min) || !IsFiniteNonNegative(max))
                    throw new ArgumentOutOfRangeException(nameof(damageMin),
                        $"{(DamageType)t} damage must be finite and 0 or more; got {min}-{max}.");
                if (max < min)
                    throw new ArgumentException($"{(DamageType)t} damage maximum {max} is below its minimum {min}.", nameof(damageMax));
                _min[t] = min;
                _max[t] = max;
            }
            if (!IsFiniteNonNegative(attackSpeed))
                throw new ArgumentOutOfRangeException(nameof(attackSpeed), attackSpeed, "Attack speed must be finite and 0 or more.");
            if (!IsFiniteNonNegative(criticalChance))
                throw new ArgumentOutOfRangeException(nameof(criticalChance), criticalChance, "Crit chance must be finite and 0 or more.");

            ItemTags = itemTags;
            AttackSpeed = attackSpeed;
            CriticalChance = criticalChance;
            IsActive = isActive;
        }

        public double DamageMin(DamageType type) => _min[(int)type];

        public double DamageMax(DamageType type) => _max[(int)type];

        /// <summary>True if the weapon deals some damage of this type.</summary>
        public bool Deals(DamageType type) => _max[(int)type] > 0.0;

        /// <summary>
        /// A main-hand item as an attack weapon: its final local damage properties (local_physical_damage...), attack
        /// speed and crit chance, and its base's item tags. A property the item doesn't have counts as 0.
        /// </summary>
        /// <remarks>
        /// Damage is widened from float (<see cref="StatFormula.Widen"/>). Attack speed and crit chance are kept as the
        /// exact float value, because the compiler stores them as float entries again.
        /// </remarks>
        /// <param name="stats">The stat registry the item's properties use.</param>
        public static AttackWeapon FromItem(Item item, bool isActive, StatRegistry stats)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            int types = DamageTypes.All.Count;
            var min = new double[types];
            var max = new double[types];
            foreach (DamageType type in DamageTypes.All)
            {
                if (TryGet(item, stats, DamageTypes.WeaponStatId(type), out ItemProperty damage))
                {
                    min[(int)type] = StatFormula.Widen(damage.Min);
                    max[(int)type] = StatFormula.Widen(damage.Max);
                }
            }
            double speed = TryGet(item, stats, "local_attack_speed", out ItemProperty s) ? s.Min : 0.0;
            double crit = TryGet(item, stats, "local_critical_chance", out ItemProperty c) ? c.Min : 0.0;
            return new AttackWeapon(item.Base.Tags, min, max, speed, crit, isActive);
        }

        private static bool TryGet(Item item, StatRegistry stats, string statId, out ItemProperty property)
        {
            if (stats.TryGetIndex(statId, out int index))
                return item.TryGetProperty(index, out property);
            property = default;
            return false;
        }

        private static bool IsFiniteNonNegative(double value) => value >= 0.0 && !double.IsInfinity(value);
    }
}
