using System.Runtime.CompilerServices;
using Game.Core.Combat;
using Game.Core.Skills;
using NUnit.Framework;

namespace Game.Core.Tests.Combat
{
    public class DamageAmountsTests
    {
        [Test]
        public void Constructor_KeepsEachType()
        {
            var d = new DamageAmounts(1, 2, 3, 4, 5);

            Assert.That(d.Physical, Is.EqualTo(1.0));
            Assert.That(d.Fire, Is.EqualTo(2.0));
            Assert.That(d.Cold, Is.EqualTo(3.0));
            Assert.That(d.Lightning, Is.EqualTo(4.0));
            Assert.That(d.Chaos, Is.EqualTo(5.0));
            Assert.That(d.Get(DamageType.Physical), Is.EqualTo(1.0));
            Assert.That(d.Get(DamageType.Fire), Is.EqualTo(2.0));
            Assert.That(d.Get(DamageType.Cold), Is.EqualTo(3.0));
            Assert.That(d.Get(DamageType.Lightning), Is.EqualTo(4.0));
            Assert.That(d.Get(DamageType.Chaos), Is.EqualTo(5.0));
            Assert.That(d.Total, Is.EqualTo(15.0));
            Assert.That(d.IsZero, Is.False);
        }

        [Test]
        public void BadValues_AreStoredAsGiven_AndIsValidSaysSo()
        {
            var d = new DamageAmounts(-5, double.NaN, 3, double.NegativeInfinity, 0);

            Assert.That(d.Physical, Is.EqualTo(-5.0));
            Assert.That(d.Fire, Is.NaN);
            Assert.That(d.Lightning, Is.EqualTo(double.NegativeInfinity));
            Assert.That(d.IsValid, Is.False);
        }

        [TestCase(-1.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void IsValid_IsFalse_ForAnyBadType(double bad)
        {
            foreach (DamageType type in DamageTypes.All)
                Assert.That(DamageAmounts.Zero.With(type, bad).IsValid, Is.False, type.ToString());
        }

        [Test]
        public void IsValid_IsTrue_ForZeroAndPositive()
        {
            Assert.That(DamageAmounts.Zero.IsValid, Is.True);
            Assert.That(new DamageAmounts(1, 0, 2.5, 0, 1e300).IsValid, Is.True);
        }

        [Test]
        public void TotalMainTypeAndIsZero_ReadBadValuesAsZero()
        {
            var d = new DamageAmounts(-50, double.NaN, 3, -1, 0);

            Assert.That(d.Total, Is.EqualTo(3.0));
            Assert.That(d.MainType, Is.EqualTo(DamageType.Cold));
            Assert.That(new DamageAmounts(-1, double.NaN, 0, 0, 0).IsZero, Is.True);
            Assert.That(new DamageAmounts(-1, double.NaN, 0, 0, 0).MainType, Is.EqualTo(DamageType.Physical));
        }

        [Test]
        public void Cleaned_TurnsBadValuesIntoZero()
        {
            DamageAmounts c = new DamageAmounts(-5, double.NaN, 3, -1, 2).Cleaned();

            Assert.That(c.Physical, Is.EqualTo(0.0));
            Assert.That(c.Fire, Is.EqualTo(0.0));
            Assert.That(c.Cold, Is.EqualTo(3.0));
            Assert.That(c.Lightning, Is.EqualTo(0.0));
            Assert.That(c.Chaos, Is.EqualTo(2.0));
            Assert.That(c.IsValid, Is.True);
        }

        [Test]
        public void Zero_And_Default_HaveNoDamage()
        {
            Assert.That(DamageAmounts.Zero.Total, Is.EqualTo(0.0));
            Assert.That(DamageAmounts.Zero.IsZero, Is.True);
            Assert.That(default(DamageAmounts).IsZero, Is.True);
        }

        [Test]
        public void With_ReplacesOneType_AndLeavesTheOriginal()
        {
            var d = new DamageAmounts(1, 2, 3, 4, 5);

            foreach (DamageType type in DamageTypes.All)
            {
                DamageAmounts changed = d.With(type, 100);
                Assert.That(changed.Get(type), Is.EqualTo(100.0), type.ToString());
                Assert.That(changed.Total, Is.EqualTo(15.0 - d.Get(type) + 100.0), type.ToString());
            }
            Assert.That(d.Total, Is.EqualTo(15.0));
        }

        [Test]
        public void Of_GivesOneType()
        {
            DamageAmounts d = DamageAmounts.Of(DamageType.Lightning, 7);

            Assert.That(d.Lightning, Is.EqualTo(7.0));
            Assert.That(d.Total, Is.EqualTo(7.0));
            Assert.That(d.MainType, Is.EqualTo(DamageType.Lightning));
        }

        [Test]
        public void UnknownType_ReadsZero_AndWithChangesNothing()
        {
            var d = new DamageAmounts(1, 2, 3, 4, 5);

            Assert.That(d.Get((DamageType)99), Is.EqualTo(0.0));
            Assert.That(d.With((DamageType)99, 50).Total, Is.EqualTo(15.0));
        }

        [TestCase(1, 2, 3, 4, 5, DamageType.Chaos)]
        [TestCase(9, 2, 3, 4, 5, DamageType.Physical)]
        [TestCase(0, 0, 8, 0, 0, DamageType.Cold)]
        [TestCase(5, 5, 0, 0, 0, DamageType.Physical)]   // tie: first in enum order
        [TestCase(0, 3, 3, 3, 0, DamageType.Fire)]
        [TestCase(1, 2, 2, 6, 6, DamageType.Lightning)]
        [TestCase(0, 0, 0, 0, 0, DamageType.Physical)]   // no damage
        public void MainType_IsTheLargest_TiesGoFirst(double p, double f, double c, double l, double x, DamageType expected)
        {
            Assert.That(new DamageAmounts(p, f, c, l, x).MainType, Is.EqualTo(expected));
        }

        [Test]
        public void IsBlittable_FiveDoubles()
        {
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<DamageAmounts>(), Is.False);
            Assert.That(Unsafe.SizeOf<DamageAmounts>(), Is.EqualTo(5 * sizeof(double)));
        }
    }
}
