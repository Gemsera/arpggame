using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using NUnit.Framework;

namespace Game.Core.Tests.Loot
{
    /// <summary>LootPile.Roll: one roll plus extra rolls, seeds and the angle all from the loot stream.</summary>
    public class LootPileTests
    {
        private GameData _data = null!;

        [OneTimeSetUp]
        public void LoadData()
        {
            _data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
        }

        private static string Describe(IReadOnlyList<Item> items)
            => string.Join("; ", items.Select(i => $"{i.Base.Id}/{i.Rarity}/{i.Mods.Count}"));

        [Test]
        public void TheSameStream_GivesTheSamePile()
        {
            RandomState a = RandomStreams.Loot(42);
            RandomState b = RandomStreams.Loot(42);

            LootPile first = LootPile.Roll(_data, 10, MonsterRarity.Rare, 2, ref a);
            LootPile second = LootPile.Roll(_data, 10, MonsterRarity.Rare, 2, ref b);

            Assert.That(Describe(second.Items), Is.EqualTo(Describe(first.Items)));
            Assert.That(second.StartAngle, Is.EqualTo(first.StartAngle));
        }

        [Test]
        public void NoExtraRolls_IsOneLootGeneratorRoll_WithTheStreamsNextSeed()
        {
            RandomState stream = RandomStreams.Loot(7);
            RandomState copy = stream;
            ulong seed = copy.NextULong();

            LootPile pile = LootPile.Roll(_data, 10, MonsterRarity.Rare, 0, ref stream);

            Assert.That(Describe(pile.Items),
                        Is.EqualTo(Describe(LootGenerator.Roll(new LootRequest(10, MonsterRarity.Rare, seed), _data))));
        }

        [Test]
        public void ExtraRolls_AddRollsWithTheFollowingSeeds()
        {
            RandomState stream = RandomStreams.Loot(7);
            RandomState copy = stream;
            var expected = new List<Item>();
            for (int i = 0; i < 4; i++)
                expected.AddRange(LootGenerator.Roll(new LootRequest(10, MonsterRarity.Rare, copy.NextULong()), _data));

            LootPile pile = LootPile.Roll(_data, 10, MonsterRarity.Rare, 3, ref stream);

            Assert.That(Describe(pile.Items), Is.EqualTo(Describe(expected)));
        }

        [Test]
        public void ExtraRolls_GiveMoreDropsOverManyKills()
        {
            RandomState a = RandomStreams.Loot(1);
            RandomState b = RandomStreams.Loot(1);
            int plain = 0, extra = 0;
            for (int i = 0; i < 200; i++)
            {
                plain += LootPile.Roll(_data, 10, MonsterRarity.Normal, 0, ref a).Items.Count;
                extra += LootPile.Roll(_data, 10, MonsterRarity.Normal, 5, ref b).Items.Count;
            }

            Assert.That(extra, Is.GreaterThan(plain * 3)); // six rolls a kill instead of one
        }

        [Test]
        public void NegativeExtraRolls_CountAsNone()
        {
            RandomState a = RandomStreams.Loot(3);
            RandomState b = RandomStreams.Loot(3);

            LootPile negative = LootPile.Roll(_data, 10, MonsterRarity.Rare, -5, ref a);
            LootPile none = LootPile.Roll(_data, 10, MonsterRarity.Rare, 0, ref b);

            Assert.That(Describe(negative.Items), Is.EqualTo(Describe(none.Items)));
        }

        [Test]
        public void Rolling_MovesOnlyTheGivenStream_AndAdvancesIt()
        {
            RandomState loot = RandomStreams.Loot(9);
            RandomState combat = RandomStreams.Combat(9);
            RandomState combatCopy = combat;
            RandomState before = loot;

            LootPile.Roll(_data, 10, MonsterRarity.Rare, 1, ref loot);

            Assert.That(combat.NextULong(), Is.EqualTo(combatCopy.NextULong())); // untouched
            Assert.That(loot.NextULong(), Is.Not.EqualTo(before.NextULong()));   // moved on
        }

        [Test]
        public void TheStartAngle_IsBetweenZeroAndTwoPi()
        {
            RandomState stream = RandomStreams.Loot(11);
            for (int i = 0; i < 100; i++)
            {
                double angle = LootPile.Roll(_data, 10, MonsterRarity.Normal, 0, ref stream).StartAngle;
                Assert.That(angle, Is.GreaterThanOrEqualTo(0.0).And.LessThan(2.0 * Math.PI));
            }
        }

        [Test]
        public void NullData_Throws()
        {
            RandomState stream = RandomStreams.Loot(1);

            Assert.Throws<ArgumentNullException>(() => LootPile.Roll(null!, 10, MonsterRarity.Rare, 0, ref stream));
        }
    }
}
