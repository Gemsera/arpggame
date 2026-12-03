using System;
using Game.Core.Skills;
using Game.Core.Stats;

namespace Game.Core.Monsters
{
    /// <summary>
    /// A monster's own attack base, in place of a weapon: damage per type, attack speed, crit chance, and the item tags
    /// it counts as having, which decide which attack skills it can use. Damage is the unscaled value from data; the
    /// level table's damage column scales it (<see cref="ToWeapon"/>).
    /// </summary>
    public sealed class MonsterAttack
    {
        private readonly double[] _min;
        private readonly double[] _max;

        /// <summary>Item tags (melee_weapon...) the attack counts as having.</summary>
        public TagSet ItemTags { get; }

        public double AttackSpeed { get; }

        public double CriticalChance { get; }

        internal MonsterAttack(TagSet itemTags, double[] min, double[] max, double attackSpeed, double criticalChance)
        {
            ItemTags = itemTags;
            _min = min;
            _max = max;
            AttackSpeed = attackSpeed;
            CriticalChance = criticalChance;
        }

        public double DamageMin(DamageType type) => _min[(int)type];

        public double DamageMax(DamageType type) => _max[(int)type];

        public bool Deals(DamageType type) => _max[(int)type] > 0.0;

        /// <summary>
        /// The attack as an always-active <see cref="AttackWeapon"/>, with damage multiplied by
        /// <paramref name="damageMultiplier"/> (the level table's damage column). Speed and crit don't scale.
        /// </summary>
        public AttackWeapon ToWeapon(double damageMultiplier)
        {
            if (!(damageMultiplier > 0.0) || double.IsInfinity(damageMultiplier))
                throw new ArgumentOutOfRangeException(nameof(damageMultiplier), damageMultiplier,
                    "The damage multiplier must be finite and greater than 0.");
            var min = new double[_min.Length];
            var max = new double[_max.Length];
            for (int t = 0; t < min.Length; t++)
            {
                min[t] = _min[t] * damageMultiplier;
                max[t] = _max[t] * damageMultiplier;
            }
            return new AttackWeapon(ItemTags, min, max, AttackSpeed, CriticalChance);
        }
    }
}
