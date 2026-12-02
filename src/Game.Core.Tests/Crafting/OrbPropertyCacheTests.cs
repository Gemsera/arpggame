using System.Collections.Generic;
using Game.Core.Crafting;
using Game.Core.Data;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Crafting
{
    /// <summary>Every orb that changes an item leaves its cached properties up to date.</summary>
    public class OrbPropertyCacheTests
    {
        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [" +
                "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}," +
                "{'id': 'local_armour_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'local_armour', 'local': true}]}",
            ["item_tags"] = "{'tags': ['armour']}",
            ["item_classes"] = "{'classes': [{'id': 'body_armour', 'size': [2, 3], 'properties': ['local_armour']}]}",
            ["item_bases"] = "{'bases': [{'id': 'vest', 'class': 'body_armour', 'tags': ['armour'], 'drop_level': 1, " +
                             "'properties': {'local_armour': 100}}]}",
            ["mods"] = "{'mods': [" +
                "{'id': 'inc_armour', 'sources': ['forge'], 'spawn': [{'tag': 'armour', 'weight': 1000}], 'tiers': [" +
                "  {'level': 1, 'grants': [{'stat': 'local_armour_inc', 'roll': [10, 20]}]}," +
                "  {'level': 20, 'grants': [{'stat': 'local_armour_inc', 'roll': [50, 60]}]}]}," +
                "{'id': 'flat_armour', 'sources': ['forge'], 'spawn': [{'tag': 'armour', 'weight': 1000}], 'tiers': [" +
                "  {'level': 1, 'grants': [{'stat': 'local_armour', 'roll': [5, 9]}]}]}]}",
            ["crafting"] = "{'temper': {'success': 1, 'fail': 0, 'drop': 0}}",
        };

        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders);
        }

        private int Armour => _data.Stats.GetIndex("local_armour");

        /// <summary>A vest with inc_armour tier 0 at 10%, properties already read (so cached).</summary>
        private Item CachedVest()
        {
            var item = new Item(_data.ItemBases[0], 50, 6, _data.Mods, _data.ModCategories);
            item.AddMod(new RolledMod(_data.Mods.GetIndex("inc_armour"), 0, new RolledValue(10f)));
            Assert.That(ArmourOf(item), Is.EqualTo(110f)); // fills the cache
            return item;
        }

        private float ArmourOf(Item item)
        {
            Assert.That(item.TryGetProperty(Armour, out ItemProperty p), Is.True);
            return p.Min;
        }

        /// <summary>The cached properties equal a fresh compile of the item's current mods.</summary>
        private void AssertMatchesFreshCompile(Item item)
        {
            ItemProperty[] fresh = ItemPropertyCompiler.Compile(item.Base, item.Mods, _data.Mods);
            Assert.That(item.Properties, Has.Count.EqualTo(fresh.Length));
            for (int i = 0; i < fresh.Length; i++)
            {
                Assert.That(item.Properties[i].StatIndex, Is.EqualTo(fresh[i].StatIndex));
                Assert.That(item.Properties[i].Min, Is.EqualTo(fresh[i].Min));
                Assert.That(item.Properties[i].Max, Is.EqualTo(fresh[i].Max));
                Assert.That(item.Properties[i].IncreasedPercent, Is.EqualTo(fresh[i].IncreasedPercent));
                Assert.That(item.Properties[i].AddedMin, Is.EqualTo(fresh[i].AddedMin));
            }
        }

        private CraftResult Use(Item item, Orb orb, ulong seed)
            => OrbCrafting.Apply(item, orb, _data.Mods, _data.OrbSettings, new GameRandom(seed), 0);

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        public void Polish_UpdatesProperties(ulong seed)
        {
            Item item = CachedVest();

            CraftResult result = Use(item, Orb.Polish, seed);

            float increased = result.NewMod.Values[0].Low;
            Assert.That(ArmourOf(item), Is.EqualTo((float)System.Math.Floor(100.0 * (1.0 + increased / 100.0) + 1e-9)));
            AssertMatchesFreshCompile(item);
        }

        [Test]
        public void Reroll_UpdatesProperties()
        {
            // The only other forge mod is flat_armour: 100 + (5..9), no increased left.
            Item item = CachedVest();

            CraftResult result = Use(item, Orb.Reroll, 1);

            Assert.That(_data.Mods[result.NewMod.ModIndex].Id, Is.EqualTo("flat_armour"));
            Assert.That(item.TryGetProperty(Armour, out ItemProperty p), Is.True);
            Assert.That(p.IncreasedPercent, Is.EqualTo(0f));
            Assert.That(p.Min, Is.EqualTo(100f + result.NewMod.Values[0].Low));
            AssertMatchesFreshCompile(item);
        }

        [Test]
        public void Temper_UpdatesProperties()
        {
            // Tier 1 rolls 50..60% increased.
            Item item = CachedVest();

            CraftResult result = Use(item, Orb.Temper, 1);

            Assert.That(result.Outcome, Is.EqualTo(CraftOutcome.Changed));
            Assert.That(result.NewMod.TierIndex, Is.EqualTo(1));
            Assert.That(ArmourOf(item), Is.InRange(150f, 160f));
            AssertMatchesFreshCompile(item);
        }

        [Test]
        public void Strip_UpdatesProperties()
        {
            Item item = CachedVest();

            Use(item, Orb.Strip, 1);

            Assert.That(item.TryGetProperty(Armour, out ItemProperty p), Is.True);
            Assert.That(p.Min, Is.EqualTo(100f));
            Assert.That(p.IsModified, Is.False);
            AssertMatchesFreshCompile(item);
        }
    }
}
