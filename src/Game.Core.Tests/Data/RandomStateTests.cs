using System;
using System.Runtime.CompilerServices;
using Game.Core.Data;
using NUnit.Framework;

namespace Game.Core.Tests.Data
{
    /// <summary>
    /// RandomState, and GameRandom on top of it. The golden values were computed from GameRandom's code before it
    /// moved into RandomState, so these tests prove seeded results (crafting, loot) didn't change.
    /// </summary>
    public class RandomStateTests
    {
        private static readonly object[] NextUIntCases =
        {
            new object[] { 0UL, 54UL, new uint[] { 1203932051, 3113183783, 2101201694, 4034269462, 2630041435, 3188618317, 1465042262, 1127649586, 389901447, 1526111049, 3521500692, 727083768, 3602347090, 1671625057, 1905412444, 3019452383, 2127797909, 4109234608, 3252404608, 3901411674 } },
            new object[] { 42UL, 54UL, new uint[] { 2707161783, 2068313097, 3122475824, 2211639955, 3215226955, 3421331566, 3217466285, 2167406445, 3860803674, 4181216144, 853247742, 499135993, 3984091174, 941769757, 731976663, 475758987, 2721289578, 2228905443, 3470160530, 2998992390 } },
            new object[] { 12345UL, 1UL, new uint[] { 2280515124, 875822104, 2165132003, 3444695176, 1217744654, 1270201690, 318034840, 1693337798, 2315098115, 1012748834, 3702878670, 4289071332, 4128692393, 2627019424, 3609760386, 3186972518, 1139559018, 3507411892, 1721356655, 1840201554 } },
            new object[] { ulong.MaxValue, 7UL, new uint[] { 3682281251, 255722740, 1249582889, 2381802978, 773662768, 2463191905, 2612913395, 865443487, 2986186965, 184769985, 2260638238, 1559148181, 2880433045, 4111688997, 3895968334, 3567955643, 3026433658, 3957297986, 2297375169, 1903170298 } },
        };

        // --- GameRandom: the same sequences as before the change ---

        [TestCaseSource(nameof(NextUIntCases))]
        public void GameRandom_NextUInt_IsUnchanged(ulong seed, ulong stream, uint[] expected)
        {
            var random = new GameRandom(seed, stream);

            foreach (uint value in expected)
                Assert.That(random.NextUInt(), Is.EqualTo(value));
        }

        [Test]
        public void GameRandom_NextInt_IsUnchanged()
        {
            var a = new GameRandom(42);
            var b = new GameRandom(42);

            Assert.That(Draw(10, () => a.NextInt(10)), Is.EqualTo(new[] { 3, 7, 4, 5, 5, 6, 5, 5, 4, 4 }));
            Assert.That(Draw(10, () => b.NextInt(7)), Is.EqualTo(new[] { 4, 4, 6, 0, 3, 2, 5, 1, 0, 0 }));
        }

        [Test]
        public void GameRandom_NextIntRange_IsUnchanged()
        {
            var random = new GameRandom(7, 99);

            Assert.That(Draw(10, () => random.NextInt(3, 7)), Is.EqualTo(new[] { 6, 6, 6, 7, 4, 3, 6, 6, 7, 6 }));
        }

        [Test]
        public void GameRandom_NextLongAndULong_AreUnchanged()
        {
            var a = new GameRandom(42);
            var b = new GameRandom(42);

            Assert.That(Draw(5, () => a.NextLong(1_000_000_000_000L)),
                        Is.EqualTo(new[] { 325034361865L, 548842291859L, 624363995246L, 472225021805L, 520287861648L }));
            Assert.That(Draw(3, () => b.NextULong()),
                        Is.EqualTo(new[] { 11627171325034361865UL, 13410931548842291859UL, 13809294624363995246UL }));
        }

        [Test]
        public void GameRandom_NextFloat_IsUnchanged()
        {
            var random = new GameRandom(42);
            int[] expected24Bit = { 10574850, 8079348, 12197171, 8639218, 12559480 };

            foreach (int k in expected24Bit)
                Assert.That(random.NextFloat(), Is.EqualTo(k / 16777216f));
        }

        [Test]
        public void GameRandom_PickWeighted_IsUnchanged()
        {
            var random = new GameRandom(42);
            long[] weights = { 1, 0, 3, 6 };

            Assert.That(Draw(10, () => random.PickWeighted(weights)), Is.EqualTo(new[] { 3, 3, 3, 3, 3, 3, 2, 3, 2, 0 }));
        }

        // --- RandomState: the same algorithm ---

        [TestCaseSource(nameof(NextUIntCases))]
        public void RandomState_NextUInt_MatchesGameRandom(ulong seed, ulong stream, uint[] expected)
        {
            RandomState state = RandomState.Create(seed, stream);

            foreach (uint value in expected)
                Assert.That(state.NextUInt(), Is.EqualTo(value));
        }

        [Test]
        public void RandomState_AndGameRandom_GiveTheSameMixedSequence()
        {
            RandomState state = RandomState.Create(2026, 3);
            var random = new GameRandom(2026, 3);

            for (int i = 0; i < 200; i++)
            {
                switch (i % 5)
                {
                    case 0: Assert.That(state.NextUInt(), Is.EqualTo(random.NextUInt())); break;
                    case 1: Assert.That(state.NextInt(1000), Is.EqualTo(random.NextInt(1000))); break;
                    case 2: Assert.That(state.NextLong(1L << 40), Is.EqualTo(random.NextLong(1L << 40))); break;
                    case 3: Assert.That(state.NextFloat(), Is.EqualTo(random.NextFloat())); break;
                    default: Assert.That(state.NextDouble(), Is.EqualTo(random.NextDouble())); break;
                }
            }
        }

        [Test]
        public void NextDouble_Uses53Bits_FromTwoDraws()
        {
            RandomState state = RandomState.Create(42);
            long[] expected53Bit = { 5677329748551934, 6548306420333150, 6742819640802732, 6747515855578623, 8096692148578057 };

            foreach (long k in expected53Bit)
                Assert.That(state.NextDouble(), Is.EqualTo(k / 9007199254740992.0));
        }

        [Test]
        public void NextDouble_StaysInZeroToOne()
        {
            RandomState state = RandomState.Create(9);
            for (int i = 0; i < 10000; i++)
                Assert.That(state.NextDouble(), Is.GreaterThanOrEqualTo(0.0).And.LessThan(1.0));
        }

        [Test]
        public void GameRandomState_IsTheLiveState()
        {
            var random = new GameRandom(5);
            var copy = new GameRandom(5);

            ref RandomState state = ref random.State;
            uint viaRef = state.NextUInt();

            Assert.That(viaRef, Is.EqualTo(copy.NextUInt()));
            Assert.That(random.NextUInt(), Is.EqualTo(copy.NextUInt())); // the instance moved on with the ref
        }

        [Test]
        public void ACopy_MovesOnItsOwn()
        {
            RandomState a = RandomState.Create(11);
            RandomState b = a;

            uint first = a.NextUInt();

            Assert.That(b.NextUInt(), Is.EqualTo(first)); // b still at the start
        }

        [Test]
        public void Default_IsNotSeeded_Created_Is()
        {
            Assert.That(default(RandomState).IsSeeded, Is.False);
            Assert.That(RandomState.Create(0).IsSeeded, Is.True);
        }

        [Test]
        public void BadBounds_Throw()
        {
            RandomState state = RandomState.Create(1);

            Assert.Throws<ArgumentOutOfRangeException>(() => state.NextInt(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => state.NextLong(-1));
        }

        [Test]
        public void IsBlittable_TwoULongs()
        {
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<RandomState>(), Is.False);
            Assert.That(Unsafe.SizeOf<RandomState>(), Is.EqualTo(2 * sizeof(ulong)));
        }

        private static T[] Draw<T>(int count, Func<T> next)
        {
            var values = new T[count];
            for (int i = 0; i < count; i++)
                values[i] = next();
            return values;
        }
    }
}
