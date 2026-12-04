using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Combat
{
    /// <summary>PlateMath's rules on PlateState, PlateRules from stats, and PlatePool around them.</summary>
    public class PlateMathTests
    {
        private const double Tol = 1e-9;

        private static readonly PlateRules Half = new PlateRules(50, 100, 2);

        private static DamageAmounts Physical(double amount) => DamageAmounts.Of(DamageType.Physical, amount);

        // --- creating ---

        [Test]
        public void Create_IsFull()
        {
            PlateState s = PlateMath.Create(3);

            Assert.That(s.Maximum, Is.EqualTo(3));
            Assert.That(s.Intact, Is.EqualTo(3));
            Assert.That(s.RegrowProgress, Is.EqualTo(0.0));
            Assert.That(s.IsFull, Is.True);
            Assert.That(s.Fraction, Is.EqualTo(1.0));
        }

        [Test]
        public void Create_NegativeMaximum_IsZero()
        {
            PlateState s = PlateMath.Create(-2);

            Assert.That(s.Maximum, Is.EqualTo(0));
            Assert.That(s.IsFull, Is.True);
            Assert.That(s.Fraction, Is.EqualTo(0.0));
        }

        [Test]
        public void FromValues_MakesStoredValuesConsistent()
        {
            Assert.That(PlateMath.FromValues(3, 5, 1).Intact, Is.EqualTo(3));
            Assert.That(PlateMath.FromValues(3, 5, 1).RegrowProgress, Is.EqualTo(0.0)); // full: no progress
            Assert.That(PlateMath.FromValues(3, -1, 1).Intact, Is.EqualTo(0));
            Assert.That(PlateMath.FromValues(3, 1, 1.5).RegrowProgress, Is.EqualTo(1.5));
            Assert.That(PlateMath.FromValues(3, 1, double.NaN).RegrowProgress, Is.EqualTo(0.0));
            Assert.That(PlateMath.FromValues(-3, 1, 1).Maximum, Is.EqualTo(0));
        }

        // --- absorbing ---

        [Test]
        public void Absorb_TakesItsShare_FromEveryType_AndBreaks()
        {
            PlateState s = PlateMath.Create(3);

            PlateResult r = PlateMath.Absorb(ref s, new DamageAmounts(60, 40, 0, 0, 0), Half);

            Assert.That(r.Broke, Is.True);
            Assert.That(r.Absorbed.Physical, Is.EqualTo(30.0).Within(Tol));
            Assert.That(r.Absorbed.Fire, Is.EqualTo(20.0).Within(Tol));
            Assert.That(r.Remaining.Physical, Is.EqualTo(30.0).Within(Tol));
            Assert.That(r.Remaining.Fire, Is.EqualTo(20.0).Within(Tol));
            Assert.That(s.Intact, Is.EqualTo(2));
            Assert.That(s.RegrowProgress, Is.EqualTo(0.0));
        }

        [Test]
        public void Absorb_IsCappedByStrength_ForBigHits()
        {
            PlateState s = PlateMath.Create(3);

            PlateResult r = PlateMath.Absorb(ref s, new DamageAmounts(800, 0, 200, 0, 0), Half);

            Assert.That(r.Absorbed.Total, Is.EqualTo(100.0).Within(Tol)); // min(50% of 1000, 100)
            Assert.That(r.Absorbed.Physical, Is.EqualTo(80.0).Within(Tol));
            Assert.That(r.Absorbed.Cold, Is.EqualTo(20.0).Within(Tol));
            Assert.That(r.Remaining.Total, Is.EqualTo(900.0).Within(Tol));
        }

        [Test]
        public void ManySmallHits_StripEveryPlate()
        {
            PlateState s = PlateMath.Create(3);

            for (int i = 0; i < 3; i++)
                Assert.That(PlateMath.Absorb(ref s, Physical(1), Half).Broke, Is.True);
            PlateResult fourth = PlateMath.Absorb(ref s, Physical(1), Half);

            Assert.That(s.Intact, Is.EqualTo(0));
            Assert.That(fourth.Broke, Is.False);
            Assert.That(fourth.Absorbed.IsZero, Is.True);
            Assert.That(fourth.Remaining.Physical, Is.EqualTo(1.0));
        }

        [Test]
        public void Absorb_NoDamage_MeetsNoPlate()
        {
            PlateState s = PlateMath.Create(3);

            PlateResult r = PlateMath.Absorb(ref s, DamageAmounts.Zero, Half);

            Assert.That(r.Broke, Is.False);
            Assert.That(s.Intact, Is.EqualTo(3));
        }

        [Test]
        public void Absorb_FullShare_AndHugeStrength_TakesEverything()
        {
            PlateState s = PlateMath.Create(1);

            PlateResult r = PlateMath.Absorb(ref s, new DamageAmounts(10, 20, 30, 40, 50), new PlateRules(100, 1e12, 2));

            Assert.That(r.Remaining.IsZero, Is.True);
            Assert.That(r.Absorbed.Total, Is.EqualTo(150.0).Within(Tol));
        }

        [Test]
        public void Absorb_ZeroStrength_AbsorbsNothing_ButStillBreaks()
        {
            PlateState s = PlateMath.Create(2);

            PlateResult r = PlateMath.Absorb(ref s, Physical(100), new PlateRules(50, 0, 2));

            Assert.That(r.Broke, Is.True);
            Assert.That(r.Absorbed.IsZero, Is.True);
            Assert.That(r.Remaining.Physical, Is.EqualTo(100.0));
        }

        // --- regrowing ---

        [Test]
        public void Tick_RegrowsOnePlatePerRegrowTime()
        {
            PlateState s = PlateMath.Create(3);
            PlateMath.Absorb(ref s, Physical(1), Half);
            PlateMath.Absorb(ref s, Physical(1), Half);

            Assert.That(PlateMath.Tick(ref s, 1.5, Half), Is.EqualTo(0));
            Assert.That(s.RegrowProgress, Is.EqualTo(1.5).Within(Tol));
            Assert.That(PlateMath.Tick(ref s, 1.0, Half), Is.EqualTo(1));
            Assert.That(s.Intact, Is.EqualTo(2));
            Assert.That(s.RegrowProgress, Is.EqualTo(0.5).Within(Tol));
            Assert.That(PlateMath.Tick(ref s, 10, Half), Is.EqualTo(1));
            Assert.That(s.IsFull, Is.True);
            Assert.That(s.RegrowProgress, Is.EqualTo(0.0));
        }

        [Test]
        public void BreakingAnotherPlate_KeepsTheRegrowTimerRunning()
        {
            PlateState s = PlateMath.Create(3);
            PlateMath.Absorb(ref s, Physical(1), Half);
            PlateMath.Tick(ref s, 1.0, Half);

            PlateMath.Absorb(ref s, Physical(1), Half);

            Assert.That(s.RegrowProgress, Is.EqualTo(1.0).Within(Tol));
            Assert.That(PlateMath.Tick(ref s, 1.0, Half), Is.EqualTo(1));
        }

        [Test]
        public void Tick_HugePause_FillsEveryPlate_WithoutLooping()
        {
            PlateState s = PlateMath.FromValues(1_000_000, 0, 0);

            Assert.That(PlateMath.Tick(ref s, 1e300, new PlateRules(50, 1, 1e-9)), Is.EqualTo(1_000_000));
            Assert.That(s.IsFull, Is.True);
        }

        [Test]
        public void Tick_ZeroRegrowTime_MeansNoRegrow()
        {
            PlateState s = PlateMath.FromValues(3, 0, 0);

            Assert.That(PlateMath.Tick(ref s, 100, new PlateRules(50, 1, 0)), Is.EqualTo(0));
            Assert.That(s.Intact, Is.EqualTo(0));
        }

        [Test]
        public void Tick_WhenFull_DoesNothing()
        {
            PlateState s = PlateMath.Create(3);

            Assert.That(PlateMath.Tick(ref s, 5, Half), Is.EqualTo(0));
            Assert.That(s.RegrowProgress, Is.EqualTo(0.0));
        }

        // --- maximum ---

        [TestCase(3, 2, 6, 4)]
        [TestCase(3, 1, 2, 1)]   // 0.67 rounds to 1
        [TestCase(3, 3, 5, 5)]
        [TestCase(3, 2, 0, 0)]
        [TestCase(0, 0, 4, 4)]   // from no plates: full
        [TestCase(4, 1, 2, 1)]   // 0.5 rounds up
        public void SetMaximum_KeepsTheShareIntact(int oldMax, int intact, int newMax, int expected)
        {
            PlateState s = PlateMath.FromValues(oldMax, intact, 0);

            PlateMath.SetMaximum(ref s, newMax);

            Assert.That(s.Maximum, Is.EqualTo(newMax));
            Assert.That(s.Intact, Is.EqualTo(expected));
        }

        [Test]
        public void SetMaximum_KeepsRegrowProgress_WhilePlatesAreMissing()
        {
            PlateState s = PlateMath.FromValues(3, 1, 1.25);

            PlateMath.SetMaximum(ref s, 6);

            Assert.That(s.RegrowProgress, Is.EqualTo(1.25));
            PlateMath.SetMaximum(ref s, -1);
            Assert.That(s.Maximum, Is.EqualTo(0));
            Assert.That(s.RegrowProgress, Is.EqualTo(0.0));
        }

        // --- bad input ---

#if DEBUG
        [Test]
        public void Debug_InvalidDamage_AndBadSeconds_Throw()
        {
            PlateState s = PlateMath.Create(3);

            Assert.Throws<ArgumentException>(() => PlateMath.Absorb(ref s, Physical(double.NaN), Half));
            Assert.Throws<ArgumentException>(() => PlateMath.Absorb(ref s, Physical(-1), Half));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlateMath.Tick(ref s, -1, Half));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlateMath.Tick(ref s, double.PositiveInfinity, Half));
            Assert.That(s.Intact, Is.EqualTo(3));
        }
#else
        [Test]
        public void Release_InvalidDamage_IsReadAsZero()
        {
            PlateState s = PlateMath.Create(3);

            PlateResult r = PlateMath.Absorb(ref s, new DamageAmounts(double.NaN, -5, 0, 0, 0), Half);

            Assert.That(r.Broke, Is.False);
            Assert.That(PlateMath.Tick(ref s, double.NaN, Half), Is.EqualTo(0));
        }
#endif

        // --- PlatePool ---

        [Test]
        public void PlatePool_WrapsTheRules()
        {
            var pool = new PlatePool(3, Half);

            PlateResult r = pool.Absorb(Physical(40));
            Assert.That(r.Remaining.Physical, Is.EqualTo(20.0).Within(Tol));
            Assert.That(pool.Intact, Is.EqualTo(2));
            Assert.That(pool.Tick(2), Is.EqualTo(1));
            Assert.That(pool.Intact, Is.EqualTo(3));
            pool.SetMaximum(6);
            Assert.That(pool.Maximum, Is.EqualTo(6));
            Assert.That(pool.Intact, Is.EqualTo(6));
            pool.Rules = new PlateRules(100, 5, 1);
            Assert.That(pool.Absorb(Physical(40)).Absorbed.Physical, Is.EqualTo(5.0));
            Assert.That(pool.State.Intact, Is.EqualTo(5));
        }

        [Test]
        public void PlatePool_BadInput_Throws_InEveryBuild_AndChangesNothing()
        {
            var pool = new PlatePool(3, Half);

            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new PlatePool(-1, Half));
            Assert.Throws<ArgumentException>(() => pool.Absorb(Physical(double.NaN)));
            Assert.Throws<ArgumentException>(() => pool.Absorb(Physical(double.PositiveInfinity)));
            Assert.Throws<ArgumentException>(() => pool.Absorb(Physical(-3)));
            Assert.Throws<ArgumentOutOfRangeException>(() => pool.Tick(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => pool.Tick(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => pool.SetMaximum(-1));
            Assert.That(pool.Intact, Is.EqualTo(3));
            Assert.That(pool.Maximum, Is.EqualTo(3));
        }

        // --- PlateRules ---

        [Test]
        public void PlateRules_Constructor_ChecksItsValues()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new PlateRules(-1, 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new PlateRules(101, 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new PlateRules(50, -1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new PlateRules(50, double.PositiveInfinity, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new PlateRules(50, 1, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new PlateRules(double.NaN, 1, 1));
        }

        private static (CompiledStats, CombatStatIndices) Stats(float count, float absorb, float strength, float regrow)
        {
            GameData data = TestData.Load(new Dictionary<string, string>
            {
                ["stats"] = "{'stats': [" +
                    "{'id': 'plate_count', 'kind': 'flat', 'stage': 'defences', 'decimals': 2}," +
                    "{'id': 'plate_absorb_percent', 'kind': 'flat', 'stage': 'defences'}," +
                    "{'id': 'plate_strength', 'kind': 'flat', 'stage': 'defences'}," +
                    "{'id': 'plate_regrow_seconds', 'kind': 'flat', 'stage': 'defences', 'decimals': 2}]}",
            });
            var entries = new StatCollection(data.Stats);
            var source = new StatSource(StatSourceKind.Base, 0);
            entries.Add(data.Stats.GetIndex("plate_count"), count, source);
            entries.Add(data.Stats.GetIndex("plate_absorb_percent"), absorb, source);
            entries.Add(data.Stats.GetIndex("plate_strength"), strength, source);
            entries.Add(data.Stats.GetIndex("plate_regrow_seconds"), regrow, source);
            return (new StatCompiler(data.Stats).Compile(entries), CombatStatIndices.Create(data.Stats));
        }

        [Test]
        public void PlateRules_FromStats()
        {
            (CompiledStats stats, CombatStatIndices indices) = Stats(3.75f, 50, 40, 2.5f);

            PlateRules r = PlateRules.From(stats, indices);

            Assert.That(r.AbsorbPercent, Is.EqualTo(50.0));
            Assert.That(r.Strength, Is.EqualTo(40.0));
            Assert.That(r.RegrowSeconds, Is.EqualTo(2.5));
            Assert.That(PlateRules.CountFrom(stats, indices), Is.EqualTo(3)); // rounded down
        }

        [Test]
        public void PlateRules_FromStats_ClampsCursedValues()
        {
            (CompiledStats stats, CombatStatIndices indices) = Stats(-2, 150, -10, -1);

            PlateRules r = PlateRules.From(stats, indices);

            Assert.That(r.AbsorbPercent, Is.EqualTo(100.0));
            Assert.That(r.Strength, Is.EqualTo(0.0));
            Assert.That(r.RegrowSeconds, Is.EqualTo(0.0));
            Assert.That(PlateRules.CountFrom(stats, indices), Is.EqualTo(0));
        }

        [Test]
        public void PlateStructs_AreBlittable()
        {
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<PlateState>(), Is.False);
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<PlateRules>(), Is.False);
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<PlateResult>(), Is.False);
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<DamageTakenResult>(), Is.False);
        }
    }
}
