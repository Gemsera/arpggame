using System;
using NUnit.Framework;
using Unity.Mathematics;

namespace Game.Combat.Tests
{
    /// <summary>SpawnLayout.Ring: evenly spread positions around a center, starting at +z, clockwise from above.</summary>
    public class SpawnLayoutTests
    {
        private const float Tolerance = 1e-5f;

        private static void AssertNear(float3 actual, float3 expected)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), "x");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), "y");
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(Tolerance), "z");
        }

        [Test]
        public void FourPoints_AreOnTheAxes_StartingAtPlusZ()
        {
            var center = new float3(10f, 1f, -5f);

            AssertNear(SpawnLayout.Ring(center, 4, 2f, 0), center + new float3(0f, 0f, 2f));
            AssertNear(SpawnLayout.Ring(center, 4, 2f, 1), center + new float3(2f, 0f, 0f));
            AssertNear(SpawnLayout.Ring(center, 4, 2f, 2), center + new float3(0f, 0f, -2f));
            AssertNear(SpawnLayout.Ring(center, 4, 2f, 3), center + new float3(-2f, 0f, 0f));
        }

        [Test]
        public void EveryPoint_IsOnTheRing_AtTheCentersHeight()
        {
            var center = new float3(3f, 1f, 4f);
            for (int i = 0; i < 7; i++)
            {
                float3 p = SpawnLayout.Ring(center, 7, 3f, i);
                Assert.That(math.distance(p, center), Is.EqualTo(3f).Within(Tolerance));
                Assert.That(p.y, Is.EqualTo(1f));
            }
        }

        [Test]
        public void OneMonster_OrNoRadius_StandsOnTheCenter()
        {
            var center = new float3(1f, 2f, 3f);

            Assert.That(SpawnLayout.Ring(center, 1, 5f, 0), Is.EqualTo(center));
            Assert.That(SpawnLayout.Ring(center, 3, 0f, 2), Is.EqualTo(center));
        }

        [Test]
        public void BadArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SpawnLayout.Ring(float3.zero, 0, 1f, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => SpawnLayout.Ring(float3.zero, 3, 1f, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => SpawnLayout.Ring(float3.zero, 3, 1f, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => SpawnLayout.Ring(float3.zero, 3, -1f, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => SpawnLayout.Ring(float3.zero, 3, float.NaN, 0));
        }
    }
}
