using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    public class ItemBaseLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private ItemClassRegistry _classes;
        private TagRegistry _itemTags;
        private StatRegistry _stats;

        [SetUp]
        public void SetUp()
        {
            _classes = ItemClassLoader.Load(
                new[] { new DataFile("item_classes.json", J("{'classes': [{'id': 'belt', 'size': [2, 1]}, {'id': 'ring', 'size': [1, 1]}]}")) },
                InventorySettingsLoader.Load(Array.Empty<DataFile>()));
            _itemTags = TagDataLoader.Load(new[] { new DataFile("item_tags.json", J("{'tags': ['jewellery', 'ring']}")) }, "Item tag");

            var b = new StatRegistryBuilder();
            b.Add(new StatRecord("maximum_life", "flat", "defences", null, "test"));
            b.Add(new StatRecord("physical_damage", "range", "offence", null, "test"));
            _stats = b.Build();
        }

        private static DataFile F(string path, string basesJson) => new DataFile(path, J("{'bases': [" + basesJson + "]}"));

        private ItemBaseRegistry Load(params DataFile[] files) => ItemBaseLoader.Load(files, _classes, _itemTags, _stats);

        private DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => Load(files));

        private string FailsWith(string baseJson) => LoadFails(F("item_bases/a.json", baseJson)).Errors[0];

        private const string Ring = "{'id': 'iron_ring', 'class': 'ring', 'tags': ['ring', 'jewellery'], 'drop_level': 3, " +
                                    "'implicits': [{'stat': 'physical_damage', 'min': 1, 'max': 4}, {'stat': 'maximum_life', 'value': 5}]}";

        [Test]
        public void LoadsAllFields()
        {
            ItemBaseRegistry reg = Load(F("item_bases/a.json", Ring));

            ItemBaseDefinition ring = reg[reg.GetIndex("iron_ring")];
            Assert.That(ring.Id, Is.EqualTo("iron_ring"));
            Assert.That(ring.ClassIndex, Is.EqualTo(_classes.GetIndex("ring")));
            Assert.That(ring.Tags, Is.EqualTo(_itemTags.ToSet("ring", "jewellery")));
            Assert.That(ring.DropLevel, Is.EqualTo(3));
            Assert.That(ring.DropWeight, Is.EqualTo(ItemBaseLoader.DefaultDropWeight));
            Assert.That(ring.Implicits, Has.Count.EqualTo(2));
            Assert.That(ring.Implicits[0].Kind, Is.EqualTo(StatGrantKind.Range));
            Assert.That(ring.Implicits[1].Value, Is.EqualTo(5f));
        }

        [Test]
        public void TagsAndImplicits_AreOptional()
        {
            ItemBaseRegistry reg = Load(F("item_bases/a.json", "{'id': 'plain_belt', 'class': 'belt', 'drop_level': 1}"));

            Assert.That(reg[0].Tags.IsEmpty, Is.True);
            Assert.That(reg[0].Implicits, Is.Empty);
        }

        [TestCase(0)]
        [TestCase(250)]
        public void DropWeight_CanBeSet(int weight)
        {
            ItemBaseRegistry reg = Load(F("item_bases/a.json",
                "{'id': 'r', 'class': 'ring', 'drop_level': 1, 'drop_weight': " + weight + "}"));

            Assert.That(reg[0].DropWeight, Is.EqualTo(weight));
        }

        [Test]
        public void Indices_FollowOrdinalIdOrder_AcrossFiles()
        {
            ItemBaseRegistry reg = Load(
                F("item_bases/b.json", "{'id': 'coral_ring', 'class': 'ring', 'drop_level': 1}"),
                F("item_bases/a.json", "{'id': 'amber_belt', 'class': 'belt', 'drop_level': 1}"));

            Assert.That(reg.Count, Is.EqualTo(2));
            Assert.That(reg.GetIndex("amber_belt"), Is.EqualTo(0));
            Assert.That(reg[1].Id, Is.EqualTo("coral_ring"));
            Assert.That(reg[1].Index, Is.EqualTo(1));
        }

        [Test]
        public void Lookup_UnknownId()
        {
            ItemBaseRegistry reg = Load(F("item_bases/a.json", Ring));

            Assert.That(reg.TryGetIndex("gold_ring", out _), Is.False);
            Assert.That(reg.TryGetIndex(null, out _), Is.False);
            var ex = Assert.Throws<KeyNotFoundException>(() => reg.GetIndex("gold_ring"));
            Assert.That(ex.Message, Does.Contain("Unknown item base 'gold_ring'"));
        }

        [Test]
        public void Duplicate_ReportsFirstSource_RegardlessOfInputOrder()
        {
            DataFile a = F("item_bases/a.json", "{'id': 'iron_ring', 'class': 'ring', 'drop_level': 1}");
            DataFile b = F("item_bases/b.json", "{'id': 'iron_ring', 'class': 'ring', 'drop_level': 1}");

            string forward = LoadFails(a, b).Errors[0];
            string reversed = LoadFails(b, a).Errors[0];

            Assert.That(forward, Is.EqualTo(reversed));
            Assert.That(forward, Does.StartWith("item_bases/b.json").And.Contain("first defined in item_bases/a.json"));
        }

        [TestCase("{'class': 'ring', 'drop_level': 1}", "missing 'id'")]
        [TestCase("{'id': 'Iron Ring', 'class': 'ring', 'drop_level': 1}", "invalid base id")]
        [TestCase("{'id': 'r', 'drop_level': 1}", "missing 'class'")]
        [TestCase("{'id': 'r', 'class': 'amulet', 'drop_level': 1}", "unknown item class 'amulet'")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 1, 'tags': 'ring'}", "'tags' must be an array of strings")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 1, 'tags': [1]}", "'tags' must be an array of strings")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 1, 'tags': ['rings']}", "unknown item tag 'rings'")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 1, 'tags': ['ring', 'ring']}", "listed twice")]
        [TestCase("{'id': 'r', 'class': 'ring'}", "missing 'drop_level'")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 1.5}", "must be a whole number")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': '1'}", "must be a whole number")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 0}", "1 or higher")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 1, 'drop_weight': -1}", "'drop_weight' must be a whole number, 0 or higher")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 1, 'drop_weight': 2.5}", "'drop_weight' must be a whole number, 0 or higher")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 1, 'implicits': {}}", "'implicits' must be an array")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 1, 'implicits': [{'stat': 'mana', 'value': 1}]}", "unknown stat 'mana'")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 1, 'implicits': [{'stat': 'physical_damage', 'value': 1}]}", "is a range")]
        [TestCase("{'id': 'r', 'class': 'ring', 'drop_level': 1, 'mod_cap': 6}", "unknown property 'mod_cap'")]
        [TestCase("'iron_ring'", "each base must be an object")]
        public void BadBase_Fails(string baseJson, string expected)
        {
            Assert.That(FailsWith(baseJson), Does.Contain(expected));
        }

        [Test]
        public void ImplicitError_PointsAtLine()
        {
            var ex = LoadFails(new DataFile("item_bases/a.json", J(
                "{'bases': [\n{'id': 'r', 'class': 'ring', 'drop_level': 1,\n'implicits': [\n{'stat': 'mana', 'value': 1}]}]}")));

            Assert.That(ex.Errors[0], Does.StartWith("item_bases/a.json:4"));
        }

        [TestCase("[]", "root must be an object with a 'bases' array")]
        [TestCase("{}", "'bases' must be an array")]
        [TestCase("{'bases': [], 'base': []}", "unknown property 'base'")]
        [TestCase("{'bases': [", "invalid JSON")]
        public void BadFile_Fails(string json, string expected)
        {
            var ex = LoadFails(new DataFile("item_bases/a.json", J(json)));
            Assert.That(ex.Errors[0], Does.StartWith("item_bases/a.json").And.Contain(expected));
        }

        [Test]
        public void CollectsErrors_AcrossBasesAndFiles()
        {
            var ex = LoadFails(
                F("item_bases/a.json", "{'id': 'r1', 'class': 'nope', 'drop_level': 1}, {'id': 'r2', 'class': 'ring', 'drop_level': 0}"),
                F("item_bases/b.json", "{'id': 'r3', 'class': 'ring', 'drop_level': 1, 'tags': ['x']}"));

            Assert.That(ex.Message, Does.StartWith("Item base data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(3));
        }

        [Test]
        public void NoFiles_GivesEmptyRegistry()
        {
            Assert.That(Load().Count, Is.EqualTo(0));
        }

        [Test]
        public void Nulls_Throw()
        {
            var files = Array.Empty<DataFile>();
            Assert.Throws<ArgumentNullException>(() => ItemBaseLoader.Load(null, _classes, _itemTags, _stats));
            Assert.Throws<ArgumentNullException>(() => ItemBaseLoader.Load(files, null, _itemTags, _stats));
            Assert.Throws<ArgumentNullException>(() => ItemBaseLoader.Load(files, _classes, null, _stats));
            Assert.Throws<ArgumentNullException>(() => ItemBaseLoader.Load(files, _classes, _itemTags, null));
        }
    }
}