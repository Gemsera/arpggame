using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    /// <summary>
    /// Local stats on items: implicits accept them, Item.ApplyTo leaves local grants out of the
    /// character's stats and adds only final properties that have a global target.
    /// </summary>
    public class ItemLocalStatTests
    {
        private static readonly StatSource Vest = new StatSource(StatSourceKind.Item, 1);

        private const string Stats =
            "{'stats': [" +
            "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
            "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
            "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
            "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}," +
            "{'id': 'local_armour_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'local_armour', 'local': true}," +
            "{'id': 'local_fire', 'kind': 'range', 'stage': 'offence', 'local': true}]}";

        private const string Bases =
            "{'bases': [{'id': 'plate_vest', 'class': 'body_armour', 'tags': ['body_armour'], 'drop_level': 1, " +
            "'implicits': [{'stat': 'local_armour', 'value': 10}, {'stat': 'life', 'value': 5}]}]}";

        private static Dictionary<string, string> Folders(string bases = Bases, string characters = null)
        {
            var folders = new Dictionary<string, string>
            {
                ["stats"] = Stats,
                ["item_tags"] = "{'tags': ['body_armour']}",
                ["item_classes"] = "{'classes': [{'id': 'body_armour', 'size': [2, 3]}]}",
                ["item_bases"] = bases,
                ["mod_tags"] = "{'tags': ['defence']}",
                ["mod_categories"] = "{'categories': {'life': 1}}",
                ["mods"] = "{'mods': [" +
                    Mod("life_and_armour",
                        "{'level': 1, 'grants': [{'stat': 'life', 'roll': [5, 9]}, {'stat': 'local_armour', 'roll': [10, 20]}]}") + "," +
                    Mod("increased_armour", "{'level': 1, 'grants': [{'stat': 'local_armour_inc', 'roll': [15, 25]}]}") + "," +
                    Mod("added_fire", "{'level': 1, 'grants': [{'stat': 'local_fire', 'min': [1, 2], 'max': [3, 4]}]}") +
                    "]}",
            };
            if (characters != null)
                folders["characters"] = characters;
            return folders;
        }

        private static string Mod(string id, string tiers)
            => "{'id': '" + id + "', 'sources': ['forge', 'drop'], 'spawn': [{'tag': 'body_armour', 'weight': 1000}], " +
               "'tiers': [" + tiers + "]}";

        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders());
        }

        private int S(string id) => _data.Stats.GetIndex(id);

        private Item NewVestWithMods()
        {
            var item = new Item(_data.ItemBases[_data.ItemBases.GetIndex("plate_vest")], 30, 6, _data.Mods, _data.ModCategories);
            item.AddMod(new RolledMod(_data.Mods.GetIndex("life_and_armour"), 0, new RolledValue(6f), new RolledValue(15f)));
            item.AddMod(new RolledMod(_data.Mods.GetIndex("increased_armour"), 0, new RolledValue(20f)));
            item.AddMod(new RolledMod(_data.Mods.GetIndex("added_fire"), 0, new RolledValue(2f, 3f)));
            return item;
        }

        [Test]
        public void Implicit_CanUseLocalStat()
        {
            ItemBaseDefinition vest = _data.ItemBases[_data.ItemBases.GetIndex("plate_vest")];

            Assert.That(vest.Implicits[0].StatIndex, Is.EqualTo(S("local_armour")));
        }

        [Test]
        public void ApplyTo_LeavesLocalGrantsOut_AddsFinalArmourAsGlobal()
        {
            // Life: 5 implicit + 6 rolled. Local armour: (10 implicit + 15 rolled) × 1.2 = 30,
            // added once as flat armour. Local fire has no global target and stays on the item.
            var stats = new StatCollection(_data.Stats);

            NewVestWithMods().ApplyTo(stats, Vest);

            Assert.That(stats.EntryCount, Is.EqualTo(3));
            Assert.That(stats.Sum(S("life")), Is.EqualTo(11f));
            Assert.That(stats.EntriesFor(S("armour")), Has.Count.EqualTo(1));
            Assert.That(stats.Sum(S("armour")), Is.EqualTo(30f));
            Assert.That(stats.EntriesFor(S("local_armour")), Is.Empty);
            Assert.That(stats.EntriesFor(S("local_armour_inc")), Is.Empty);
            Assert.That(stats.EntriesFor(S("local_fire")), Is.Empty);
        }

        [Test]
        public void ApplyTo_RemovesOnlyWhatItAdded()
        {
            var stats = new StatCollection(_data.Stats);
            NewVestWithMods().ApplyTo(stats, Vest);

            Assert.That(stats.RemoveSource(Vest), Is.EqualTo(3));
        }

        [Test]
        public void Implicit_PerWithLocalStat_Fails()
        {
            string bases =
                "{'bases': [{'id': 'plate_vest', 'class': 'body_armour', 'tags': ['body_armour'], 'drop_level': 1, " +
                "'implicits': [{'stat': 'local_armour', 'value': 1, 'per': {'stat': 'strength', 'amount': 10}}]}]}";

            var ex = Assert.Throws<DataLoadException>(() => TestData.Load(Folders(bases: bases)));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("per grants can't use local stats"));
        }

        [Test]
        public void CharacterGrant_LocalStat_Fails()
        {
            var ex = Assert.Throws<DataLoadException>(() =>
                TestData.Load(Folders(characters: "{'grants': [{'stat': 'local_armour', 'value': 5}]}")));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("'local_armour' is a local stat"));
        }
    }
}
