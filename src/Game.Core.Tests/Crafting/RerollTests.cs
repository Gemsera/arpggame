using System.Collections.Generic;
using Game.Core.Crafting;
using Game.Core.Data;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Crafting
{
    public class RerollTests
    {
        private static string Mod(string id, string sources, string spawnTags, string grant)
        {
            var rules = new List<string>();
            foreach (string tag in spawnTags.Split(' '))
                rules.Add("{'tag': '" + tag + "', 'weight': 1000}");
            return "{'id': '" + id + "', 'sources': [" + sources + "], 'spawn': [" + string.Join(", ", rules) + "]," +
                   " 'tiers': [{'level': 1, 'grants': [" + grant + "]}]}";
        }

        // Bases: "ring" has several forge mods; on "solo" only "life" can be forged;
        // on "fixed" nothing can be forged.
        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
                        " {'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                        " {'id': 'fire', 'kind': 'range', 'stage': 'offence'}]}",
            ["item_tags"] = "{'tags': ['fixed', 'ring', 'solo']}",
            ["item_classes"] = "{'classes': [{'id': 'ring', 'size': [1, 1]}]}",
            ["item_bases"] = "{'bases': [" +
                "{'id': 'ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}," +
                "{'id': 'solo_ring', 'class': 'ring', 'tags': ['solo'], 'drop_level': 1}," +
                "{'id': 'fixed_ring', 'class': 'ring', 'tags': ['fixed'], 'drop_level': 1}]}",
            ["mods"] = "{'mods': [" + string.Join(",",
                Mod("life", "'forge', 'drop'", "ring solo", "{'stat': 'life', 'roll': [10, 19]}"),
                Mod("armour", "'forge'", "ring", "{'stat': 'armour', 'roll': [1, 5]}"),
                Mod("fire", "'forge'", "ring", "{'stat': 'fire', 'min': [1, 2], 'max': [3, 4]}"),
                Mod("drop_only", "'drop'", "ring solo", "{'stat': 'life', 'roll': [1, 9]}"),
                Mod("sear_fixed", "'sear'", "fixed", "{'stat': 'armour', 'value': 3}")) + "]}",
        };

        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders);
        }

        private ModRegistry Mods => _data.Mods;
        private int M(string id) => Mods.GetIndex(id);

        private Item New(string baseId, params string[] modIds)
        {
            var item = new Item(_data.ItemBases[_data.ItemBases.GetIndex(baseId)], 50, 6, Mods, _data.ModCategories);
            var random = new GameRandom(5);
            foreach (string id in modIds)
                item.AddMod(ModRoller.RollValues(Mods, M(id), 0, random));
            return item;
        }

        // --- a different mod when one fits ---

        [Test]
        public void Reroll_LandsOnADifferentMod()
        {
            // Slot 0 holds life, slot 1 armour: the only other forge mod that fits slot 0 is fire.
            for (ulong seed = 0; seed < 50; seed++)
            {
                Item item = New("ring", "life", "armour");
                CraftResult result = OrbCrafting.Apply(item, Orb.Reroll, Mods, new GameRandom(seed), target: 0);

                Assert.That(result.Orb, Is.EqualTo(Orb.Reroll));
                Assert.That(result.Outcome, Is.EqualTo(CraftOutcome.Changed));
                Assert.That(result.ModPosition, Is.EqualTo(0));
                Assert.That(result.NewMod.ModIndex, Is.EqualTo(M("fire")));
                Assert.That(item.Mods[0], Is.SameAs(result.NewMod));
                Assert.That(item.Mods, Has.Count.EqualTo(2));
                Assert.That(result.LostUncraftableMod, Is.False);
            }
        }

        [Test]
        public void Reroll_RandomTarget_NeverKeepsTheSameMod_WhenOthersFit()
        {
            for (ulong seed = 0; seed < 100; seed++)
            {
                Item item = New("ring", "life", "armour");
                CraftResult result = OrbCrafting.Apply(item, Orb.Reroll, Mods, new GameRandom(seed));

                Assert.That(result.NewMod.ModIndex, Is.Not.EqualTo(result.OldMod.ModIndex));
            }
        }

        [Test]
        public void Reroll_RollsOnlyForgeMods()
        {
            // drop_only spawns on ring but has no forge source.
            for (ulong seed = 0; seed < 100; seed++)
            {
                Item item = New("ring", "life");
                CraftResult result = OrbCrafting.Apply(item, Orb.Reroll, Mods, new GameRandom(seed));

                Assert.That(result.NewMod.ModIndex, Is.Not.EqualTo(M("drop_only")));
            }
        }

        [Test]
        public void Reroll_UncraftableMod_IsReplacedAndReportedLost()
        {
            Item item = New("ring", "drop_only");

            Assert.That(OrbCrafting.CouldLoseUncraftableMod(item, Orb.Reroll, Mods, 0), Is.True);

            CraftResult result = OrbCrafting.Apply(item, Orb.Reroll, Mods, new GameRandom(1), target: 0);

            Assert.That(result.NewMod.ModIndex, Is.Not.EqualTo(M("drop_only")));
            Assert.That(result.LostUncraftableMod, Is.True);
        }

        // --- same mod, new values when nothing else fits ---

        [Test]
        public void Reroll_NothingElseFits_KeepsModAndTier_WithNewValues()
        {
            var values = new HashSet<float>();
            for (ulong seed = 0; seed < 100; seed++)
            {
                Item item = New("solo_ring", "life");
                CraftResult result = OrbCrafting.Apply(item, Orb.Reroll, Mods, new GameRandom(seed));

                Assert.That(result.NewMod.ModIndex, Is.EqualTo(M("life")));
                Assert.That(result.NewMod.TierIndex, Is.EqualTo(0));
                Assert.That(result.NewMod.Values[0].Low, Is.InRange(10f, 19f));
                Assert.That(result.LostUncraftableMod, Is.False);
                values.Add(result.NewMod.Values[0].Low);
            }
            Assert.That(values.Count, Is.GreaterThan(5));
        }

        [Test]
        public void Reroll_UncraftableMod_WithNothingElseFitting_IsKept()
        {
            // Slot 1 holds drop_only; the only forge mod for solo_ring (life) is taken by slot 0.
            Item item = New("solo_ring", "life", "drop_only");

            Assert.That(OrbCrafting.CouldLoseUncraftableMod(item, Orb.Reroll, Mods, 1), Is.False);

            CraftResult result = OrbCrafting.Apply(item, Orb.Reroll, Mods, new GameRandom(2), target: 1);

            Assert.That(result.NewMod.ModIndex, Is.EqualTo(M("drop_only")));
            Assert.That(result.LostUncraftableMod, Is.False);
        }

        [Test]
        public void Reroll_NothingToReplaceOrReroll_IsRefused()
        {
            // fixed_ring: no forge mod spawns there, and sear_fixed has a fixed value.
            Item item = New("fixed_ring", "sear_fixed");

            Assert.That(OrbCrafting.CanApply(item, Orb.Reroll, Mods, null, out string random), Is.False);
            Assert.That(random, Does.Contain("No mod on the item can be changed by Reroll"));
            Assert.That(OrbCrafting.CanApply(item, Orb.Reroll, Mods, 0, out string targeted), Is.False);
            Assert.That(targeted, Does.Contain("Reroll can't change 'sear_fixed'"));
        }

        // --- shared rules ---

        [Test]
        public void Reroll_Unidentified_IsRefused()
        {
            Item item = New("ring", "life");
            item.MarkUnidentified();

            Assert.That(OrbCrafting.CanApply(item, Orb.Reroll, Mods, null, out string reason), Is.False);
            Assert.That(reason, Does.Contain("Identify the item first"));
        }

        [Test]
        public void SameSeed_SameResult()
        {
            Item a = New("ring", "life", "armour"), b = New("ring", "life", "armour");
            CraftResult ra = OrbCrafting.Apply(a, Orb.Reroll, Mods, new GameRandom(31));
            CraftResult rb = OrbCrafting.Apply(b, Orb.Reroll, Mods, new GameRandom(31));

            Assert.That(ra.ModPosition, Is.EqualTo(rb.ModPosition));
            Assert.That(ra.NewMod.ModIndex, Is.EqualTo(rb.NewMod.ModIndex));
            Assert.That(ra.NewMod.Values, Is.EqualTo(rb.NewMod.Values));
        }
    }
}