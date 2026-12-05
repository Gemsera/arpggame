using System;
using System.Runtime.CompilerServices;
using Game.Core.Combat;
using Game.Core.Skills;
using NUnit.Framework;

namespace Game.Core.Tests.Combat
{
    /// <summary>LifeMath's rules on LifeState, and LifePool around them.</summary>
    public class LifeMathTests
    {
        private const double Tol = 1e-9;

        private static DamageAmounts Physical(double amount) => DamageAmounts.Of(DamageType.Physical, amount);

        // --- creating ---

        [Test]
        public void Create_IsFullAndAlive()
        {
            LifeState s = LifeMath.Create(100);

            Assert.That(s.Maximum, Is.EqualTo(100.0));
            Assert.That(s.Current, Is.EqualTo(100.0));
            Assert.That(s.IsDead, Is.False);
            Assert.That(s.Fraction, Is.EqualTo(1.0));
        }

        [Test]
        public void Create_ZeroMaximum_IsAnEmptyLivingPool()
        {
            LifeState s = LifeMath.Create(0);

            Assert.That(s.Maximum, Is.EqualTo(0.0));
            Assert.That(s.Current, Is.EqualTo(0.0));
            Assert.That(s.IsDead, Is.False);
            Assert.That(s.Fraction, Is.EqualTo(0.0));
        }

        [Test]
        public void FromValues_MakesStoredValuesConsistent()
        {
            LifeState a = LifeMath.FromValues(100, 40, false);
            Assert.That(a.Current, Is.EqualTo(40.0));
            Assert.That(a.IsDead, Is.False);

            Assert.That(LifeMath.FromValues(100, 150, false).Current, Is.EqualTo(100.0));
            LifeState dead = LifeMath.FromValues(100, 40, true);
            Assert.That(dead.IsDead, Is.True);
            Assert.That(dead.Current, Is.EqualTo(0.0));
            Assert.That(dead.Maximum, Is.EqualTo(100.0));
        }

        [Test]
        public void Default_IsAnEmptyLivingPool()
        {
            LifeState s = default;
            Assert.That(s.IsDead, Is.False);
            Assert.That(s.Maximum, Is.EqualTo(0.0));
        }

        // --- damage ---

        [Test]
        public void TakeDamage_LessThanLife_Subtracts()
        {
            LifeState s = LifeMath.Create(100);

            LifeDamageResult r = LifeMath.TakeDamage(ref s, new DamageAmounts(10, 5, 0, 0, 0), Ailment.None);

            Assert.That(r.Taken, Is.EqualTo(15.0));
            Assert.That(r.Died, Is.False);
            Assert.That(r.WasAlreadyDead, Is.False);
            Assert.That(s.Current, Is.EqualTo(85.0));
            Assert.That(s.IsDead, Is.False);
        }

        [Test]
        public void TakeDamage_ExactlyTheLifeLeft_Kills_WithNoOverkill()
        {
            LifeState s = LifeMath.Create(100);

            LifeDamageResult r = LifeMath.TakeDamage(ref s, Physical(100), Ailment.None);

            Assert.That(r.Died, Is.True);
            Assert.That(r.Taken, Is.EqualTo(100.0));
            Assert.That(r.Death.Overkill, Is.EqualTo(0.0));
            Assert.That(s.IsDead, Is.True);
            Assert.That(s.Current, Is.EqualTo(0.0));
            Assert.That(s.Maximum, Is.EqualTo(100.0));
        }

        [Test]
        public void TakeDamage_MoreThanLife_Kills_WithOverkill_AndTheMainType()
        {
            LifeState s = LifeMath.FromValues(100, 30, false);

            LifeDamageResult r = LifeMath.TakeDamage(ref s, new DamageAmounts(10, 0, 40, 0, 0), Ailment.None);

            Assert.That(r.Died, Is.True);
            Assert.That(r.Taken, Is.EqualTo(30.0));
            Assert.That(r.Death.Overkill, Is.EqualTo(20.0));
            Assert.That(r.Death.OverkillFraction, Is.EqualTo(0.2)); // 20 of 100 maximum life
            Assert.That(r.Death.MainDamageType, Is.EqualTo(DamageType.Cold));
            Assert.That(r.Death.Ailment, Is.EqualTo(Ailment.None));
        }

        [Test]
        public void TakeDamage_LeavingASliver_BelowTheEpsilon_Kills()
        {
            LifeState s = LifeMath.Create(1.0);

            LifeDamageResult r = LifeMath.TakeDamage(ref s, Physical(1.0 - 1e-12), Ailment.None);

            Assert.That(r.Died, Is.True);
            Assert.That(r.Death.Overkill, Is.EqualTo(0.0)); // never negative
        }

        [Test]
        public void TakeDamage_LeavingMoreThanTheEpsilon_DoesntKill()
        {
            LifeState s = LifeMath.Create(1.0);

            LifeDamageResult r = LifeMath.TakeDamage(ref s, Physical(1.0 - 1e-6), Ailment.None);

            Assert.That(r.Died, Is.False);
            Assert.That(s.Current, Is.EqualTo(1e-6).Within(1e-12));
        }

        [Test]
        public void TakeDamage_NoDamage_ChangesNothing_AndCantKill()
        {
            LifeState s = LifeMath.Create(0); // even a pool with no life survives a hit with no damage

            LifeDamageResult r = LifeMath.TakeDamage(ref s, DamageAmounts.Zero, Ailment.None);

            Assert.That(r.Taken, Is.EqualTo(0.0));
            Assert.That(r.Died, Is.False);
            Assert.That(s.IsDead, Is.False);
        }

        [Test]
        public void TakeDamage_OnAPoolWithNoLife_KillsOnAnyDamage()
        {
            LifeState s = LifeMath.Create(0);

            LifeDamageResult r = LifeMath.TakeDamage(ref s, Physical(3), Ailment.None);

            Assert.That(r.Died, Is.True);
            Assert.That(r.Taken, Is.EqualTo(0.0));
            Assert.That(r.Death.Overkill, Is.EqualTo(3.0));
        }

        [Test]
        public void Death_HappensExactlyOnce()
        {
            LifeState s = LifeMath.Create(10);

            LifeDamageResult first = LifeMath.TakeDamage(ref s, Physical(50), Ailment.None);
            LifeDamageResult second = LifeMath.TakeDamage(ref s, Physical(50), Ailment.None);
            LifeDamageResult third = LifeMath.TakeDamage(ref s, DamageAmounts.Zero, Ailment.None);

            Assert.That(first.Died, Is.True);
            Assert.That(second.Died, Is.False);
            Assert.That(second.WasAlreadyDead, Is.True);
            Assert.That(second.Taken, Is.EqualTo(0.0));
            Assert.That(third.WasAlreadyDead, Is.True);
            Assert.That(s.Current, Is.EqualTo(0.0));
        }

        [Test]
        public void ManyHits_AddUp_UntilDeath()
        {
            LifeState s = LifeMath.Create(100);
            int deaths = 0;
            double taken = 0;

            for (int i = 0; i < 12; i++)
            {
                LifeDamageResult r = LifeMath.TakeDamage(ref s, Physical(9.5), Ailment.None);
                taken += r.Taken;
                if (r.Died)
                    deaths++;
            }

            Assert.That(deaths, Is.EqualTo(1));
            Assert.That(taken, Is.EqualTo(100.0).Within(Tol));
        }

        // --- maximum ---

        [Test]
        public void SetMaximum_KeepsTheFraction()
        {
            LifeState s = LifeMath.FromValues(100, 70, false);

            LifeMath.SetMaximum(ref s, 200);
            Assert.That(s.Maximum, Is.EqualTo(200.0));
            Assert.That(s.Current, Is.EqualTo(140.0).Within(Tol));

            LifeMath.SetMaximum(ref s, 50);
            Assert.That(s.Current, Is.EqualTo(35.0).Within(Tol));
            Assert.That(s.IsDead, Is.False);
        }

        [Test]
        public void SetMaximum_FromZero_FillsThePool()
        {
            LifeState s = LifeMath.Create(0);

            LifeMath.SetMaximum(ref s, 80);

            Assert.That(s.Current, Is.EqualTo(80.0));
        }

        [Test]
        public void SetMaximum_ToZero_EmptiesItWithoutKilling()
        {
            LifeState s = LifeMath.Create(80);

            LifeMath.SetMaximum(ref s, 0);

            Assert.That(s.Current, Is.EqualTo(0.0));
            Assert.That(s.IsDead, Is.False);
        }

        [Test]
        public void SetMaximum_OnADeadPool_StaysDead()
        {
            LifeState s = LifeMath.Create(10);
            LifeMath.TakeDamage(ref s, Physical(10), Ailment.None);

            LifeMath.SetMaximum(ref s, 500);

            Assert.That(s.IsDead, Is.True);
            Assert.That(s.Current, Is.EqualTo(0.0));
            Assert.That(s.Maximum, Is.EqualTo(500.0));
        }

        [Test]
        public void SetMaximum_NeverPushesLifeOverTheMaximum()
        {
            LifeState s = LifeMath.FromValues(3, 3, false);

            LifeMath.SetMaximum(ref s, 0.1 + 0.2); // 0.30000000000000004

            Assert.That(s.Current, Is.LessThanOrEqualTo(s.Maximum));
        }

        // --- bad input: throws in DEBUG builds, clamped in release builds ---

        private static readonly double[] BadMaximums = { -5.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity };
        private static readonly double[] BadDamage = { -1.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity };

#if DEBUG
        [TestCaseSource(nameof(BadMaximums))]
        public void Debug_BadMaximum_Throws(double maximum)
        {
            LifeState s = LifeMath.Create(100);

            Assert.Throws<ArgumentOutOfRangeException>(() => LifeMath.Create(maximum));
            Assert.Throws<ArgumentOutOfRangeException>(() => LifeMath.FromValues(maximum, 1, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => LifeMath.SetMaximum(ref s, maximum));
            Assert.That(s.Maximum, Is.EqualTo(100.0)); // unchanged
        }

        [TestCaseSource(nameof(BadMaximums))]
        public void Debug_BadCurrent_Throws(double current)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => LifeMath.FromValues(100, current, false));
        }

        [TestCaseSource(nameof(BadDamage))]
        public void Debug_InvalidDamage_Throws_AndChangesNothing(double bad)
        {
            LifeState s = LifeMath.Create(100);

            foreach (DamageType type in DamageTypes.All)
            {
                DamageAmounts damage = Physical(10).With(type, bad);
                var e = Assert.Throws<ArgumentException>(() => LifeMath.TakeDamage(ref s, damage, Ailment.None));
                Assert.That(e!.Message, Does.Contain("Damage must be finite and 0 or more for every type."));
            }
            Assert.That(s.Current, Is.EqualTo(100.0));
        }
#else
        [TestCaseSource(nameof(BadMaximums))]
        public void Release_BadMaximum_CountsAsZero(double maximum)
        {
            LifeState s = LifeMath.Create(maximum);
            Assert.That(s.Maximum, Is.EqualTo(0.0));
            Assert.That(s.IsDead, Is.False);

            LifeState t = LifeMath.Create(100);
            LifeMath.SetMaximum(ref t, maximum);
            Assert.That(t.Maximum, Is.EqualTo(0.0));
            Assert.That(LifeMath.FromValues(100, maximum, false).Current, Is.EqualTo(0.0));
        }

        [Test]
        public void Release_InvalidDamage_IsReadAsZero_InfiniteKills()
        {
            LifeState s = LifeMath.Create(100);

            Assert.That(LifeMath.TakeDamage(ref s, new DamageAmounts(-50, double.NaN, 10, 0, 0), Ailment.None).Taken, Is.EqualTo(10.0));
            Assert.That(LifeMath.TakeDamage(ref s, Physical(double.PositiveInfinity), Ailment.None).Died, Is.True);
        }
#endif

        // --- structs ---

        [Test]
        public void ResultStructs_AreBlittable()
        {
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<LifeState>(), Is.False);
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<LifeDamageResult>(), Is.False);
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<DeathInfo>(), Is.False);
        }

        [Test]
        public void DeathInfo_ClampsNegativeOverkill()
        {
            Assert.That(new DeathInfo(DamageType.Fire, Ailment.None, -1).Overkill, Is.EqualTo(0.0));
        }

        [Test]
        public void DeathInfo_OverkillFraction_DefaultsToZero_AndIsCleaned()
        {
            Assert.That(new DeathInfo(DamageType.Fire, Ailment.None, 5).OverkillFraction, Is.EqualTo(0.0));
            Assert.That(new DeathInfo(DamageType.Fire, Ailment.None, 5, 2.5).OverkillFraction, Is.EqualTo(2.5));
            Assert.That(new DeathInfo(DamageType.Fire, Ailment.None, 5, -1).OverkillFraction, Is.EqualTo(0.0));
            Assert.That(new DeathInfo(DamageType.Fire, Ailment.None, 5, double.NaN).OverkillFraction, Is.EqualTo(0.0));
            Assert.That(new DeathInfo(DamageType.Fire, Ailment.None, 5, double.PositiveInfinity).OverkillFraction, Is.EqualTo(0.0));
        }

        [TestCase(20.0, 100.0, 0.2)]
        [TestCase(300.0, 100.0, 3.0)]   // can be above 1
        [TestCase(0.0, 100.0, 0.0)]
        [TestCase(-5.0, 100.0, 0.0)]
        [TestCase(10.0, 0.0, 0.0)]      // no maximum life
        [TestCase(10.0, -3.0, 0.0)]
        [TestCase(double.NaN, 100.0, 0.0)]
        [TestCase(10.0, double.NaN, 0.0)]
        [TestCase(10.0, double.PositiveInfinity, 0.0)]
        [TestCase(double.PositiveInfinity, 100.0, 0.0)]
        [TestCase(1e300, 1e-300, 0.0)]  // overflows to infinity
        public void DeathInfo_FractionOf_IsOverkillOverMaximum(double overkill, double maximum, double expected)
        {
            Assert.That(DeathInfo.FractionOf(overkill, maximum), Is.EqualTo(expected).Within(1e-12));
        }

        [Test]
        public void DeathInfo_WithMainDamageType_KeepsTheRest()
        {
            DeathInfo d = new DeathInfo(DamageType.Cold, Ailment.None, 20, 0.2).WithMainDamageType(DamageType.Fire);

            Assert.That(d.MainDamageType, Is.EqualTo(DamageType.Fire));
            Assert.That(d.Overkill, Is.EqualTo(20.0));
            Assert.That(d.OverkillFraction, Is.EqualTo(0.2));
            Assert.That(d.Ailment, Is.EqualTo(Ailment.None));
        }

        // --- LifePool ---

        [Test]
        public void LifePool_WrapsTheRules()
        {
            var pool = new LifePool(50);
            Assert.That(pool.Maximum, Is.EqualTo(50.0));
            Assert.That(pool.Current, Is.EqualTo(50.0));
            Assert.That(pool.Fraction, Is.EqualTo(1.0));

            LifeDamageResult hit = pool.TakeDamage(Physical(20));
            Assert.That(hit.Taken, Is.EqualTo(20.0));
            Assert.That(pool.Current, Is.EqualTo(30.0));

            pool.SetMaximum(100);
            Assert.That(pool.Current, Is.EqualTo(60.0).Within(Tol));
            Assert.That(pool.State.Current, Is.EqualTo(pool.Current));

            LifeDamageResult kill = pool.TakeDamage(DamageAmounts.Of(DamageType.Fire, 100));
            Assert.That(kill.Died, Is.True);
            Assert.That(kill.Death.MainDamageType, Is.EqualTo(DamageType.Fire));
            Assert.That(kill.Death.Overkill, Is.EqualTo(40.0).Within(Tol));
            Assert.That(pool.IsDead, Is.True);
            Assert.That(pool.TakeDamage(Physical(1)).WasAlreadyDead, Is.True);
        }

        [TestCaseSource(nameof(BadMaximums))]
        public void LifePool_BadMaximum_Throws_InEveryBuild(double maximum)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new LifePool(maximum));

            var pool = new LifePool(100);
            pool.TakeDamage(Physical(40));
            var e = Assert.Throws<ArgumentOutOfRangeException>(() => pool.SetMaximum(maximum));
            Assert.That(e!.Message, Does.Contain("Maximum life must be finite and 0 or more."));
            Assert.That(pool.Maximum, Is.EqualTo(100.0));
            Assert.That(pool.Current, Is.EqualTo(60.0));
        }

        [TestCaseSource(nameof(BadDamage))]
        public void LifePool_InvalidDamage_Throws_InEveryBuild_AndChangesNothing(double bad)
        {
            var pool = new LifePool(100);

            foreach (DamageType type in DamageTypes.All)
            {
                DamageAmounts damage = Physical(10).With(type, bad);
                var e = Assert.Throws<ArgumentException>(() => pool.TakeDamage(damage));
                Assert.That(e!.Message, Does.Contain("Damage must be finite and 0 or more for every type"));
            }
            Assert.That(pool.Current, Is.EqualTo(100.0));
            Assert.That(pool.IsDead, Is.False);
        }

        [Test]
        public void LifePool_InvalidDamage_Throws_EvenWhenDead()
        {
            var pool = new LifePool(1);
            pool.TakeDamage(Physical(5));

            Assert.Throws<ArgumentException>(() => pool.TakeDamage(Physical(-1)));
        }

        [Test]
        public void LifePool_ZeroMaximum_IsAllowed()
        {
            var pool = new LifePool(0);
            pool.SetMaximum(0);

            Assert.That(pool.Maximum, Is.EqualTo(0.0));
        }

        [Test]
        public void LifePool_PassesTheAilment()
        {
            var pool = new LifePool(1);

            LifeDamageResult r = pool.TakeDamage(Physical(5), Ailment.None);

            Assert.That(r.Death.Ailment, Is.EqualTo(Ailment.None));
        }
    }
}
