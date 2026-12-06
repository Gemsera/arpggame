using Game.Core.Data;
using NUnit.Framework;

namespace Game.Core.Tests.Data
{
    /// <summary>One seed, one stream per purpose: streams differ, and drawing from one never shifts another.</summary>
    public class RandomStreamsTests
    {
        [Test]
        public void StreamNumbers_AreDistinct_AndStable()
        {
            // Renumbering would change what every logged seed reproduces.
            Assert.That(RandomStreams.CombatStream, Is.EqualTo(1UL));
            Assert.That(RandomStreams.LootStream, Is.EqualTo(2UL));
            Assert.That(RandomStreams.DevStream, Is.EqualTo(3UL));
        }

        [Test]
        public void SameSeed_GivesDifferentSequences_PerStream()
        {
            RandomState combat = RandomStreams.Combat(12345);
            RandomState loot = RandomStreams.Loot(12345);

            bool anyDifferent = false;
            for (int i = 0; i < 20; i++)
                anyDifferent |= combat.NextUInt() != loot.NextUInt();

            Assert.That(anyDifferent, Is.True);
        }

        [Test]
        public void TheDevStream_DiffersFromLootAndCombat_AndIsTheSameAsCreatingItDirectly()
        {
            RandomState dev = RandomStreams.Dev(12345), loot = RandomStreams.Loot(12345), combat = RandomStreams.Combat(12345);
            RandomState direct = RandomState.Create(12345, RandomStreams.DevStream);

            bool differsFromLoot = false, differsFromCombat = false;
            for (int i = 0; i < 20; i++)
            {
                uint d = dev.NextUInt();
                Assert.That(direct.NextUInt(), Is.EqualTo(d));
                differsFromLoot |= d != loot.NextUInt();
                differsFromCombat |= d != combat.NextUInt();
            }
            Assert.That(differsFromLoot && differsFromCombat, Is.True);
        }

        [Test]
        public void SameSeed_SameStream_SameSequence()
        {
            RandomState a = RandomStreams.Loot(777), b = RandomStreams.Loot(777);

            for (int i = 0; i < 20; i++)
                Assert.That(b.NextUInt(), Is.EqualTo(a.NextUInt()));
        }

        [Test]
        public void LootResults_DontDependOnCombatDraws()
        {
            const ulong seed = 2026;
            RandomState quietLoot = RandomStreams.Loot(seed);
            uint[] expected = new uint[10];
            for (int i = 0; i < expected.Length; i++)
                expected[i] = quietLoot.NextUInt();

            RandomState combat = RandomStreams.Combat(seed);
            RandomState loot = RandomStreams.Loot(seed);
            for (int i = 0; i < 1000; i++)
                combat.NextDouble(); // a busy fight before the first drop

            for (int i = 0; i < expected.Length; i++)
                Assert.That(loot.NextUInt(), Is.EqualTo(expected[i]));
        }

        [Test]
        public void Streams_AreTheSameAsCreatingThemDirectly()
        {
            RandomState viaStreams = RandomStreams.Combat(99);
            RandomState direct = RandomState.Create(99, RandomStreams.CombatStream);

            Assert.That(viaStreams.NextUInt(), Is.EqualTo(direct.NextUInt()));
        }
    }
}
