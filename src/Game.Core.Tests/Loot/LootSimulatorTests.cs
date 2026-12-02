using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using NUnit.Framework;

namespace Game.Core.Tests.Loot
{
    public class LootSimulatorTests
    {
        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]}",
            ["item_tags"] = "{'tags': ['ring']}",
            ["item_classes"] = "{'classes': [{'id': 'ring', 'size': [1, 1]}]}",
            ["item_bases"] = "{'bases': [" +
                "{'id': 'coral_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}," +
                "{'id': 'iron_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}]}",
            ["mods"] = "{'mods': [" +
                "{'id': 'life_a', 'sources': ['drop'], 'spawn': [{'tag': 'ring', 'weight': 1000}], 'tiers': [{'level': 1, 'grants': [{'stat': 'life', 'roll': [1, 9]}]}]}," +
                "{'id': 'life_b', 'sources': ['drop'], 'spawn': [{'tag': 'ring', 'weight': 1000}], 'tiers': [{'level': 1, 'grants': [{'stat': 'life', 'roll': [1, 9]}]}]}]}",
            ["drop_rates"] = "{'monster_rarities': {" +
                "'normal': {'items': 1.5, 'mod_counts': [1, 1, 1]}," +
                "'magic': {'items': 1, 'mod_counts': [1]}," +
                "'rare': {'items': 1, 'mod_counts': [1]}," +
                "'unique': {'items': 0, 'mod_counts': [1]}}," +
                " 'mod_caps': [0, 0, 1, 1], 'max_quantity_bonus': 100, 'max_rarity_bonus': 100}",
        };

        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders);
        }

        [Test]
        public void Report_RecordsSettings()
        {
            LootReport r = LootSimulator.Run(_data, MonsterRarity.Normal, 42, 10);

            Assert.That(r.MonsterRarity, Is.EqualTo(MonsterRarity.Normal));
            Assert.That(r.ItemLevel, Is.EqualTo(42));
            Assert.That(r.Kills, Is.EqualTo(10));
        }

        [Test]
        public void EveryBreakdown_CountsEachItemOnce()
        {
            LootReport r = LootSimulator.Run(_data, MonsterRarity.Normal, 10, 2000);

            Assert.That(r.Items, Is.GreaterThan(0));
            Assert.That(r.ByRarity.Sum(), Is.EqualTo(r.Items));
            Assert.That(r.ModCounts.Values.Sum(), Is.EqualTo(r.Items));
            Assert.That(r.ModCaps.Values.Sum(), Is.EqualTo(r.Items));
            Assert.That(r.Bases.Values.Sum(), Is.EqualTo(r.Items));
        }

        [Test]
        public void ModsCount_ItemsCarryingThem()
        {
            LootReport r = LootSimulator.Run(_data, MonsterRarity.Normal, 10, 2000);

            int modsOnItems = r.ModCounts.Sum(kv => kv.Key * kv.Value);
            Assert.That(r.Mods.Values.Sum(), Is.EqualTo(modsOnItems));
            Assert.That(r.Mods.Keys, Is.EquivalentTo(new[] { "life_a", "life_b" }));
        }

        [Test]
        public void Unidentified_MatchesItemsWithMods()
        {
            LootReport r = LootSimulator.Run(_data, MonsterRarity.Normal, 10, 2000);

            Assert.That(r.Unidentified, Is.EqualTo(r.Items - r.ModCounts.GetValueOrDefault(0)));
            Assert.That(r.ByRarity[(int)ItemRarity.Normal], Is.EqualTo(r.ModCounts.GetValueOrDefault(0)));
        }

        [Test]
        public void MatchesLootGenerator_KillByKill()
        {
            // Kill i uses seed firstSeed + i.
            LootReport r = LootSimulator.Run(_data, MonsterRarity.Normal, 10, 50, firstSeed: 1000);

            int items = 0;
            for (ulong seed = 1000; seed < 1050; seed++)
                items += LootGenerator.Roll(new LootRequest(10, MonsterRarity.Normal, seed), _data).Count;

            Assert.That(r.Items, Is.EqualTo(items));
        }

        [Test]
        public void SameArguments_SameReport()
        {
            LootReport a = LootSimulator.Run(_data, MonsterRarity.Normal, 10, 500, firstSeed: 7, rarityBonus: 50);
            LootReport b = LootSimulator.Run(_data, MonsterRarity.Normal, 10, 500, firstSeed: 7, rarityBonus: 50);

            Assert.That(a.Items, Is.EqualTo(b.Items));
            Assert.That(a.ModCounts, Is.EquivalentTo(b.ModCounts));
            Assert.That(a.Bases, Is.EquivalentTo(b.Bases));
            Assert.That(a.Mods, Is.EquivalentTo(b.Mods));
        }

        [Test]
        public void Bonuses_ArePassedThrough()
        {
            LootReport plain = LootSimulator.Run(_data, MonsterRarity.Magic, 10, 300);
            LootReport doubled = LootSimulator.Run(_data, MonsterRarity.Magic, 10, 300, quantityBonus: 100);

            Assert.That(plain.Items, Is.EqualTo(300));
            Assert.That(doubled.Items, Is.EqualTo(600));
        }

        [Test]
        public void ZeroKills_EmptyReport()
        {
            LootReport r = LootSimulator.Run(_data, MonsterRarity.Rare, 10, 0);

            Assert.That(r.Items, Is.EqualTo(0));
            Assert.That(r.ModCounts, Is.Empty);
            Assert.That(r.Bases, Is.Empty);
        }

        [Test]
        public void BadArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => LootSimulator.Run(null, MonsterRarity.Normal, 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => LootSimulator.Run(_data, MonsterRarity.Normal, 1, -1));
        }
    }
}