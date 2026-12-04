using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Game.Core.Characters;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using Game.Core.Monsters;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Combat
{
    /// <summary>Hit resolution: the formulas, the clamps, the order of random numbers, and hits with shipped data.</summary>
    public class HitMathTests
    {
        private const double Tol = 1e-9;

        private static readonly CombatRules Rules = new CombatRules(5, 100, 1.25, 0.2, 0.9, 5, 90, -200);

        private static readonly DamageDecimals TwoDecimals = new DamageDecimals(2, 2, 2, 2, 2);

        private static AttackerHit Attacker(double physMin = 0, double physMax = 0, double fireMin = 0, double fireMax = 0,
                                            double crit = 0, double multiplier = 150, double accuracy = 1000,
                                            bool alwaysHits = false, DamageDecimals? decimals = null,
                                            double chaosMin = 0, double chaosMax = 0)
            => new AttackerHit(new DamageAmounts(physMin, fireMin, 0, 0, chaosMin), new DamageAmounts(physMax, fireMax, 0, 0, chaosMax),
                               crit, multiplier, accuracy, alwaysHits, decimals ?? TwoDecimals);

        private static DefenderDefences Defender(double evasion = 0, double armour = 0, double fireRes = 0, double maxFire = 75,
                                                 double chaosRes = 0, double maxChaos = 75)
            => new DefenderDefences(evasion, armour, fireRes, 0, 0, chaosRes, maxFire, 75, 75, maxChaos);

        // --- hit chance ---

        [Test]
        public void HitChance_FollowsTheCurve()
        {
            // 100 × 1.25 × 100 / (100 + (500 × 0.2) ^ 0.9)
            Assert.That(HitMath.HitChance(100, 500, Rules), Is.EqualTo(76.64210251914288).Within(Tol));
        }

        [Test]
        public void HitChance_IsClampedToTheRules()
        {
            Assert.That(HitMath.HitChance(1000, 0, Rules), Is.EqualTo(100.0));        // 125 → max
            Assert.That(HitMath.HitChance(300, 200, Rules), Is.EqualTo(100.0));       // 114.4 → max
            Assert.That(HitMath.HitChance(100, 1e12, Rules), Is.EqualTo(5.0));        // → min
            var tight = new CombatRules(20, 95, 1.25, 0.2, 0.9, 5, 90, -200);
            Assert.That(HitMath.HitChance(1000, 0, tight), Is.EqualTo(95.0));
            Assert.That(HitMath.HitChance(1, 1e12, tight), Is.EqualTo(20.0));
        }

        [TestCase(0.0)]
        [TestCase(-50.0)]
        public void HitChance_WithoutAccuracy_IsTheMinimum(double accuracy)
        {
            Assert.That(HitMath.HitChance(accuracy, 100, Rules), Is.EqualTo(5.0));
        }

        [Test]
        public void HitChance_NegativeEvasion_CountsAsNone()
        {
            Assert.That(HitMath.HitChance(100, -500, Rules), Is.EqualTo(HitMath.HitChance(100, 0, Rules)));
        }

        // --- rolls ---

        [Test]
        public void RollHit_ComparesOneDraw_WithTheChance()
        {
            RandomState random = RandomState.Create(3);
            RandomState copy = random;

            for (int i = 0; i < 100; i++)
                Assert.That(HitMath.RollHit(40, ref random), Is.EqualTo(copy.NextDouble() * 100.0 < 40));
        }

        [Test]
        public void RollHit_ZeroNeverHits_HundredAlwaysHits()
        {
            RandomState random = RandomState.Create(4);
            for (int i = 0; i < 1000; i++)
            {
                Assert.That(HitMath.RollHit(0, ref random), Is.False);
                Assert.That(HitMath.RollHit(100, ref random), Is.True);
            }
        }

        [Test]
        public void RollCrit_ClampsTheChance()
        {
            RandomState random = RandomState.Create(5);
            for (int i = 0; i < 1000; i++)
            {
                Assert.That(HitMath.RollCrit(150, ref random), Is.True);
                Assert.That(HitMath.RollCrit(-10, ref random), Is.False);
            }
        }

        [Test]
        public void RollDamage_IsBetweenMinAndMax_FromOneDraw()
        {
            RandomState random = RandomState.Create(6);
            RandomState copy = random;

            for (int i = 0; i < 1000; i++)
            {
                double roll = HitMath.RollDamage(10, 20, ref random);
                Assert.That(roll, Is.InRange(10.0, 20.0));
                Assert.That(roll, Is.EqualTo(10 + 10 * copy.NextDouble()));
            }
            Assert.That(HitMath.RollDamage(7, 7, ref random), Is.EqualTo(7.0));
            Assert.That(HitMath.RollDamage(7, 3, ref random), Is.EqualTo(7.0));
        }

        [Test]
        public void Rolls_MatchTheirChances_OverManyDraws()
        {
            RandomState random = RandomState.Create(2026);
            int hits = 0, crits = 0;
            const int n = 100_000;

            for (int i = 0; i < n; i++)
            {
                if (HitMath.RollHit(30, ref random))
                    hits++;
                if (HitMath.RollCrit(70, ref random))
                    crits++;
            }

            Assert.That(hits / (double)n, Is.EqualTo(0.30).Within(0.01));
            Assert.That(crits / (double)n, Is.EqualTo(0.70).Within(0.01));
        }

        // --- armour and resistances ---

        [TestCase(1000.0, 100.0, 1000.0 / 1500.0)]
        [TestCase(1000.0, 1000.0, 1000.0 / 6000.0)]
        [TestCase(100000.0, 10.0, 0.9)]   // capped
        [TestCase(0.0, 100.0, 0.0)]
        [TestCase(-500.0, 100.0, 0.0)]
        [TestCase(1000.0, 0.0, 0.0)]
        public void ArmourReduction_DependsOnTheHitsSize_AndIsCapped(double armour, double hit, double expected)
        {
            Assert.That(HitMath.ArmourReduction(armour, hit, Rules), Is.EqualTo(expected).Within(Tol));
        }

        [Test]
        public void ArmourReduction_IsStrongAgainstSmallHits_WeakAgainstBigOnes()
        {
            Assert.That(HitMath.ArmourReduction(500, 10, Rules), Is.GreaterThan(HitMath.ArmourReduction(500, 1000, Rules)));
        }

        [TestCase(75.0, 75.0, 75.0)]
        [TestCase(90.0, 75.0, 75.0)]     // capped
        [TestCase(80.0, 85.0, 80.0)]     // a raised cap
        [TestCase(-50.0, 75.0, -50.0)]
        [TestCase(-300.0, 75.0, -200.0)] // floored
        [TestCase(10.0, -250.0, -200.0)] // a cap below the floor: the floor wins
        public void EffectiveResistance_IsClampedBetweenTheFloorAndItsMaximum(double res, double max, double expected)
        {
            Assert.That(HitMath.EffectiveResistance(res, max, Rules), Is.EqualTo(expected));
        }

        // --- rounding ---

        [TestCase(12.3456, 2, 12.34)]
        [TestCase(0.29999999999999, 2, 0.3)]
        [TestCase(5.999, 0, 5.0)]
        [TestCase(5.999, 4, 5.999)]
        [TestCase(-1.0, 2, 0.0)]
        [TestCase(double.NaN, 2, 0.0)]
        public void RoundDown_RoundsDown_WithTheStatTolerance(double value, int decimals, double expected)
        {
            Assert.That(HitMath.RoundDown(value, decimals), Is.EqualTo(expected).Within(1e-12));
        }

        // --- resolving ---

        [Test]
        public void Resolve_FollowsTheOrderOfDraws()
        {
            AttackerHit attacker = Attacker(physMin: 10, physMax: 20, fireMin: 5, fireMax: 10, crit: 50, multiplier: 200);
            DefenderDefences defender = Defender(armour: 100, fireRes: 40);
            RandomState random = RandomState.Create(77);
            RandomState copy = random;

            HitResult r = HitMath.Resolve(attacker, defender, Rules, ref random);

            double hitDraw = copy.NextDouble(), critDraw = copy.NextDouble(), physDraw = copy.NextDouble(), fireDraw = copy.NextDouble();
            Assert.That(r.IsHit, Is.EqualTo(hitDraw * 100.0 < 100.0)); // chance 100: always true, but still a draw
            Assert.That(r.HitChance, Is.EqualTo(100.0));
            bool crit = critDraw * 100.0 < 50.0;
            Assert.That(r.IsCrit, Is.EqualTo(crit));
            double factor = crit ? 2.0 : 1.0;
            double phys = (10 + 10 * physDraw) * factor;
            double fire = (5 + 5 * fireDraw) * factor;
            Assert.That(r.Rolled.Physical, Is.EqualTo(phys).Within(Tol));
            Assert.That(r.Rolled.Fire, Is.EqualTo(fire).Within(Tol));
            double dr = 100.0 / (100.0 + 5.0 * phys);
            Assert.That(r.ArmourReduction, Is.EqualTo(dr).Within(Tol));
            Assert.That(r.Final.Physical, Is.EqualTo(HitMath.RoundDown(phys * (1.0 - dr), 2)).Within(Tol));
            Assert.That(r.Final.Fire, Is.EqualTo(HitMath.RoundDown(fire * 0.6, 2)).Within(Tol));
            Assert.That(random.NextUInt(), Is.EqualTo(copy.NextUInt())); // exactly four draws
        }

        [Test]
        public void Resolve_SameSeed_SameHit()
        {
            AttackerHit attacker = Attacker(physMin: 10, physMax: 20, crit: 30, accuracy: 200);
            DefenderDefences defender = Defender(evasion: 300, armour: 50);
            RandomState a = RandomState.Create(9), b = RandomState.Create(9);

            for (int i = 0; i < 50; i++)
            {
                HitResult x = HitMath.Resolve(attacker, defender, Rules, ref a);
                HitResult y = HitMath.Resolve(attacker, defender, Rules, ref b);
                Assert.That(y.IsHit, Is.EqualTo(x.IsHit));
                Assert.That(y.IsCrit, Is.EqualTo(x.IsCrit));
                Assert.That(y.Final.Physical, Is.EqualTo(x.Final.Physical));
            }
        }

        [Test]
        public void Resolve_Miss_DrawsOneNumber_AndDealsNothing()
        {
            var neverHit = new CombatRules(0, 0, 1.25, 0.2, 0.9, 5, 90, -200);
            RandomState random = RandomState.Create(10);
            RandomState copy = random;

            HitResult r = HitMath.Resolve(Attacker(physMin: 10, physMax: 20, crit: 100), Defender(), neverHit, ref random);

            Assert.That(r.IsHit, Is.False);
            Assert.That(r.IsCrit, Is.False);
            Assert.That(r.HitChance, Is.EqualTo(0.0));
            Assert.That(r.CritChance, Is.EqualTo(0.0));
            Assert.That(r.Rolled.IsZero, Is.True);
            Assert.That(r.Final.IsZero, Is.True);
            copy.NextDouble();
            Assert.That(random.NextUInt(), Is.EqualTo(copy.NextUInt()));
        }

        [Test]
        public void Resolve_AlwaysHits_SkipsTheHitRoll_EvenWhenNothingCouldHit()
        {
            var neverHit = new CombatRules(0, 0, 1.25, 0.2, 0.9, 5, 90, -200);
            RandomState random = RandomState.Create(11);
            RandomState copy = random;

            HitResult r = HitMath.Resolve(Attacker(fireMin: 10, fireMax: 20, alwaysHits: true, accuracy: 0),
                                          Defender(evasion: 1e9), neverHit, ref random);

            Assert.That(r.IsHit, Is.True);
            Assert.That(r.HitChance, Is.EqualTo(100.0));
            copy.NextDouble(); // crit
            Assert.That(r.Rolled.Fire, Is.EqualTo(10 + 10 * copy.NextDouble()).Within(Tol)); // the second draw, not the third
            Assert.That(random.NextUInt(), Is.EqualTo(copy.NextUInt()));
        }

        [Test]
        public void Resolve_TypesWithoutDamage_DrawNothing()
        {
            RandomState random = RandomState.Create(12);
            RandomState copy = random;

            HitMath.Resolve(Attacker(physMin: 1, physMax: 2), Defender(), Rules, ref random);

            copy.NextDouble(); // hit
            copy.NextDouble(); // crit
            copy.NextDouble(); // physical
            Assert.That(random.NextUInt(), Is.EqualTo(copy.NextUInt()));
        }

        [Test]
        public void Resolve_FixedDamage_StillDrawsItsRoll()
        {
            RandomState random = RandomState.Create(13);
            RandomState copy = random;

            HitResult r = HitMath.Resolve(Attacker(physMin: 50, physMax: 50), Defender(), Rules, ref random);

            Assert.That(r.Final.Physical, Is.EqualTo(50.0));
            copy.NextDouble(); copy.NextDouble(); copy.NextDouble();
            Assert.That(random.NextUInt(), Is.EqualTo(copy.NextUInt()));
        }

        [Test]
        public void Resolve_Crit_MultipliesEveryType()
        {
            RandomState random = RandomState.Create(14);

            HitResult r = HitMath.Resolve(Attacker(physMin: 100, physMax: 100, fireMin: 40, fireMax: 40, crit: 100, multiplier: 150),
                                          Defender(), Rules, ref random);

            Assert.That(r.IsCrit, Is.True);
            Assert.That(r.CritChance, Is.EqualTo(100.0));
            Assert.That(r.Rolled.Physical, Is.EqualTo(150.0));
            Assert.That(r.Rolled.Fire, Is.EqualTo(60.0));
            Assert.That(r.Final.Physical, Is.EqualTo(150.0));
        }

        [TestCase(250.0, 100.0, true)]
        [TestCase(-20.0, 0.0, false)]
        public void Resolve_CritChance_IsClamped(double chance, double used, bool alwaysCrits)
        {
            RandomState random = RandomState.Create(15);
            for (int i = 0; i < 200; i++)
            {
                HitResult r = HitMath.Resolve(Attacker(physMin: 1, physMax: 1, crit: chance), Defender(), Rules, ref random);
                Assert.That(r.CritChance, Is.EqualTo(used));
                Assert.That(r.IsCrit, Is.EqualTo(alwaysCrits));
            }
        }

        [Test]
        public void Resolve_NegativeCritMultiplier_MakesACritDealNothing()
        {
            RandomState random = RandomState.Create(16);

            HitResult r = HitMath.Resolve(Attacker(physMin: 10, physMax: 10, crit: 100, multiplier: -50), Defender(), Rules, ref random);

            Assert.That(r.Final.Physical, Is.EqualTo(0.0));
        }

        [Test]
        public void Resolve_Armour_UsesTheCritBoostedHit()
        {
            DefenderDefences defender = Defender(armour: 1000);
            RandomState random = RandomState.Create(17);

            HitResult crit = HitMath.Resolve(Attacker(physMin: 100, physMax: 100, crit: 100, multiplier: 200), defender, Rules, ref random);
            HitResult normal = HitMath.Resolve(Attacker(physMin: 100, physMax: 100), defender, Rules, ref random);

            Assert.That(crit.ArmourReduction, Is.EqualTo(0.5).Within(Tol));        // 1000 / (1000 + 5 × 200)
            Assert.That(crit.Final.Physical, Is.EqualTo(100.0).Within(Tol));
            Assert.That(normal.ArmourReduction, Is.EqualTo(1000.0 / 1500.0).Within(Tol));
            Assert.That(normal.Final.Physical, Is.EqualTo(33.33).Within(Tol));     // 33.333 rounded down
        }

        [Test]
        public void Resolve_Armour_DoesntTouchOtherTypes()
        {
            RandomState random = RandomState.Create(18);

            HitResult r = HitMath.Resolve(Attacker(fireMin: 100, fireMax: 100), Defender(armour: 100000), Rules, ref random);

            Assert.That(r.Final.Fire, Is.EqualTo(100.0));
            Assert.That(r.ArmourReduction, Is.EqualTo(0.0));
        }

        [TestCase(40.0, 75.0, 60.0)]
        [TestCase(75.0, 75.0, 25.0)]
        [TestCase(90.0, 75.0, 25.0)]
        [TestCase(-50.0, 75.0, 150.0)]
        [TestCase(-300.0, 75.0, 300.0)]
        public void Resolve_Resistance_ScalesFireDamage(double res, double max, double expected)
        {
            RandomState random = RandomState.Create(19);

            HitResult r = HitMath.Resolve(Attacker(fireMin: 100, fireMax: 100), Defender(fireRes: res, maxFire: max), Rules, ref random);

            Assert.That(r.Final.Fire, Is.EqualTo(expected).Within(Tol));
        }

        [Test]
        public void Resolve_ChaosUsesChaosResistance()
        {
            RandomState random = RandomState.Create(20);

            HitResult r = HitMath.Resolve(Attacker(chaosMin: 100, chaosMax: 100), Defender(fireRes: 75, chaosRes: 20), Rules, ref random);

            Assert.That(r.Final.Chaos, Is.EqualTo(80.0).Within(Tol));
        }

        [Test]
        public void Resolve_RoundsEachTypeDown_ToItsDecimals()
        {
            RandomState random = RandomState.Create(21);
            var decimals = new DamageDecimals(0, 1, 2, 2, 2);

            HitResult r = HitMath.Resolve(Attacker(physMin: 10.987, physMax: 10.987, fireMin: 10.987, fireMax: 10.987, decimals: decimals),
                                          Defender(), Rules, ref random);

            Assert.That(r.Rolled.Physical, Is.EqualTo(10.987).Within(Tol)); // rolled isn't rounded
            Assert.That(r.Final.Physical, Is.EqualTo(10.0));
            Assert.That(r.Final.Fire, Is.EqualTo(10.9).Within(Tol));
        }

        [Test]
        public void Resolve_HitAndCritRates_MatchTheirChances()
        {
            AttackerHit attacker = Attacker(physMin: 1, physMax: 2, crit: 30, accuracy: 100);
            DefenderDefences defender = Defender(evasion: 500);   // 76.64% hit chance
            RandomState random = RandomState.Create(2027);
            int hits = 0, crits = 0;
            const int n = 50_000;

            for (int i = 0; i < n; i++)
            {
                HitResult r = HitMath.Resolve(attacker, defender, Rules, ref random);
                if (r.IsHit)
                    hits++;
                if (r.IsCrit)
                    crits++;
            }

            Assert.That(hits / (double)n, Is.EqualTo(0.7664).Within(0.01));
            Assert.That(crits / (double)hits, Is.EqualTo(0.30).Within(0.01));
        }

        // --- DEBUG-only checks ---

#if DEBUG
        [Test]
        public void Debug_EmptyRules_Throw()
        {
            RandomState random = RandomState.Create(1);
            Assert.Throws<ArgumentException>(() => HitMath.Resolve(Attacker(physMax: 1), Defender(), default, ref random));
            Assert.Throws<ArgumentException>(() => HitMath.HitChance(100, 100, default));
        }

        [Test]
        public void Debug_UnseededRandom_Throws()
        {
            RandomState random = default;
            Assert.Throws<ArgumentException>(() => HitMath.Resolve(Attacker(physMax: 1), Defender(), Rules, ref random));
        }

        [Test]
        public void Debug_NaNAccuracy_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => HitMath.HitChance(double.NaN, 0, Rules));
        }
#endif

        // --- builders and structs ---

        [Test]
        public void Structs_AreBlittable()
        {
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<AttackerHit>(), Is.False);
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<DefenderDefences>(), Is.False);
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<CombatRules>(), Is.False);
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<HitResult>(), Is.False);
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<CombatStatIndices>(), Is.False);
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<DamageDecimals>(), Is.False);
        }

        [Test]
        public void AttackerHit_KeepsItsValues()
        {
            AttackerHit a = Attacker(physMin: 1, physMax: 2, fireMin: 3, fireMax: 4, crit: 5, multiplier: 160, accuracy: 700,
                                     alwaysHits: true, decimals: new DamageDecimals(0, 1, 2, 3, 4));

            Assert.That(a.DamageMin.Physical, Is.EqualTo(1.0));
            Assert.That(a.DamageMax.Fire, Is.EqualTo(4.0));
            Assert.That(a.CriticalChance, Is.EqualTo(5.0));
            Assert.That(a.CriticalMultiplier, Is.EqualTo(160.0));
            Assert.That(a.Accuracy, Is.EqualTo(700.0));
            Assert.That(a.AlwaysHits, Is.True);
            Assert.That(a.Decimals.Get(DamageType.Lightning), Is.EqualTo(3));
            Assert.That(a.Decimals.Get(DamageType.Chaos), Is.EqualTo(4));
        }

        [Test]
        public void DamageDecimals_RefusesOutOfRange()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DamageDecimals(5, 0, 0, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DamageDecimals(0, 0, 0, 0, -1));
        }

        [Test]
        public void CombatStatIndices_FindTheStats_AndMissingOnesAreMinusOne()
        {
            GameData data = TestData.Load(new Dictionary<string, string>
            {
                ["stats"] = "{'stats': [" +
                    "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                    "{'id': 'fire_resistance', 'kind': 'flat', 'stage': 'defences'}," +
                    "{'id': 'max_fire_resistance', 'kind': 'flat', 'stage': 'defences'}]}",
            });

            CombatStatIndices i = CombatStatIndices.Create(data.Stats);

            Assert.That(i.Armour, Is.EqualTo(data.Stats.GetIndex("armour")));
            Assert.That(i.Evasion, Is.EqualTo(-1));
            Assert.That(i.Resistance(DamageType.Fire), Is.EqualTo(data.Stats.GetIndex("fire_resistance")));
            Assert.That(i.MaxResistance(DamageType.Fire), Is.EqualTo(data.Stats.GetIndex("max_fire_resistance")));
            Assert.That(i.Resistance(DamageType.Cold), Is.EqualTo(-1));
            Assert.That(i.Resistance(DamageType.Physical), Is.EqualTo(-1));
            Assert.That(CombatStatIndices.ResistanceStatId(DamageType.Lightning), Is.EqualTo("lightning_resistance"));
            Assert.That(CombatStatIndices.MaxResistanceStatId(DamageType.Chaos), Is.EqualTo("max_chaos_resistance"));
            Assert.That(CombatStatIndices.ResistanceStatId(DamageType.Physical), Is.Null);
            Assert.Throws<ArgumentNullException>(() => CombatStatIndices.Create(null!));
        }

        [Test]
        public void DefenderDefences_From_ReadsTheStats_MissingOnesAsZero()
        {
            GameData data = TestData.Load(new Dictionary<string, string>
            {
                ["stats"] = "{'stats': [" +
                    "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                    "{'id': 'evasion_rating', 'kind': 'flat', 'stage': 'defences'}," +
                    "{'id': 'cold_resistance', 'kind': 'flat', 'stage': 'defences'}," +
                    "{'id': 'max_cold_resistance', 'kind': 'flat', 'stage': 'defences'}]}",
            });
            var entries = new StatCollection(data.Stats);
            var source = new StatSource(StatSourceKind.Base, 0);
            entries.Add(data.Stats.GetIndex("armour"), 120f, source);
            entries.Add(data.Stats.GetIndex("evasion_rating"), 80f, source);
            entries.Add(data.Stats.GetIndex("cold_resistance"), -30f, source);
            entries.Add(data.Stats.GetIndex("max_cold_resistance"), 75f, source);
            CompiledStats stats = new StatCompiler(data.Stats).Compile(entries);

            DefenderDefences d = DefenderDefences.From(stats, CombatStatIndices.Create(data.Stats));

            Assert.That(d.Armour, Is.EqualTo(120.0));
            Assert.That(d.Evasion, Is.EqualTo(80.0));
            Assert.That(d.Resistance(DamageType.Cold), Is.EqualTo(-30.0));
            Assert.That(d.MaxResistance(DamageType.Cold), Is.EqualTo(75.0));
            Assert.That(d.Resistance(DamageType.Fire), Is.EqualTo(0.0));
            Assert.That(d.MaxResistance(DamageType.Fire), Is.EqualTo(0.0));
            Assert.That(d.Resistance(DamageType.Physical), Is.EqualTo(0.0));
            Assert.Throws<ArgumentNullException>(() => DefenderDefences.From(null!, CombatStatIndices.Create(data.Stats)));
        }

        // --- shipped data, both directions ---

        private static GameData RepoData() => GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

        private static Character WitchWithHatchet(GameData data)
        {
            var c = new Character(data, "witch", 1);
            var hatchet = new Item(data.ItemBases[data.ItemBases.GetIndex("rusted_hatchet")], 1, 6, data.Mods, data.ModCategories);
            Assert.That(c.Equip(data.Containers.FindSlot("equipment", "main_hand"), hatchet).Succeeded, Is.True);
            c.SetSkill("heavy_strike", 1);
            c.SetSkill("fireball", 1);
            return c;
        }

        [Test]
        public void AttackerHit_FromSkill_CopiesTheCompiledSkill()
        {
            GameData data = RepoData();
            CompiledSkill skill = WitchWithHatchet(data).GetCompiledSkill("heavy_strike");

            AttackerHit a = AttackerHit.FromSkill(skill);

            Assert.That(a.PhysicalMin, Is.EqualTo(skill.DamageMin(DamageType.Physical)));
            Assert.That(a.PhysicalMax, Is.EqualTo(skill.DamageMax(DamageType.Physical)));
            Assert.That(a.CriticalChance, Is.EqualTo(skill.CriticalChance));
            Assert.That(a.CriticalMultiplier, Is.EqualTo(skill.CriticalMultiplier));
            Assert.That(a.Accuracy, Is.EqualTo(skill.Accuracy));
            Assert.That(a.AlwaysHits, Is.False);
            Assert.That(a.Decimals.Physical, Is.EqualTo(data.Stats[data.Stats.GetIndex("physical_damage")].Decimals));
        }

        [Test]
        public void AttackerHit_FromSkill_RefusesAnUnusableSkill()
        {
            GameData data = RepoData();
            var c = new Character(data, "witch", 1);
            c.SetSkill("heavy_strike", 1);

            Assert.Throws<ArgumentException>(() => AttackerHit.FromSkill(c.GetCompiledSkill("heavy_strike"))); // no weapon
            Assert.Throws<ArgumentNullException>(() => AttackerHit.FromSkill(null!));
        }

        [Test]
        public void RepoData_PlayerHitsMonsters()
        {
            GameData data = RepoData();
            Character witch = WitchWithHatchet(data);
            var indices = CombatStatIndices.Create(data.Stats);
            var zombie = new Monster(data, "zombie", 1, MonsterRarity.Normal);
            var cultist = new Monster(data, "cultist", 1, MonsterRarity.Normal);
            AttackerHit strike = AttackerHit.FromSkill(witch.GetCompiledSkill("heavy_strike"));
            AttackerHit fireball = AttackerHit.FromSkill(witch.GetCompiledSkill("fireball"));
            DefenderDefences zombieDefences = DefenderDefences.From(zombie.Stats, indices);
            DefenderDefences cultistDefences = DefenderDefences.From(cultist.Stats, indices);
            RandomState random = RandomState.Create(1);
            int strikeHits = 0;

            for (int i = 0; i < 200; i++)
            {
                HitResult s = HitMath.Resolve(strike, zombieDefences, data.CombatRules, ref random);
                if (s.IsHit)
                {
                    strikeHits++;
                    Assert.That(s.Final.Physical, Is.GreaterThan(0.0).And.LessThanOrEqualTo(s.Rolled.Physical));
                }

                HitResult f = HitMath.Resolve(fireball, cultistDefences, data.CombatRules, ref random);
                Assert.That(f.IsHit, Is.True); // spells always hit
                double fireRes = HitMath.EffectiveResistance(cultistDefences.FireResistance, cultistDefences.MaxFireResistance, data.CombatRules);
                Assert.That(f.Final.Fire, Is.EqualTo(HitMath.RoundDown(f.Rolled.Fire * (1 - fireRes / 100), 2)).Within(Tol));
            }
            Assert.That(strikeHits, Is.GreaterThan(0));
        }

        [Test]
        public void RepoData_MonsterHitsThePlayer()
        {
            GameData data = RepoData();
            Character witch = WitchWithHatchet(data);
            var zombie = new Monster(data, "zombie", 3, MonsterRarity.Rare);
            AttackerHit slam = AttackerHit.FromSkill(zombie.GetCompiledSkill("heavy_strike"));
            DefenderDefences player = DefenderDefences.From(witch.Stats, CombatStatIndices.Create(data.Stats));
            RandomState random = RandomState.Create(2);
            int hits = 0;

            for (int i = 0; i < 200; i++)
            {
                HitResult r = HitMath.Resolve(slam, player, data.CombatRules, ref random);
                if (!r.IsHit)
                    continue;
                hits++;
                Assert.That(r.Rolled.Physical, Is.GreaterThanOrEqualTo(slam.PhysicalMin - Tol));
                double cap = slam.PhysicalMax * (r.IsCrit ? slam.CriticalMultiplier / 100.0 : 1.0);
                Assert.That(r.Rolled.Physical, Is.LessThanOrEqualTo(cap + Tol));
                Assert.That(r.Final.Physical, Is.LessThanOrEqualTo(r.Rolled.Physical));
            }
            Assert.That(hits, Is.GreaterThan(0));
        }
    }
}
