using System;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Skills;
using NUnit.Framework;

namespace Game.Core.Tests.Combat
{
    /// <summary>
    /// Seeded randomized tests: extreme but finite inputs thrown at hit resolution, then the same hits through plates and
    /// life, checking every result stays valid (no NaN, no infinity, nothing negative, states consistent). A failure
    /// message names the seed and iteration, so it can be replayed.
    /// </summary>
    public class CombatFuzzTests
    {
        private const ulong Seed = 20261204;
        private const int Iterations = 20_000;

        private static readonly double[] Damage =
            { 0, 1e-300, 1e-12, 1e-6, 0.01, 1, 37.5, 1e3, 1e6, 1e9, 1e12, 1e15, 1e100, 1e300, -1, -1e6, -1e300 };
        private static readonly double[] CritChance = { -1e9, -1, 0, 5, 50, 99.99, 100, 1e9 };
        private static readonly double[] CritMultiplier = { -1e300, -100, 0, 1, 150, 1e4, 1e300 };
        private static readonly double[] Rating = { -1e300, -1, 0, 1e-300, 1e-6, 1, 50, 1000, 1e6, 1e15, 1e300 };
        private static readonly double[] Resistance = { -1e300, -1e6, -300, -200, -1, 0, 40, 75, 100, 150, 1e6, 1e300 };
        private static readonly double[] Factor = { 1e-6, 0.2, 1, 1.25, 5, 1e6 };
        private static readonly double[] Exponent = { 1e-3, 0.5, 0.9, 1, 3 };
        private static readonly double[] Floor = { 0, -100, -200, -1e6, -1e300 };
        private static readonly double[] LifeMaximum = { 0, 1e-9, 1, 100, 1e6, 1e15, 1e300 };
        private static readonly int[] PlateMaximum = { 0, 1, 3, 10, 1000 };
        private static readonly double[] AbsorbPercent = { 0, 0.5, 50, 99.9, 100 };
        private static readonly double[] PlateStrength = { 0, 1e-9, 1, 1e6, 1e300 };
        private static readonly double[] RegrowSeconds = { 0, 1e-9, 0.5, 2, 1e9 };
        private static readonly double[] Seconds = { 0, 1e-9, 0.016, 1, 1e6, 1e300 };

        private static T Pick<T>(ref RandomState gen, T[] options) => options[gen.NextInt(options.Length)];

        private static CombatRules RandomRules(ref RandomState gen)
        {
            double a = gen.NextDouble() * 100, b = gen.NextDouble() * 100;
            if (gen.NextInt(4) == 0) b = a;                      // sometimes a fixed chance
            return new CombatRules(Math.Min(a, b), Math.Max(a, b), Pick(ref gen, Factor), Pick(ref gen, Factor),
                                   Pick(ref gen, Exponent), Pick(ref gen, Factor), gen.NextInt(3) switch { 0 => 0, 1 => 90, _ => 100 },
                                   Pick(ref gen, Floor));
        }

        private static AttackerHit RandomAttacker(ref RandomState gen)
        {
            double[] min = new double[5], max = new double[5];
            int types = gen.NextInt(6);                          // 0 to 5 types
            for (int i = 0; i < 5; i++)
            {
                if (i >= types && gen.NextInt(2) == 0)
                    continue;
                double x = Pick(ref gen, Damage), y = Pick(ref gen, Damage);
                min[i] = gen.NextInt(5) == 0 ? Math.Max(x, y) : Math.Min(x, y); // sometimes min above max
                max[i] = gen.NextInt(5) == 0 ? Math.Min(x, y) : Math.Max(x, y);
            }
            var decimals = new DamageDecimals(gen.NextInt(5), gen.NextInt(5), gen.NextInt(5), gen.NextInt(5), gen.NextInt(5));
            return new AttackerHit(new DamageAmounts(min[0], min[1], min[2], min[3], min[4]),
                                   new DamageAmounts(max[0], max[1], max[2], max[3], max[4]),
                                   Pick(ref gen, CritChance), Pick(ref gen, CritMultiplier), Pick(ref gen, Rating),
                                   gen.NextInt(3) == 0, decimals);
        }

        private static DefenderDefences RandomDefender(ref RandomState gen)
            => new DefenderDefences(Pick(ref gen, Rating), Pick(ref gen, Rating),
                                    Pick(ref gen, Resistance), Pick(ref gen, Resistance), Pick(ref gen, Resistance), Pick(ref gen, Resistance),
                                    Pick(ref gen, Resistance), Pick(ref gen, Resistance), Pick(ref gen, Resistance), Pick(ref gen, Resistance));

        private static PlateRules RandomPlateRules(ref RandomState gen)
            => new PlateRules(Pick(ref gen, AbsorbPercent), Pick(ref gen, PlateStrength), Pick(ref gen, RegrowSeconds));

        // --- checks ---

        private static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        private static void CheckAmounts(in DamageAmounts d, string what, string where)
        {
            foreach (DamageType type in DamageTypes.All)
            {
                double v = d.Get(type);
                Assert.That(Finite(v) && v >= 0.0, Is.True, $"{where}: {what} {type} = {v}");
            }
        }

        private static void CheckHit(in HitResult r, in CombatRules rules, bool alwaysHits, string where)
        {
            CheckAmounts(r.Rolled, "rolled", where);
            CheckAmounts(r.Final, "final", where);
            Assert.That(Finite(r.HitChance), Is.True, $"{where}: hit chance {r.HitChance}");
            if (alwaysHits)
                Assert.That(r.HitChance, Is.EqualTo(100.0), where);
            else
                Assert.That(r.HitChance, Is.InRange(rules.HitChanceMin, rules.HitChanceMax), where);
            Assert.That(r.CritChance, Is.InRange(0.0, 100.0), where);
            Assert.That(r.ArmourReduction, Is.InRange(0.0, rules.ArmourMaxReduction / 100.0), where);
            foreach (DamageType type in DamageTypes.All)
            {
                Assert.That(r.Rolled.Get(type), Is.LessThanOrEqualTo(HitMath.MaxHitDamage), $"{where}: rolled {type}");
                Assert.That(r.Final.Get(type), Is.LessThanOrEqualTo(HitMath.MaxHitDamage), $"{where}: final {type}");
            }
            if (!r.IsHit)
            {
                Assert.That(r.Final.IsZero && r.Rolled.IsZero && !r.IsCrit, Is.True, $"{where}: a miss dealt damage");
            }
        }

        private static void CheckLife(in LifeState s, string where)
        {
            Assert.That(Finite(s.Maximum) && s.Maximum >= 0.0, Is.True, $"{where}: life maximum {s.Maximum}");
            Assert.That(Finite(s.Current) && s.Current >= 0.0 && s.Current <= s.Maximum, Is.True,
                        $"{where}: life {s.Current} of {s.Maximum}");
            if (s.IsDead)
                Assert.That(s.Current, Is.EqualTo(0.0), $"{where}: dead with life left");
        }

        private static void CheckPlates(in PlateState s, string where)
        {
            Assert.That(s.Maximum, Is.GreaterThanOrEqualTo(0), where);
            Assert.That(s.Intact, Is.InRange(0, s.Maximum), $"{where}: {s}");
            Assert.That(Finite(s.RegrowProgress) && s.RegrowProgress >= 0.0, Is.True, $"{where}: progress {s.RegrowProgress}");
            if (s.IsFull)
                Assert.That(s.RegrowProgress, Is.EqualTo(0.0), $"{where}: full with progress");
        }

        // --- tests ---

        [Test]
        public void Resolve_ExtremeInputs_AlwaysGiveValidResults()
        {
            RandomState gen = RandomState.Create(Seed);
            RandomState hits = RandomState.Create(Seed, 2);

            for (int i = 0; i < Iterations; i++)
            {
                string where = $"seed {Seed}, iteration {i}";
                CombatRules rules = RandomRules(ref gen);
                AttackerHit attacker = RandomAttacker(ref gen);
                DefenderDefences defender = RandomDefender(ref gen);

                HitResult r = HitMath.Resolve(attacker, defender, rules, ref hits);

                CheckHit(r, rules, attacker.AlwaysHits, where);
            }
        }

        [Test]
        public void ExtremeHits_ThroughPlatesAndLife_KeepEveryStateValid()
        {
            RandomState gen = RandomState.Create(Seed, 3);
            RandomState hits = RandomState.Create(Seed, 4);
            int deaths = 0, breaks = 0;

            for (int i = 0; i < Iterations / 4; i++)
            {
                LifeState life = LifeMath.Create(Pick(ref gen, LifeMaximum));
                PlateState plates = PlateMath.Create(Pick(ref gen, PlateMaximum));
                PlateRules plateRules = RandomPlateRules(ref gen);
                bool hasPlates = gen.NextInt(4) != 0;
                CombatRules rules = RandomRules(ref gen);
                AttackerHit attacker = RandomAttacker(ref gen);
                DefenderDefences defender = RandomDefender(ref gen);
                int hitCount = 1 + gen.NextInt(8);
                bool died = false;

                for (int h = 0; h < hitCount; h++)
                {
                    string where = $"seed {Seed}, iteration {i}, hit {h}";
                    HitResult hit = HitMath.Resolve(attacker, defender, rules, ref hits);
                    CheckHit(hit, rules, attacker.AlwaysHits, where);

                    double lifeBefore = life.Current;
                    int intactBefore = plates.Intact;
                    DamageTakenResult taken = DamageTaken.Apply(ref life, ref plates, plateRules, hasPlates, hit.Final, Ailment.None);

                    CheckAmounts(taken.Plates.Absorbed, "absorbed", where);
                    CheckAmounts(taken.Plates.Remaining, "remaining", where);
                    double total = hit.Final.Total, split = taken.Plates.Absorbed.Total + taken.Plates.Remaining.Total;
                    Assert.That(split, Is.EqualTo(total).Within(1e-9 * Math.Max(1.0, total)), $"{where}: absorbed + remaining");
                    Assert.That(Finite(taken.Life.Taken) && taken.Life.Taken >= 0.0 && taken.Life.Taken <= lifeBefore, Is.True,
                                $"{where}: life taken {taken.Life.Taken} of {lifeBefore}");
                    if (taken.Life.Died)
                    {
                        Assert.That(died, Is.False, $"{where}: died twice");
                        Assert.That(Finite(taken.Life.Death.Overkill) && taken.Life.Death.Overkill >= 0.0, Is.True,
                                    $"{where}: overkill {taken.Life.Death.Overkill}");
                        died = true;
                        deaths++;
                    }
                    if (taken.Plates.Broke)
                    {
                        Assert.That(plates.Intact, Is.EqualTo(intactBefore - 1), where);
                        breaks++;
                    }
                    CheckLife(life, where);
                    CheckPlates(plates, where);

                    if (gen.NextInt(3) == 0)
                    {
                        PlateMath.Tick(ref plates, Pick(ref gen, Seconds), plateRules);
                        CheckPlates(plates, where + " after tick");
                    }
                    if (gen.NextInt(10) == 0)
                    {
                        LifeMath.SetMaximum(ref life, Pick(ref gen, LifeMaximum));
                        PlateMath.SetMaximum(ref plates, Pick(ref gen, PlateMaximum));
                        CheckLife(life, where + " after new maximums");
                        CheckPlates(plates, where + " after new maximums");
                    }
                }
            }

            // The inputs reach the interesting paths, not just misses.
            Assert.That(deaths, Is.GreaterThan(0));
            Assert.That(breaks, Is.GreaterThan(0));
        }
    }
}
