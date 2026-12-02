using System;
using System.Collections.Generic;
using Game.Core.Crafting;
using Game.Core.Data;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Crafting
{
    public class OrbCraftingTests
    {
        private static string Mod(string id, string sources, string grant)
            => "{'id': '" + id + "', 'sources': [" + sources + "], 'spawn': [{'tag': 'ring', 'weight': 1000}]," +
               " 'tiers': [{'level': 1, 'grants': [" + grant + "]}]}";

        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
                        " {'id': 'fire', 'kind': 'range', 'stage': 'offence'}]}",
            ["item_tags"] = "{'tags': ['ring']}",
            ["item_classes"] = "{'classes': [{'id': 'ring', 'size': [1, 1]}]}",
            ["item_bases"] = "{'bases': [{'id': 'ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}]}",
            ["mods"] = "{'mods': [" + string.Join(",",
                Mod("life", "'forge', 'drop'", "{'stat': 'life', 'roll': [10, 19]}"),
                Mod("fixed", "'forge'", "{'stat': 'life', 'value': 5}"),
                Mod("fire", "'forge'", "{'stat': 'fire', 'min': [1, 1], 'max': [3, 9]}"),
                Mod("drop_only", "'drop'", "{'stat': 'life', 'roll': [1, 9]}"),
                Mod("sear_only", "'sear'", "{'stat': 'life', 'value': 3}")) + "]}",
        };

        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders);
        }

        private ModRegistry Mods => _data.Mods;
        private int M(string id) => Mods.GetIndex(id);

        private Item NewRing(params string[] modIds)
        {
            var item = new Item(_data.ItemBases[0], 50, 6, Mods, _data.ModCategories);
            var random = new GameRandom(99);
            foreach (string id in modIds)
                item.AddMod(ModRoller.RollValues(Mods, M(id), 0, random));
            return item;
        }

        private static string Refusal(Item item, Orb orb, ModRegistry mods, int? target = null)
        {
            Assert.That(OrbCrafting.CanApply(item, orb, mods, target, out string reason), Is.False);
            return reason;
        }

        // --- shared rules ---

        [TestCase(Orb.Strip)]
        [TestCase(Orb.Polish)]
        public void Unidentified_IsRefused(Orb orb)
        {
            Item item = NewRing("life");
            item.MarkUnidentified();

            Assert.That(Refusal(item, orb, Mods), Does.Contain("Identify the item first"));
        }

        [TestCase(Orb.Strip)]
        [TestCase(Orb.Polish)]
        public void NoMods_IsRefused(Orb orb)
        {
            Assert.That(Refusal(NewRing(), orb, Mods), Does.Contain("no mods"));
        }

        [TestCase(-1)]
        [TestCase(1)]
        public void TargetWithoutMod_IsRefused(int target)
        {
            Assert.That(Refusal(NewRing("life"), Orb.Strip, Mods, target), Does.Contain($"no mod at position {target}"));
        }

        [Test]
        public void RefusedUse_ThrowsAndLeavesItemUnchanged()
        {
            Item item = NewRing("life");
            item.MarkUnidentified();

            Assert.Throws<InvalidOperationException>(() => OrbCrafting.Apply(item, Orb.Strip, Mods, new GameRandom(1)));
            Assert.That(item.Mods, Has.Count.EqualTo(1));
        }

        // --- strip ---

        [Test]
        public void Strip_Targeted_RemovesThatMod()
        {
            Item item = NewRing("life", "fire", "fixed");
            RolledMod fire = item.Mods[1];

            CraftResult result = OrbCrafting.Apply(item, Orb.Strip, Mods, new GameRandom(1), target: 1);

            Assert.That(result.Orb, Is.EqualTo(Orb.Strip));
            Assert.That(result.Outcome, Is.EqualTo(CraftOutcome.Changed));
            Assert.That(result.ModPosition, Is.EqualTo(1));
            Assert.That(result.OldMod, Is.SameAs(fire));
            Assert.That(result.NewMod, Is.Null);
            Assert.That(result.LostUncraftableMod, Is.False);
            Assert.That(item.Mods, Has.Count.EqualTo(2));
            Assert.That(item.Rarity, Is.EqualTo(ItemRarity.Magic));
        }

        [Test]
        public void Strip_Random_HitsEveryModSometimes()
        {
            var hit = new HashSet<int>();
            for (ulong seed = 0; seed < 200; seed++)
            {
                Item item = NewRing("life", "fire", "fixed");
                hit.Add(OrbCrafting.Apply(item, Orb.Strip, Mods, new GameRandom(seed)).ModPosition);
            }
            Assert.That(hit, Is.EquivalentTo(new[] { 0, 1, 2 }));
        }

        [Test]
        public void Strip_LastMod_LeavesNormalItem()
        {
            Item item = NewRing("life");
            OrbCrafting.Apply(item, Orb.Strip, Mods, new GameRandom(1));

            Assert.That(item.Mods, Is.Empty);
            Assert.That(item.Rarity, Is.EqualTo(ItemRarity.Normal));
        }

        [TestCase("drop_only")]
        [TestCase("sear_only")]
        public void Strip_UncraftableMod_IsReportedLost(string id)
        {
            Item item = NewRing("life", id);
            CraftResult result = OrbCrafting.Apply(item, Orb.Strip, Mods, new GameRandom(1), target: 1);

            Assert.That(result.LostUncraftableMod, Is.True);
        }

        [Test]
        public void Preview_WarnsWhenStripCouldHitUncraftableMod()
        {
            Item safe = NewRing("life", "fire");
            Item risky = NewRing("life", "drop_only");

            Assert.That(OrbCrafting.CouldLoseUncraftableMod(safe, Orb.Strip, Mods, null), Is.False);
            Assert.That(OrbCrafting.CouldLoseUncraftableMod(risky, Orb.Strip, Mods, null), Is.True);
            Assert.That(OrbCrafting.CouldLoseUncraftableMod(risky, Orb.Strip, Mods, 0), Is.False);
            Assert.That(OrbCrafting.CouldLoseUncraftableMod(risky, Orb.Strip, Mods, 1), Is.True);
        }

        [Test]
        public void Preview_NeverWarnsForPolish_OrRefusedUses()
        {
            Item risky = NewRing("drop_only");
            Assert.That(OrbCrafting.CouldLoseUncraftableMod(risky, Orb.Polish, Mods, null), Is.False);

            risky.MarkUnidentified();
            Assert.That(OrbCrafting.CouldLoseUncraftableMod(risky, Orb.Strip, Mods, null), Is.False);
        }

        // --- polish ---

        [Test]
        public void Polish_KeepsModTierAndPosition_RerollsValues()
        {
            var values = new HashSet<float>();
            for (ulong seed = 0; seed < 100; seed++)
            {
                Item item = NewRing("fixed", "life");
                CraftResult result = OrbCrafting.Apply(item, Orb.Polish, Mods, new GameRandom(seed), target: 1);

                Assert.That(result.Outcome, Is.EqualTo(CraftOutcome.Changed));
                Assert.That(result.NewMod.ModIndex, Is.EqualTo(M("life")));
                Assert.That(result.NewMod.TierIndex, Is.EqualTo(0));
                Assert.That(item.Mods[1], Is.SameAs(result.NewMod));
                Assert.That(result.NewMod.Values[0].Low, Is.InRange(10f, 19f));
                Assert.That(result.LostUncraftableMod, Is.False);
                values.Add(result.NewMod.Values[0].Low);
            }
            Assert.That(values.Count, Is.GreaterThan(5));
        }

        [Test]
        public void Polish_RangeMod_RerollsTheRollableEnd()
        {
            Item item = NewRing("fire");
            CraftResult result = OrbCrafting.Apply(item, Orb.Polish, Mods, new GameRandom(3));

            Assert.That(result.NewMod.Values[0].Low, Is.EqualTo(1f));
            Assert.That(result.NewMod.Values[0].High, Is.InRange(3f, 9f));
        }

        [Test]
        public void Polish_KeepsUncraftableMods()
        {
            Item item = NewRing("drop_only");
            CraftResult result = OrbCrafting.Apply(item, Orb.Polish, Mods, new GameRandom(4));

            Assert.That(item.Mods[0].ModIndex, Is.EqualTo(M("drop_only")));
            Assert.That(result.LostUncraftableMod, Is.False);
        }

        [Test]
        public void Polish_Random_SkipsFixedValueMods()
        {
            for (ulong seed = 0; seed < 50; seed++)
            {
                Item item = NewRing("fixed", "sear_only", "life");
                Assert.That(OrbCrafting.Apply(item, Orb.Polish, Mods, new GameRandom(seed)).ModPosition, Is.EqualTo(2));
            }
        }

        [Test]
        public void Polish_NothingToPolish_IsRefused()
        {
            Assert.That(Refusal(NewRing("fixed"), Orb.Polish, Mods), Does.Contain("No mod on the item can be changed by Polish"));
            Assert.That(Refusal(NewRing("life", "fixed"), Orb.Polish, Mods, 1), Does.Contain("Polish can't change 'fixed'"));
        }

        // --- determinism and arguments ---

        [Test]
        public void SameSeed_SameResult()
        {
            Item a = NewRing("life", "fire"), b = NewRing("life", "fire");
            CraftResult ra = OrbCrafting.Apply(a, Orb.Polish, Mods, new GameRandom(77));
            CraftResult rb = OrbCrafting.Apply(b, Orb.Polish, Mods, new GameRandom(77));

            Assert.That(ra.ModPosition, Is.EqualTo(rb.ModPosition));
            Assert.That(ra.NewMod.Values, Is.EqualTo(rb.NewMod.Values));
        }

        [Test]
        public void Nulls_Throw()
        {
            Item item = NewRing("life");
            Assert.Throws<ArgumentNullException>(() => OrbCrafting.CanApply(null, Orb.Strip, Mods, null, out _));
            Assert.Throws<ArgumentNullException>(() => OrbCrafting.CanApply(item, Orb.Strip, null, null, out _));
            Assert.Throws<ArgumentNullException>(() => OrbCrafting.Apply(item, Orb.Strip, Mods, null));
        }
    }
}