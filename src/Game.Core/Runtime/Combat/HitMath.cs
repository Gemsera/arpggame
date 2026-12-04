using System;
using System.Diagnostics;
using Game.Core.Data;
using Game.Core.Skills;
using Game.Core.Stats;

namespace Game.Core.Combat
{
    /// <summary>
    /// What resolving a hit gave: whether it hit and crit, the chances used, the damage rolled (after the crit
    /// multiplier, before mitigation), armour's reduction, and the final damage (after armour, resistances and
    /// rounding) that goes on to plates and life. Blittable.
    /// </summary>
    public readonly struct HitResult
    {
        public bool IsHit { get; }
        public bool IsCrit { get; }

        /// <summary>The hit chance used, in percent; 100 for a hit that always hits.</summary>
        public double HitChance { get; }

        /// <summary>The crit chance used, in percent, after clamping to 0..100; 0 for a miss.</summary>
        public double CritChance { get; }

        /// <summary>Damage rolled per type, with the crit multiplier; zero for a miss.</summary>
        public DamageAmounts Rolled { get; }

        /// <summary>The share of physical damage armour removed, 0 to the armour cap (0.9 = 90%).</summary>
        public double ArmourReduction { get; }

        /// <summary>Damage after armour, resistances and rounding: what plates and life take. Zero for a miss.</summary>
        public DamageAmounts Final { get; }

        internal HitResult(bool isHit, bool isCrit, double hitChance, double critChance, in DamageAmounts rolled,
                           double armourReduction, in DamageAmounts final)
        {
            IsHit = isHit;
            IsCrit = isCrit;
            HitChance = hitChance;
            CritChance = critChance;
            Rolled = rolled;
            ArmourReduction = armourReduction;
            Final = final;
        }
    }

    /// <summary>
    /// Hit resolution as pure functions over plain structs: numbers in, numbers out, a <see cref="RandomState"/> passed
    /// by <c>ref</c>, no classes, lists or allocations. Runs in ordinary code now, and inside ECS systems and
    /// Burst-compiled jobs on the server later.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="Resolve"/> goes: the hit roll (skipped for hits that always hit), the crit roll, one damage roll per type
    /// the hit deals (in <see cref="DamageType"/> order), the crit multiplier, armour on physical (against the
    /// crit-boosted physical damage, as in PoE), each other type's resistance (clamped between the floor and its
    /// maximum), then each type rounded down to its decimals. The random numbers are drawn in that fixed order, so the
    /// same seed gives the same hit; a miss draws one number.
    /// </para>
    /// <para>
    /// Bad inputs (NaN accuracy, empty rules, an unseeded random state) throw in DEBUG builds with constant messages
    /// (Burst accepts them) and are compiled out of release builds, where negative evasion, armour and accuracy count
    /// as 0. Each type's rolled damage is capped at <see cref="MaxHitDamage"/>, and resistances above 100 take a type to
    /// 0; damage after resistances is capped the same way, so finite inputs always give finite, non-negative damage.
    /// </para>
    /// </remarks>
    public static class HitMath
    {
        /// <summary>
        /// An overflow safety limit, not a balance value: the most damage of one type a hit can have, after the crit
        /// multiplier and again after resistances. It sits far above any damage the game will ever deal, and only exists
        /// so extreme inputs (huge damage times a huge crit multiplier, a very low resistance floor) stay finite through
        /// armour, resistances and rounding instead of turning into infinity. Don't tune it, and don't use it as a damage cap.
        /// </summary>
        public const double MaxHitDamage = 1e15;

        /// <summary>
        /// The chance in percent that a hit with this accuracy lands against this evasion:
        /// accuracy × accuracy factor × 100 / (accuracy + (evasion × evasion factor) ^ exponent), clamped between the
        /// rules' min and max. No accuracy gives the min.
        /// </summary>
        public static double HitChance(double accuracy, double evasion, in CombatRules rules)
        {
            CheckRules(rules);
            CheckFinite(accuracy);
            CheckFinite(evasion);

            double chance;
            if (!(accuracy > 0.0))
            {
                chance = rules.HitChanceMin;
            }
            else
            {
                double ev = evasion > 0.0 ? Math.Pow(evasion * rules.EvasionFactor, rules.EvasionExponent) : 0.0;
                // The same curve divided through by accuracy, so huge accuracy can't overflow into infinity / infinity.
                chance = rules.AccuracyFactor * 100.0 / (1.0 + ev / accuracy);
            }
            return Clamp(chance, rules.HitChanceMin, rules.HitChanceMax);
        }

        /// <summary>
        /// Rolls whether something with this chance (percent) happens. The one place hits are rolled, so streak
        /// smoothing can go here later. Always draws one number.
        /// </summary>
        public static bool RollHit(double chancePercent, ref RandomState random)
        {
            CheckRandom(random);
            return random.NextDouble() * 100.0 < chancePercent;
        }

        /// <summary>Rolls a crit; the chance is clamped to 0..100. Always draws one number.</summary>
        public static bool RollCrit(double chancePercent, ref RandomState random)
        {
            CheckRandom(random);
            return random.NextDouble() * 100.0 < Clamp(chancePercent, 0.0, 100.0);
        }

        /// <summary>A uniform roll between min and max (min if max isn't above it). Always draws one number.</summary>
        public static double RollDamage(double min, double max, ref RandomState random)
        {
            CheckRandom(random);
            double roll = random.NextDouble();
            return max > min ? min + (max - min) * roll : min;
        }

        /// <summary>
        /// The share of a physical hit armour removes: armour / (armour + damage factor × hit), capped at the rules'
        /// max reduction. 0 for no armour or no hit. Returned as a fraction (0.5 = 50%).
        /// </summary>
        public static double ArmourReduction(double armour, double physicalHit, in CombatRules rules)
        {
            CheckRules(rules);
            if (!(armour > 0.0) || !(physicalHit > 0.0))
                return 0.0;
            double reduction = armour / (armour + rules.ArmourDamageFactor * physicalHit);
            double cap = rules.ArmourMaxReduction / 100.0;
            return reduction < cap ? reduction : cap;
        }

        /// <summary>A resistance as it applies: clamped to its maximum, then to the rules' floor. In percent.</summary>
        public static double EffectiveResistance(double resistance, double maximum, in CombatRules rules)
        {
            CheckRules(rules);
            double r = resistance < maximum ? resistance : maximum;
            return r > rules.ResistanceFloor ? r : rules.ResistanceFloor;
        }

        /// <summary>
        /// Resolves one hit (see the class remarks for the order). The random state moves on by the numbers drawn.
        /// </summary>
        public static HitResult Resolve(in AttackerHit attacker, in DefenderDefences defender, in CombatRules rules,
                                        ref RandomState random)
        {
            CheckRules(rules);
            CheckRandom(random);

            double hitChance = attacker.AlwaysHits ? 100.0 : HitChance(attacker.Accuracy, defender.Evasion, rules);
            if (!attacker.AlwaysHits && !RollHit(hitChance, ref random))
                return new HitResult(false, false, hitChance, 0.0, DamageAmounts.Zero, 0.0, DamageAmounts.Zero);

            double critChance = Clamp(attacker.CriticalChance, 0.0, 100.0);
            bool crit = RollCrit(critChance, ref random);
            double critFactor = crit ? (attacker.CriticalMultiplier > 0.0 ? attacker.CriticalMultiplier / 100.0 : 0.0) : 1.0;

            double physical = Cap(Roll(attacker.PhysicalMin, attacker.PhysicalMax, ref random) * critFactor);
            double fire = Cap(Roll(attacker.FireMin, attacker.FireMax, ref random) * critFactor);
            double cold = Cap(Roll(attacker.ColdMin, attacker.ColdMax, ref random) * critFactor);
            double lightning = Cap(Roll(attacker.LightningMin, attacker.LightningMax, ref random) * critFactor);
            double chaos = Cap(Roll(attacker.ChaosMin, attacker.ChaosMax, ref random) * critFactor);
            var rolled = new DamageAmounts(physical, fire, cold, lightning, chaos);

            double armour = ArmourReduction(defender.Armour, physical, rules);
            DamageDecimals decimals = attacker.Decimals;
            var final = new DamageAmounts(
                RoundDown(physical * (1.0 - armour), decimals.Physical),
                RoundDown(Mitigate(fire, DamageType.Fire, defender, rules), decimals.Fire),
                RoundDown(Mitigate(cold, DamageType.Cold, defender, rules), decimals.Cold),
                RoundDown(Mitigate(lightning, DamageType.Lightning, defender, rules), decimals.Lightning),
                RoundDown(Mitigate(chaos, DamageType.Chaos, defender, rules), decimals.Chaos));

            return new HitResult(true, crit, hitChance, critChance, rolled, armour, final);
        }

        /// <summary>
        /// Rounds down to a number of decimals (0 to 4), with the tolerance stat rounding uses, so 0.29999999999999 at 2
        /// decimals gives 0.3 rather than 0.29. Never below 0.
        /// </summary>
        public static double RoundDown(double value, int decimals)
        {
            if (!(value > 0.0))
                return 0.0;
            double scale = 1.0;
            for (int i = 0; i < decimals; i++)
                scale *= 10.0;
            return Math.Floor(value * scale + StatFormula.RoundingEpsilon) / scale;
        }

        // 0 for NaN or below, MaxHitDamage for anything above it (infinity included).
        private static double Cap(double damage)
        {
            if (!(damage > 0.0))
                return 0.0;
            return damage < MaxHitDamage ? damage : MaxHitDamage;
        }

        // A type with no damage draws nothing, so adding a type to a skill doesn't shift other skills' rolls.
        private static double Roll(double min, double max, ref RandomState random)
            => max > 0.0 ? RollDamage(min > 0.0 ? min : 0.0, max, ref random) : 0.0;

        private static double Mitigate(double damage, DamageType type, in DefenderDefences defender, in CombatRules rules)
        {
            if (!(damage > 0.0))
                return 0.0;
            double res = EffectiveResistance(defender.Resistance(type), defender.MaxResistance(type), rules);
            // A resistance above 100 (a raised cap) blocks the type, never heals; a very low floor can't overflow.
            return Cap(damage * (1.0 - res / 100.0));
        }

        private static double Clamp(double value, double min, double max)
        {
            if (!(value > min))
                return min; // NaN too
            return value < max ? value : max;
        }

        // --- DEBUG-only checks: compiled out of release builds (constant messages for Burst) ---

        [Conditional("DEBUG")]
        private static void CheckRules(in CombatRules rules)
        {
            if (rules.IsEmpty)
                throw new ArgumentException("Combat rules are empty: no combat data was loaded.", nameof(rules));
        }

        [Conditional("DEBUG")]
        private static void CheckRandom(in RandomState random)
        {
            if (!random.IsSeeded)
                throw new ArgumentException("The random state was never seeded; create it with RandomState.Create.", nameof(random));
        }

        [Conditional("DEBUG")]
        private static void CheckFinite(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Accuracy and evasion must be finite.");
        }
    }
}
