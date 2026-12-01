using System;
using Game.Core.Data;
using NUnit.Framework;

namespace Game.Core.Tests.Data
{
    public class GameRandomTests
    {
        [Test]
        public void MatchesPcg32ReferenceOutput()
        {
            // pcg32_srandom(42, 54) from the PCG reference implementation.
            var random = new GameRandom(42, 54);
            uint[] expected = { 0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e };

            foreach (uint value in expected)
                Assert.That(random.NextUInt(), Is.EqualTo(value));
        }

        [Test]
        public void OtherSeedAndStream_MatchReference()
        {
            var random = new GameRandom(12345, 1);
            Assert.That(random.NextUInt(), Is.EqualTo(2280515124u));
            Assert.That(random.NextUInt(), Is.EqualTo(875822104u));
            Assert.That(random.NextUInt(), Is.EqualTo(2165132003u));
        }

        [Test]
        public void SameSeed_SameSequence_OtherStream_Differs()
        {
            var a = new GameRandom(7);
            var b = new GameRandom(7);
            var c = new GameRandom(7, stream: 99);

            bool anyDifferent = false;
            for (int i = 0; i < 20; i++)
            {
                uint x = a.NextUInt();
                Assert.That(b.NextUInt(), Is.EqualTo(x));
                anyDifferent |= c.NextUInt() != x;
            }
            Assert.That(anyDifferent, Is.True);
        }

        [Test]
        public void NextInt_StaysInRange_AndHitsBothEnds()
        {
            var random = new GameRandom(1);
            bool sawMin = false, sawMax = false;
            for (int i = 0; i < 2000; i++)
            {
                int v = random.NextInt(3, 7);
                Assert.That(v, Is.InRange(3, 7));
                sawMin |= v == 3;
                sawMax |= v == 7;

                Assert.That(random.NextInt(5), Is.InRange(0, 4));
            }
            Assert.That(sawMin && sawMax, Is.True);
        }

        [Test]
        public void NextInt_FullIntRange_Works()
        {
            var random = new GameRandom(2);
            for (int i = 0; i < 100; i++)
                random.NextInt(int.MinValue, int.MaxValue);
            Assert.That(random.NextInt(5, 5), Is.EqualTo(5));
        }

        [Test]
        public void NextInt_BadArguments_Throw()
        {
            var random = new GameRandom(1);
            Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt(-3));
            Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt(5, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => random.NextLong(0));
        }

        [Test]
        public void NextLong_And_NextFloat_StayInRange()
        {
            var random = new GameRandom(3);
            for (int i = 0; i < 1000; i++)
            {
                Assert.That(random.NextLong(10_000_000_000L), Is.InRange(0L, 9_999_999_999L));
                float f = random.NextFloat();
                Assert.That(f, Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
            }
        }

        [Test]
        public void PickWeighted_NeverPicksZeroWeights_AndFollowsProportions()
        {
            var random = new GameRandom(4);
            long[] weights = { 0, 750, 0, 250 };
            int[] counts = new int[4];

            for (int i = 0; i < 10000; i++)
                counts[random.PickWeighted(weights)]++;

            Assert.That(counts[0], Is.EqualTo(0));
            Assert.That(counts[2], Is.EqualTo(0));
            Assert.That(counts[1] / 10000.0, Is.EqualTo(0.75).Within(0.03));
        }

        [Test]
        public void PickWeighted_NothingToPick_ReturnsMinusOne()
        {
            var random = new GameRandom(5);
            Assert.That(random.PickWeighted(new long[0]), Is.EqualTo(-1));
            Assert.That(random.PickWeighted(new long[] { 0, 0 }), Is.EqualTo(-1));
        }

        [Test]
        public void PickWeighted_BadWeights_Throw()
        {
            var random = new GameRandom(6);
            Assert.Throws<ArgumentException>(() => random.PickWeighted(new long[] { 5, -1 }));
            Assert.Throws<ArgumentNullException>(() => random.PickWeighted(null));
        }
    }
}