using System;
using Game.Core.Loot;
using Game.Core.Movement;
using NUnit.Framework;

namespace Game.Core.Tests.Loot
{
    /// <summary>DropScatter: the first drop on the death point, the rest spread on a spiral no closer than the spacing.</summary>
    public class DropScatterTests
    {
        private static readonly GroundVector Centre = new GroundVector(10f, -4f);

        private static double Distance(GroundVector a, GroundVector b) => (a - b).Length;

        [Test]
        public void TheFirstDrop_LandsOnTheDeathPoint()
        {
            Assert.That(DropScatter.Position(Centre, 0, 0.8), Is.EqualTo(Centre));
        }

        [Test]
        public void TheSecondDrop_IsOneSpacingAway()
        {
            Assert.That(Distance(DropScatter.Position(Centre, 1, 0.8), Centre), Is.EqualTo(0.8).Within(1e-5));
        }

        [TestCase(2)]
        [TestCase(5)]
        [TestCase(20)]
        [TestCase(100)]
        public void NoTwoDrops_AreCloserThanTheSpacing(int count)
        {
            const double spacing = 0.8;
            GroundVector[] p = DropScatter.Positions(Centre, count, spacing);

            double closest = double.MaxValue;
            for (int i = 0; i < p.Length; i++)
            {
                for (int j = i + 1; j < p.Length; j++)
                    closest = Math.Min(closest, Distance(p[i], p[j]));
            }

            Assert.That(closest, Is.GreaterThanOrEqualTo(spacing - 1e-4));
        }

        [Test]
        public void Drops_StayNearTheDeathPoint()
        {
            // Drop n is spacing × √n away: 20 drops fit within 0.8 × √19 ≈ 3.5.
            GroundVector[] p = DropScatter.Positions(Centre, 20, 0.8);

            foreach (GroundVector v in p)
                Assert.That(Distance(v, Centre), Is.LessThanOrEqualTo(0.8 * Math.Sqrt(19) + 1e-4));
        }

        [Test]
        public void TheSameInputs_GiveTheSamePositions()
        {
            Assert.That(DropScatter.Positions(Centre, 12, 0.8, 1.3), Is.EqualTo(DropScatter.Positions(Centre, 12, 0.8, 1.3)));
        }

        [Test]
        public void TheStartAngle_TurnsThePile_ButKeepsDistances()
        {
            GroundVector a = DropScatter.Position(Centre, 3, 0.8, 0.0);
            GroundVector b = DropScatter.Position(Centre, 3, 0.8, 1.0);

            Assert.That(a, Is.Not.EqualTo(b));
            Assert.That(Distance(a, Centre), Is.EqualTo(Distance(b, Centre)).Within(1e-5));
        }

        [Test]
        public void Positions_MatchesPosition()
        {
            GroundVector[] p = DropScatter.Positions(Centre, 6, 0.8, 0.5);

            for (int i = 0; i < p.Length; i++)
                Assert.That(p[i], Is.EqualTo(DropScatter.Position(Centre, i, 0.8, 0.5)));
        }

        [Test]
        public void NoDrops_GivesNoPositions()
        {
            Assert.That(DropScatter.Positions(Centre, 0, 0.8), Is.Empty);
        }

        [TestCase(0.0)]
        [TestCase(-1.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void BadSpacing_Throws(double spacing)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DropScatter.Position(Centre, 1, spacing));
        }

        [Test]
        public void NegativeIndexOrCount_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DropScatter.Position(Centre, -1, 0.8));
            Assert.Throws<ArgumentOutOfRangeException>(() => DropScatter.Positions(Centre, -1, 0.8));
        }
    }
}
