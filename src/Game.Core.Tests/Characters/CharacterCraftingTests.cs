using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Crafting;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>Crafting an equipped item updates the character on its own, through Item.Revision.</summary>
    public class CharacterCraftingTests
    {
        private static string Mod(string id, string tiers)
            => "{'id': '" + id + "', 'sources': ['forge'], 'spawn': [{'tag': 'ring', 'weight': 1000}], 'tiers': [" + tiers + "]}";

        private static Dictionary<string, string> Folders(string temperOdds) => new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [" +
                "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'dexterity', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'intelligence', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]}",
            ["characters"] = "{'grants': [{'stat': 'strength', 'value': 20}, {'stat': 'life', 'value': 50}," +
                             " {'stat': 'life', 'value': 1, 'per': {'stat': 'strength', 'amount': 2}}]}",
            ["character_classes"] = "{'classes': [{'id': 'witch'}]}",
            ["item_tags"] = "{'tags': ['ring']}",
            ["item_classes"] = "{'classes': [{'id': 'ring', 'size': [1, 1]}]}",
            ["item_bases"] = "{'bases': [{'id': 'ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}]}",
            ["containers"] = "{'containers': [{'id': 'equipment', 'stats': 'character', 'slots': [{'id': 'ring_1', 'accepts': ['ring']}]}]}",
            ["mods"] = "{'mods': [" +
                Mod("life", "{'level': 1, 'grants': [{'stat': 'life', 'roll': [10, 19]}]}, {'level': 2, 'grants': [{'stat': 'life', 'roll': [30, 39]}]}") + "," +
                Mod("strength", "{'level': 1, 'grants': [{'stat': 'strength', 'roll': [10, 19]}]}") + "]}",
            ["crafting"] = "{'temper': " + temperOdds + "}",
        };

        private const string AlwaysSucceeds = "{'success': 1, 'fail': 0, 'drop': 0}";
        private const string AlwaysFails = "{'success': 0, 'fail': 1, 'drop': 0}";

        private GameData _data;
        private SlotRef _ring;

        private void Load(string temperOdds)
        {
            _data = TestData.Load(Folders(temperOdds));
            _ring = _data.Containers.FindSlot("equipment", "ring_1");
        }

        /// <summary>A ring with a tier-1 life mod (10-19), equipped on a witch whose stats were read once.</summary>
        private (Character, Item) WitchWithLifeRing()
        {
            var item = new Item(_data.ItemBases[0], 50, 6, _data.Mods, _data.ModCategories);
            item.AddMod(ModRoller.RollValues(_data.Mods, _data.Mods.GetIndex("life"), 0, new GameRandom(7)));

            var c = new Character(_data, "witch", 1);
            Assert.That(c.Equip(_ring, item).Succeeded, Is.True);
            _ = c.Stats;
            return (c, item);
        }

        /// <summary>What the character's stats should be with this item: compiled from scratch.</summary>
        private CompiledStats Expected(Item item)
        {
            var stats = new StatCollection(_data.Stats);
            _data.ApplyCharacterBase(stats);
            _data.ApplyCharacterClass(stats, 0);
            item.ApplyTo(stats, _ring.ToStatSource());
            return new StatCompiler(_data.Stats).Compile(stats);
        }

        private void AssertStatsMatch(Character c, Item item)
        {
            CompiledStats expected = Expected(item);
            Assert.That(c.Stats.Get("life"), Is.EqualTo(expected.Get("life")), "life");
            Assert.That(c.Stats.Get("strength"), Is.EqualTo(expected.Get("strength")), "strength");
        }

        [TestCase(Orb.Strip)]
        [TestCase(Orb.Polish)]
        [TestCase(Orb.Reroll)]
        [TestCase(Orb.Temper)]
        public void CraftingAnEquippedItem_UpdatesTheCharacter_WithoutInvalidate(Orb orb)
        {
            Load(AlwaysSucceeds);
            (Character c, Item item) = WitchWithLifeRing();
            int version = c.Version;
            int rebuilds = c.RebuildCount;

            CraftResult result = OrbCrafting.Apply(item, orb, _data.Mods, _data.OrbSettings, new GameRandom(11));

            Assert.That(result.Outcome, Is.EqualTo(CraftOutcome.Changed));
            Assert.That(c.Version, Is.EqualTo(version + 1));
            AssertStatsMatch(c, item);
            Assert.That(c.RebuildCount, Is.EqualTo(rebuilds + 1));
        }

        [Test]
        public void Strip_RemovesTheModsLife()
        {
            Load(AlwaysSucceeds);
            (Character c, Item item) = WitchWithLifeRing();
            Assert.That(c.Stats.Get("life"), Is.GreaterThanOrEqualTo(70f)); // 60 + at least 10

            OrbCrafting.Apply(item, Orb.Strip, _data.Mods, new GameRandom(1));

            Assert.That(c.Stats.Get("life"), Is.EqualTo(60f));
        }

        [Test]
        public void Temper_RaisesTheTier_AndTheCharacterSeesIt()
        {
            Load(AlwaysSucceeds);
            (Character c, Item item) = WitchWithLifeRing();

            OrbCrafting.Apply(item, Orb.Temper, _data.Mods, _data.OrbSettings, new GameRandom(3));

            Assert.That(item.Mods[0].TierIndex, Is.EqualTo(1));
            Assert.That(c.Stats.Get("life"), Is.GreaterThanOrEqualTo(90f)); // 60 + at least 30
        }

        [Test]
        public void FailedTemper_ChangesNothing_AndDoesntRebuild()
        {
            Load(AlwaysFails);
            (Character c, Item item) = WitchWithLifeRing();
            int version = c.Version;
            int rebuilds = c.RebuildCount;

            CraftResult result = OrbCrafting.Apply(item, Orb.Temper, _data.Mods, _data.OrbSettings, new GameRandom(3));

            Assert.That(result.Outcome, Is.EqualTo(CraftOutcome.Failed));
            _ = c.Stats;
            Assert.That(c.Version, Is.EqualTo(version));
            Assert.That(c.RebuildCount, Is.EqualTo(rebuilds));
        }

        [Test]
        public void SeveralCrafts_BeforeARead_CostOneRebuild()
        {
            Load(AlwaysSucceeds);
            (Character c, Item item) = WitchWithLifeRing();
            int rebuilds = c.RebuildCount;

            OrbCrafting.Apply(item, Orb.Polish, _data.Mods, new GameRandom(1));
            OrbCrafting.Apply(item, Orb.Polish, _data.Mods, new GameRandom(2));
            OrbCrafting.Apply(item, Orb.Temper, _data.Mods, _data.OrbSettings, new GameRandom(3));

            AssertStatsMatch(c, item);
            Assert.That(c.RebuildCount, Is.EqualTo(rebuilds + 1));
        }

        [Test]
        public void ReadingTwice_WithoutChanges_DoesntRebuildOrBumpVersion()
        {
            Load(AlwaysSucceeds);
            (Character c, _) = WitchWithLifeRing();
            int version = c.Version;
            int rebuilds = c.RebuildCount;

            _ = c.Stats;
            _ = c.Slots;
            _ = c.GetSlot(_ring);
            _ = c.Stats;

            Assert.That(c.Version, Is.EqualTo(version));
            Assert.That(c.Version, Is.EqualTo(version)); // reading Version itself doesn't bump it
            Assert.That(c.RebuildCount, Is.EqualTo(rebuilds));
        }

        [Test]
        public void CraftingAnItemAfterUnequipping_DoesntTouchTheCharacter()
        {
            Load(AlwaysSucceeds);
            (Character c, Item item) = WitchWithLifeRing();
            c.Unequip(_ring);
            _ = c.Stats;
            int version = c.Version;
            int rebuilds = c.RebuildCount;

            OrbCrafting.Apply(item, Orb.Polish, _data.Mods, new GameRandom(1));

            _ = c.Stats;
            Assert.That(c.Version, Is.EqualTo(version));
            Assert.That(c.RebuildCount, Is.EqualTo(rebuilds));
            Assert.That(c.Stats.Get("life"), Is.EqualTo(60f));
        }

        [Test]
        public void ReequippingACraftedItem_UsesItsCurrentMods()
        {
            Load(AlwaysSucceeds);
            (Character c, Item item) = WitchWithLifeRing();
            c.Unequip(_ring);
            OrbCrafting.Apply(item, Orb.Temper, _data.Mods, _data.OrbSettings, new GameRandom(3));

            c.Equip(_ring, item);

            AssertStatsMatch(c, item);
            int version = c.Version;
            _ = c.Stats;
            Assert.That(c.Version, Is.EqualTo(version)); // the revision seen at equip isn't counted again
        }
    }
}
