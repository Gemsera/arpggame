using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    public class ItemTests
    {
        private const float Tol = 1e-4f;

        private static readonly StatSource Ring1 = new StatSource(StatSourceKind.Item, 1);

        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [" +
                "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'fire', 'kind': 'range', 'stage': 'offence'}]}",
            ["item_tags"] = "{'tags': ['belt', 'ring']}",
            ["item_classes"] = "{'classes': [{'id': 'belt', 'size': [2, 1]}, {'id': 'ring', 'size': [1, 1]}]}",
            ["item_bases"] = "{'bases': [" +
                "{'id': 'coral_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1, 'implicits': [{'stat': 'life', 'value': 5}]}]}",
            ["mod_tags"] = "{'tags': ['life']}",
            ["mod_categories"] = "{'categories': {'life': 1, 'damage': 2}}",
            ["mods"] = "{'mods': [" +
                Mod("flat_life", "'categories': ['life'], 'spawn': [{'tag': 'ring', 'weight': 1000}]",
                    "{'level': 1, 'grants': [{'stat': 'life', 'roll': [10, 19]}]}, {'level': 20, 'grants': [{'stat': 'life', 'roll': [20, 34]}]}") + "," +
                Mod("life_and_armour", "'categories': ['life'], 'spawn': [{'tag': 'ring', 'weight': 500}]",
                    "{'level': 1, 'grants': [{'stat': 'life', 'roll': [5, 9]}, {'stat': 'armour', 'roll': [10, 20]}]}") + "," +
                Mod("other_life", "'group': 'flat_life', 'spawn': [{'tag': 'ring', 'weight': 100}]",
                    "{'level': 1, 'grants': [{'stat': 'life', 'roll': [1, 2]}]}") + "," +
                Mod("flat_armour", "'spawn': [{'tag': 'ring', 'weight': 1000}]",
                    "{'level': 1, 'grants': [{'stat': 'armour', 'roll': [10, 20]}]}") + "," +
                Mod("added_fire", "'categories': ['damage'], 'spawn': [{'tag': 'ring', 'weight': 1000}]",
                    "{'level': 1, 'grants': [{'stat': 'fire', 'min': [1, 2], 'max': [3, 4]}]}") + "," +
                Mod("belt_only", "'spawn': [{'tag': 'belt', 'weight': 1000}]",
                    "{'level': 1, 'grants': [{'stat': 'armour', 'roll': [1, 2]}]}") +
                "]}",
        };

        private static string Mod(string id, string fields, string tiers)
            => "{'id': '" + id + "', 'sources': ['forge', 'drop'], " + fields + ", 'tiers': [" + tiers + "]}";

        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders);
        }

        private int M(string id) => _data.Mods.GetIndex(id);

        private Item NewRing(int itemLevel = 30, int modCap = 6)
            => new Item(_data.ItemBases[_data.ItemBases.GetIndex("coral_ring")], itemLevel, modCap, _data.Mods, _data.ModCategories);

        private RolledMod Life(float value = 15f, int tier = 0) => new RolledMod(M("flat_life"), tier, new RolledValue(value));
        private RolledMod Armour() => new RolledMod(M("flat_armour"), 0, new RolledValue(12f));
        private RolledMod Fire() => new RolledMod(M("added_fire"), 0, new RolledValue(2f, 3f));
        private RolledMod Hybrid() => new RolledMod(M("life_and_armour"), 0, new RolledValue(6f), new RolledValue(15f));

        private static string Refusal(Item item, int mod, int tier)
        {
            Assert.That(item.CanAdd(mod, tier, out string reason), Is.False);
            return reason;
        }

        // --- creation ---

        [Test]
        public void NewItem_IsNormal_WithNoMods()
        {
            Item item = NewRing(itemLevel: 12, modCap: 4);

            Assert.That(item.Base.Id, Is.EqualTo("coral_ring"));
            Assert.That(item.ItemLevel, Is.EqualTo(12));
            Assert.That(item.ModCap, Is.EqualTo(4));
            Assert.That(item.Mods, Is.Empty);
            Assert.That(item.Rarity, Is.EqualTo(ItemRarity.Normal));
        }

        [Test]
        public void BadArguments_Throw()
        {
            ItemBaseDefinition ring = _data.ItemBases[0];
            Assert.Throws<ArgumentOutOfRangeException>(() => new Item(ring, 0, 6, _data.Mods, _data.ModCategories));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Item(ring, 1, -1, _data.Mods, _data.ModCategories));
            Assert.Throws<ArgumentNullException>(() => new Item(null, 1, 6, _data.Mods, _data.ModCategories));
            Assert.Throws<ArgumentNullException>(() => new Item(ring, 1, 6, null, _data.ModCategories));
            Assert.Throws<ArgumentNullException>(() => new Item(ring, 1, 6, _data.Mods, null));
        }

        // --- identification ---

        [Test]
        public void NewItem_IsIdentified_AndCanBeHiddenAndRevealed()
        {
            Item item = NewRing();
            Assert.That(item.IsIdentified, Is.True);

            item.MarkUnidentified();
            Assert.That(item.IsIdentified, Is.False);

            item.Identify();
            Assert.That(item.IsIdentified, Is.True);
        }

        [Test]
        public void Unidentified_DoesNotChangeModsOrStats()
        {
            Item item = NewRing();
            item.AddMod(Life(15f));
            item.MarkUnidentified();

            var stats = new StatCollection(_data.Stats);
            item.ApplyTo(stats, Ring1);

            Assert.That(item.Rarity, Is.EqualTo(ItemRarity.Magic));
            Assert.That(stats.Sum(_data.Stats.GetIndex("life")), Is.EqualTo(20f));
        }

        // --- rarity ---

        [Test]
        public void Rarity_FollowsModCount()
        {
            Item item = NewRing();

            item.AddMod(Life());
            Assert.That(item.Rarity, Is.EqualTo(ItemRarity.Magic));
            item.AddMod(Armour());
            Assert.That(item.Rarity, Is.EqualTo(ItemRarity.Magic));
            item.AddMod(Fire());
            Assert.That(item.Rarity, Is.EqualTo(ItemRarity.Rare));

            item.RemoveModAt(0);
            Assert.That(item.Rarity, Is.EqualTo(ItemRarity.Magic));
        }

        // --- legality ---

        [Test]
        public void ModCap_IsEnforced()
        {
            Item item = NewRing(modCap: 2);
            item.AddMod(Life());
            item.AddMod(Armour());

            Assert.That(Refusal(item, M("added_fire"), 0), Does.Contain("already has 2 of 2 mods"));
            Assert.Throws<InvalidOperationException>(() => item.AddMod(Fire()));
        }

        [Test]
        public void ZeroModCap_AllowsNoMods()
        {
            Assert.That(Refusal(NewRing(modCap: 0), M("flat_life"), 0), Does.Contain("0 of 0"));
        }

        [Test]
        public void SameGroup_IsBlocked()
        {
            Item item = NewRing();
            item.AddMod(Life());

            Assert.That(Refusal(item, M("other_life"), 0), Does.Contain("shares group 'flat_life' with 'flat_life'"));
        }

        [Test]
        public void CategoryCap_IsBlocked_ForHybridsToo()
        {
            // life cap is 1; the hybrid lists "life", so it counts.
            Item item = NewRing();
            item.AddMod(Life());

            Assert.That(Refusal(item, M("life_and_armour"), 0), Does.Contain("1 of 1 'life' mods"));
        }

        [Test]
        public void CategoryCap_CountsOnlyListedCategories()
        {
            // flat_armour lists no categories, so the full life category doesn't block it.
            Item item = NewRing();
            item.AddMod(Hybrid());

            Assert.That(item.CanAdd(M("flat_armour"), 0, out _), Is.True);
        }

        [Test]
        public void TierAboveItemLevel_IsBlocked()
        {
            Item item = NewRing(itemLevel: 10);

            Assert.That(item.CanAdd(M("flat_life"), 0, out _), Is.True);
            Assert.That(Refusal(item, M("flat_life"), 1), Does.Contain("needs item level 20"));
        }

        [Test]
        public void ModThatCantSpawnOnBase_IsBlocked()
        {
            Assert.That(Refusal(NewRing(), M("belt_only"), 0), Does.Contain("can't spawn on 'coral_ring'"));
        }

        [Test]
        public void BadIndices_Throw()
        {
            Item item = NewRing();

            Assert.Throws<ArgumentOutOfRangeException>(() => item.CanAdd(-1, 0, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => item.CanAdd(_data.Mods.Count, 0, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => item.CanAdd(M("flat_life"), 2, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => item.RemoveModAt(0));
        }

        // --- values ---

        [Test]
        public void WrongValueCount_Throws()
        {
            var ex = Assert.Throws<ArgumentException>(() =>
                NewRing().AddMod(new RolledMod(M("life_and_armour"), 0, new RolledValue(6f))));
            Assert.That(ex.Message, Does.Contain("has 2 roll(s); got 1"));
        }

        [TestCase(9f)]
        [TestCase(20f)]
        public void ValueOutOfBounds_Throws(float value)
        {
            Item item = NewRing();
            var ex = Assert.Throws<ArgumentException>(() => item.AddMod(Life(value)));
            Assert.That(ex.Message, Does.Contain("'flat_life' tier 0, roll 0"));
            Assert.That(item.Mods, Is.Empty);
        }

        [Test]
        public void RangeValues_AreChecked()
        {
            Assert.Throws<ArgumentException>(() =>
                NewRing().AddMod(new RolledMod(M("added_fire"), 0, new RolledValue(2f, 5f))));
        }

        // --- remove and replace ---

        [Test]
        public void Remove_FreesGroupAndCategory()
        {
            Item item = NewRing();
            item.AddMod(Life());

            RolledMod removed = item.RemoveModAt(0);

            Assert.That(removed.ModIndex, Is.EqualTo(M("flat_life")));
            Assert.That(item.CanAdd(M("other_life"), 0, out _), Is.True);
            Assert.That(item.CanAdd(M("life_and_armour"), 0, out _), Is.True);
        }

        [Test]
        public void Replace_FreesTheReplacedModFirst()
        {
            // life cap 1: adding the hybrid is blocked, but replacing flat_life with it is fine.
            Item item = NewRing();
            item.AddMod(Armour());
            item.AddMod(Life());

            Assert.That(item.CanAdd(M("life_and_armour"), 0, out _), Is.False);
            Assert.That(item.CanReplace(1, M("life_and_armour"), 0, out _), Is.True);

            RolledMod old = item.ReplaceModAt(1, Hybrid());

            Assert.That(old.ModIndex, Is.EqualTo(M("flat_life")));
            Assert.That(item.Mods[1].ModIndex, Is.EqualTo(M("life_and_armour")));
            Assert.That(item.Mods, Has.Count.EqualTo(2));
        }

        [Test]
        public void Replace_AtFullCap_IsAllowed()
        {
            Item item = NewRing(modCap: 1);
            item.AddMod(Armour());

            Assert.That(item.CanReplace(0, M("added_fire"), 0, out _), Is.True);
        }

        [Test]
        public void Replace_StillChecksOtherMods()
        {
            Item item = NewRing();
            item.AddMod(Life());
            item.AddMod(Armour());

            Assert.That(item.CanReplace(1, M("other_life"), 0, out string reason), Is.False);
            Assert.That(reason, Does.Contain("shares group"));
            Assert.Throws<ArgumentOutOfRangeException>(() => item.CanReplace(5, M("flat_life"), 0, out _));
        }

        // --- mod cap changes ---

        [Test]
        public void SetModCap()
        {
            Item item = NewRing(modCap: 2);
            item.AddMod(Life());
            item.AddMod(Armour());

            item.SetModCap(4);
            Assert.That(item.CanAdd(M("added_fire"), 0, out _), Is.True);

            Assert.Throws<ArgumentOutOfRangeException>(() => item.SetModCap(1));
            item.SetModCap(2);
            Assert.That(item.ModCap, Is.EqualTo(2));
        }

        // --- stats ---

        // --- revision ---

        [Test]
        public void Revision_GoesUpWhenModsChange()
        {
            Item ring = NewRing();
            Assert.That(ring.Revision, Is.EqualTo(0));

            ring.AddMod(Life());
            Assert.That(ring.Revision, Is.EqualTo(1));
            ring.ReplaceModAt(0, Life(18f));
            Assert.That(ring.Revision, Is.EqualTo(2));
            ring.RemoveModAt(0);
            Assert.That(ring.Revision, Is.EqualTo(3));
        }

        [Test]
        public void Revision_StaysForChangesThatDontTouchMods()
        {
            Item ring = NewRing();
            ring.AddMod(Life());

            ring.SetModCap(5);
            ring.MarkUnidentified();
            ring.Identify();
            _ = ring.Properties;

            Assert.That(ring.Revision, Is.EqualTo(1));
        }

        [Test]
        public void Revision_StaysWhenAChangeIsRefused()
        {
            Item ring = NewRing();
            ring.AddMod(Life());

            Assert.Throws<InvalidOperationException>(() => ring.AddMod(Life(12f)));
            Assert.That(ring.Revision, Is.EqualTo(1));
        }

        [Test]
        public void ApplyTo_AddsImplicitsAndRolledMods()
        {
            // life: 5 implicit + 15 rolled = 20; armour 12; fire 2-3.
            Item item = NewRing();
            item.AddMod(Life(15f));
            item.AddMod(Fire());
            item.AddMod(Armour());

            var stats = new StatCollection(_data.Stats);
            item.ApplyTo(stats, Ring1);
            CompiledStats c = new StatCompiler(_data.Stats).Compile(stats);

            Assert.That(c.Get("life"), Is.EqualTo(20f).Within(Tol));
            Assert.That(c.Get("armour"), Is.EqualTo(12f).Within(Tol));
            Assert.That(c.Min(_data.Stats.GetIndex("fire")), Is.EqualTo(2f).Within(Tol));
            Assert.That(c.Max(_data.Stats.GetIndex("fire")), Is.EqualTo(3f).Within(Tol));
        }

        [Test]
        public void ApplyTo_IsRemovableBySource()
        {
            Item item = NewRing();
            item.AddMod(Hybrid());
            var stats = new StatCollection(_data.Stats);
            item.ApplyTo(stats, Ring1);

            Assert.That(stats.RemoveSource(Ring1), Is.EqualTo(3)); // implicit + 2 hybrid grants
            Assert.That(stats.EntryCount, Is.EqualTo(0));
        }

        [Test]
        public void ApplyTo_NullCollection_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => NewRing().ApplyTo(null, Ring1));
        }

        // --- rolled mod ---

        [Test]
        public void RolledMod_CopiesValues()
        {
            var values = new[] { new RolledValue(15f) };
            var mod = new RolledMod(M("flat_life"), 0, values);

            values[0] = new RolledValue(99f);

            Assert.That(mod.Values[0].Low, Is.EqualTo(15f));
        }

        [Test]
        public void RolledMod_NullValues_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new RolledMod(0, 0, (IReadOnlyList<RolledValue>)null));
        }
    }
}