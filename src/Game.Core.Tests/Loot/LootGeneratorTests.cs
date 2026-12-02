using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using NUnit.Framework;

namespace Game.Core.Tests.Loot
{
    public class LootGeneratorTests
    {
        private static string Mod(string id, string sources, string spawn)
            => "{'id': '" + id + "', 'sources': [" + sources + "], 'spawn': [" + spawn + "]," +
               " 'tiers': [{'level': 1, 'grants': [{'stat': 'life', 'roll': [1, 9]}]}]}";

        private static Dictionary<string, string> Folders(string bases = null) => new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]}",
            ["item_tags"] = "{'tags': ['belt', 'ring']}",
            ["item_classes"] = "{'classes': [{'id': 'belt', 'size': [2, 1]}, {'id': 'ring', 'size': [1, 1]}]}",
            ["item_bases"] = bases ?? "{'bases': [" +
                "{'id': 'low_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}," +
                "{'id': 'high_belt', 'class': 'belt', 'tags': ['belt'], 'drop_level': 30}," +
                "{'id': 'mold_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1, 'drop_weight': 0}]}",
            ["mods"] = "{'mods': [" + string.Join(",",
                Mod("drop_a", "'forge', 'drop'", "{'tag': 'ring', 'weight': 1000}, {'tag': 'belt', 'weight': 1000}"),
                Mod("drop_b", "'drop'", "{'tag': 'ring', 'weight': 1000}, {'tag': 'belt', 'weight': 1000}"),
                Mod("forge_only", "'forge'", "{'tag': 'ring', 'weight': 1000}, {'tag': 'belt', 'weight': 1000}")) + "]}",
            ["drop_rates"] = "{'monster_rarities': {" +
                "'normal': {'items': 1.5, 'mod_counts': [1, 1]}," +      // half normal, half 1 mod
                "'magic': {'items': 1, 'mod_counts': [0, 0, 0, 0, 1]}," + // always 4 mods rolled
                "'rare': {'items': 2, 'mod_counts': [0, 1, 1]}," +
                "'unique': {'items': 0, 'mod_counts': [1]}}," +
                " 'mod_caps': [0, 0, 0, 1, 1, 0, 1]," +                     // caps 3, 4 or 6
                " 'max_quantity_bonus': 100, 'max_rarity_bonus': 100}",
        };

        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders());
        }

        private List<Item> RollMany(MonsterRarity rarity, int kills, int itemLevel = 60, int quantity = 0, int rarityBonus = 0)
        {
            var all = new List<Item>();
            for (int seed = 0; seed < kills; seed++)
                all.AddRange(LootGenerator.Roll(new LootRequest(itemLevel, rarity, (ulong)seed, quantity, rarityBonus), _data));
            return all;
        }

        // --- determinism ---

        [Test]
        public void SameRequestAndSeed_SameLoot()
        {
            var request = new LootRequest(60, MonsterRarity.Rare, 1234, quantityBonus: 50, rarityBonus: 50);
            IReadOnlyList<Item> a = LootGenerator.Roll(request, _data);
            IReadOnlyList<Item> b = LootGenerator.Roll(request, _data);

            Assert.That(a.Count, Is.EqualTo(b.Count));
            for (int i = 0; i < a.Count; i++)
            {
                Assert.That(a[i].Base, Is.SameAs(b[i].Base));
                Assert.That(a[i].ModCap, Is.EqualTo(b[i].ModCap));
                Assert.That(a[i].Mods.Select(m => m.ModIndex), Is.EqualTo(b[i].Mods.Select(m => m.ModIndex)));
                Assert.That(a[i].Mods.Select(m => m.Values[0].Low), Is.EqualTo(b[i].Mods.Select(m => m.Values[0].Low)));
            }
        }

        // --- item count ---

        [Test]
        public void ItemCount_WholePartPlusChanceForFraction()
        {
            // normal: 1.5 expected → 1 or 2 items, averaging 1.5.
            var counts = new List<int>();
            for (int seed = 0; seed < 4000; seed++)
                counts.Add(LootGenerator.Roll(new LootRequest(60, MonsterRarity.Normal, (ulong)seed), _data).Count);

            Assert.That(counts.Distinct().OrderBy(c => c), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(counts.Average(), Is.EqualTo(1.5).Within(0.05));
        }

        [Test]
        public void QuantityBonus_ScalesCount_AndIsCapped()
        {
            Assert.That(RollMany(MonsterRarity.Magic, 500, quantity: 100).Count, Is.EqualTo(1000)); // 1 × 2
            Assert.That(RollMany(MonsterRarity.Magic, 500, quantity: 400).Count, Is.EqualTo(1000)); // capped at +100%
            Assert.That(RollMany(MonsterRarity.Magic, 500, quantity: -100).Count, Is.EqualTo(0));
        }

        [Test]
        public void ZeroExpectedItems_DropsNothing()
        {
            Assert.That(RollMany(MonsterRarity.Unique, 100), Is.Empty);
        }

        // --- base ---

        [Test]
        public void Base_RespectsDropLevelAndDropWeight()
        {
            HashSet<string> low = RollMany(MonsterRarity.Rare, 300, itemLevel: 10).Select(i => i.Base.Id).ToHashSet();
            HashSet<string> high = RollMany(MonsterRarity.Rare, 300, itemLevel: 40).Select(i => i.Base.Id).ToHashSet();

            Assert.That(low, Is.EquivalentTo(new[] { "low_ring" }));
            Assert.That(high, Is.EquivalentTo(new[] { "low_ring", "high_belt" }));
        }

        [Test]
        public void NoBaseCanDrop_DropsNothing()
        {
            _data = TestData.Load(Folders("{'bases': [{'id': 'r', 'class': 'ring', 'tags': ['ring'], 'drop_level': 50}]}"));
            Assert.That(RollMany(MonsterRarity.Rare, 50, itemLevel: 10), Is.Empty);
        }

        [Test]
        public void Items_GetTheRequestItemLevel()
        {
            Assert.That(RollMany(MonsterRarity.Rare, 50, itemLevel: 37).Select(i => i.ItemLevel).Distinct(), Is.EqualTo(new[] { 37 }));
        }

        // --- mod count and rarity bonus (option A) ---

        private static double ShareWithMods(List<Item> items) => items.Count(i => i.Mods.Count > 0) / (double)items.Count;

        [Test]
        public void ModCount_FollowsWeights()
        {
            Assert.That(ShareWithMods(RollMany(MonsterRarity.Normal, 4000)), Is.EqualTo(0.5).Within(0.03));
        }

        [Test]
        public void RarityBonus_ScalesEveryCountWithMods_AndIsCapped()
        {
            // weights [1, 1] → [1, 2] at +100%: 2/3 have mods. +300% is capped at +100%.
            Assert.That(ShareWithMods(RollMany(MonsterRarity.Normal, 4000, rarityBonus: 100)), Is.EqualTo(2.0 / 3).Within(0.03));
            Assert.That(ShareWithMods(RollMany(MonsterRarity.Normal, 4000, rarityBonus: 300)), Is.EqualTo(2.0 / 3).Within(0.03));
        }

        [Test]
        public void FewerModsFit_ItemKeepsWhatFit()
        {
            // Magic always rolls 4 mods, but only drop_a and drop_b can drop.
            foreach (Item item in RollMany(MonsterRarity.Magic, 200))
                Assert.That(item.Mods.Count, Is.EqualTo(2));
        }

        [Test]
        public void ForgeOnlyMods_NeverDrop()
        {
            int forgeOnly = _data.Mods.GetIndex("forge_only");
            foreach (Item item in RollMany(MonsterRarity.Rare, 500))
                Assert.That(item.Mods.Select(m => m.ModIndex), Has.None.EqualTo(forgeOnly));
        }

        // --- mod cap ---

        [Test]
        public void ModCap_ComesFromWeights_NeverBelowRolledModCount()
        {
            // Normal: rolled count 0 or 1 → caps 3, 4 or 6. Magic: rolled 4 → caps 4 or 6.
            HashSet<int> normalCaps = RollMany(MonsterRarity.Normal, 1000).Select(i => i.ModCap).ToHashSet();
            HashSet<int> magicCaps = RollMany(MonsterRarity.Magic, 500).Select(i => i.ModCap).ToHashSet();

            Assert.That(normalCaps, Is.EquivalentTo(new[] { 3, 4, 6 }));
            Assert.That(magicCaps, Is.EquivalentTo(new[] { 4, 6 }));
        }

        [Test]
        public void ModCap_FallsBackToModCount_WhenNoWeightIsHighEnough()
        {
            Dictionary<string, string> folders = Folders();
            folders["drop_rates"] = folders["drop_rates"].Replace("'mod_caps': [0, 0, 0, 1, 1, 0, 1]", "'mod_caps': [1, 1]");
            _data = TestData.Load(folders);

            foreach (Item item in RollMany(MonsterRarity.Magic, 100))
                Assert.That(item.ModCap, Is.EqualTo(4));
        }

        // --- identification ---

        [Test]
        public void ItemsWithMods_DropUnidentified_NormalItemsDoNot()
        {
            List<Item> items = RollMany(MonsterRarity.Normal, 1000);

            Assert.That(items.Where(i => i.Mods.Count > 0).All(i => !i.IsIdentified), Is.True);
            Assert.That(items.Where(i => i.Mods.Count == 0).All(i => i.IsIdentified), Is.True);
            Assert.That(items.Any(i => i.Mods.Count > 0) && items.Any(i => i.Mods.Count == 0), Is.True);
        }

        // --- errors ---

        [Test]
        public void BadArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => LootGenerator.Roll(new LootRequest(1, MonsterRarity.Normal, 1), null));
            Assert.Throws<ArgumentOutOfRangeException>(() => LootGenerator.Roll(new LootRequest(0, MonsterRarity.Normal, 1), _data));
        }

        [Test]
        public void NoDropRates_Throws()
        {
            Dictionary<string, string> folders = Folders();
            folders.Remove("drop_rates");
            _data = TestData.Load(folders);

            Assert.Throws<InvalidOperationException>(() => LootGenerator.Roll(new LootRequest(1, MonsterRarity.Normal, 1), _data));
        }

        [Test]
        public void RepoData_RollsLoot()
        {
            // Your real data rolls without errors and every item is legal by construction.
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
            for (int seed = 0; seed < 200; seed++)
            {
                foreach (Item item in LootGenerator.Roll(new LootRequest(70, MonsterRarity.Rare, (ulong)seed), data))
                    Assert.That(item.Mods.Count, Is.LessThanOrEqualTo(item.ModCap));
            }
        }
    }
}