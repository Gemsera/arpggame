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
        private InventorySettings _inventory;

        [SetUp]
        public void SetUp()
        {
            _stats = StatDataLoader.Load(new[] { new DataFile("stats.json", J("{'stats': [" +
                "{'id': 'maximum_life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'physical_damage', 'kind': 'range', 'stage': 'offence'}," +
                "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true}," +
                "{'id': 'local_armour_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'local_armour', 'local': true}," +
                "{'id': 'local_physical_damage', 'kind': 'range', 'stage': 'offence', 'local': true}," +
                "{'id': 'local_attack_speed', 'kind': 'flat', 'stage': 'offence', 'local': true}" +
                "]}")) });
            _inventory = InventorySettingsLoader.Load(new[] { new DataFile("inventory.json", J("{'grid': [12, 5]}")) });
            _classes = ItemClassLoader.Load(new[] { new DataFile("item_classes.json", J("{'classes': [" +
                "{'id': 'belt', 'size': [2, 1]}," +
                "{'id': 'ring', 'size': [1, 1]}," +
                "{'id': 'body_armour', 'size': [2, 3], 'properties': ['local_armour']}," +
                "{'id': 'one_hand_axe', 'size': [2, 3], 'properties': ['local_physical_damage', 'local_attack_speed']}" +
                "]}")) }, _inventory, _stats);
            _itemTags = TagDataLoader.Load(new[] { new DataFile("item_tags.json", J("{'tags': ['jewellery', 'ring']}")) }, "Item tag");
        }

        private static DataFile F(string path, string basesJson) => new DataFile(path, J("{'bases': [" + basesJson + "]}"));

        private ItemBaseRegistry Load(params DataFile[] files) => ItemBaseLoader.Load(files, _classes, _itemTags, _stats, _inventory);

        private ItemBaseDefinition LoadOne(string baseJson)
        {
            ItemBaseRegistry reg = Load(F("item_bases/a.json", baseJson));
            return reg[0];
        }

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
            Assert.Throws<ArgumentNullException>(() => ItemBaseLoader.Load(null, _classes, _itemTags, _stats, _inventory));
            Assert.Throws<ArgumentNullException>(() => ItemBaseLoader.Load(files, null, _itemTags, _stats, _inventory));
            Assert.Throws<ArgumentNullException>(() => ItemBaseLoader.Load(files, _classes, null, _stats, _inventory));
            Assert.Throws<ArgumentNullException>(() => ItemBaseLoader.Load(files, _classes, _itemTags, null, _inventory));
            Assert.Throws<ArgumentNullException>(() => ItemBaseLoader.Load(files, _classes, _itemTags, _stats, null));
        }

        // --- size ---

        private const string Vest = "{'id': 'vest', 'class': 'body_armour', 'drop_level': 1";

        [Test]
        public void Size_DefaultsToClassSize()
        {
            Assert.That(LoadOne(Vest + "}").Size, Is.EqualTo(new ItemSize(2, 3)));
            Assert.That(LoadOne(Ring).Size, Is.EqualTo(new ItemSize(1, 1)));
        }

        [Test]
        public void Size_OverridesClassSize()
        {
            Assert.That(LoadOne(Vest + ", 'size': [2, 2]}").Size, Is.EqualTo(new ItemSize(2, 2)));
        }

        [TestCase("[13, 1]", "size 13x1 doesn't fit the 12x5 inventory")]
        [TestCase("[1, 6]", "size 1x6 doesn't fit the 12x5 inventory")]
        [TestCase("[0, 1]", "'size' must be [width, height]")]
        [TestCase("[2]", "'size' must be [width, height]")]
        [TestCase("'2x3'", "'size' must be [width, height]")]
        public void BadSize_Fails(string size, string expected)
        {
            var ex = LoadFails(F("item_bases/a.json", Vest + ", 'size': " + size + "}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("item_bases/a.json").And.Contain(expected));
        }

        // --- requirements ---

        [Test]
        public void Requirements_DefaultToNone()
        {
            ItemRequirements req = LoadOne(Vest + "}").Requirements;

            Assert.That(req, Is.EqualTo(ItemRequirements.None));
            Assert.That(req.Level, Is.EqualTo(0));
            Assert.That(req.Strength, Is.EqualTo(0));
            Assert.That(req.Dexterity, Is.EqualTo(0));
            Assert.That(req.Intelligence, Is.EqualTo(0));
        }

        [Test]
        public void Requirements_AreRead_MissingOnesAreZero()
        {
            ItemRequirements req = LoadOne(Vest + ", 'requirements': {'level': 12, 'strength': 30, 'intelligence': 5}}").Requirements;

            Assert.That(req.Level, Is.EqualTo(12));
            Assert.That(req.Strength, Is.EqualTo(30));
            Assert.That(req.Dexterity, Is.EqualTo(0));
            Assert.That(req.Intelligence, Is.EqualTo(5));
        }

        [TestCase("{'level': -1}", "requirement 'level' must be a whole number, 0 or higher")]
        [TestCase("{'strength': 1.5}", "requirement 'strength' must be a whole number, 0 or higher")]
        [TestCase("{'dexterity': '10'}", "requirement 'dexterity' must be a whole number, 0 or higher")]
        [TestCase("{'str': 10}", "unknown requirement 'str'")]
        [TestCase("[1, 10]", "'requirements' must be an object")]
        public void BadRequirements_Fail(string requirements, string expected)
        {
            var ex = LoadFails(F("item_bases/a.json", Vest + ", 'requirements': " + requirements + "}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain(expected));
        }

        // --- properties ---

        [Test]
        public void Properties_DefaultToNone()
        {
            Assert.That(LoadOne(Vest + "}").Properties, Is.Empty);
            Assert.That(LoadOne(Ring).Properties, Is.Empty);
        }

        [Test]
        public void FlatProperty_IsAPlainGrantOfItsLocalStat()
        {
            ItemBaseDefinition vest = LoadOne(Vest + ", 'properties': {'local_armour': 200}}");
            int armour = _stats.GetIndex("local_armour");

            Assert.That(vest.Properties, Has.Count.EqualTo(1));
            Assert.That(vest.Properties[0].StatIndex, Is.EqualTo(armour));
            Assert.That(vest.Properties[0].Kind, Is.EqualTo(StatGrantKind.Value));
            Assert.That(vest.Properties[0].Value, Is.EqualTo(200f));
            Assert.That(vest.TryGetProperty(armour, out StatGrant p), Is.True);
            Assert.That(p.Value, Is.EqualTo(200f));
            Assert.That(vest.TryGetProperty(_stats.GetIndex("maximum_life"), out _), Is.False);
        }

        [Test]
        public void WeaponProperties_RangeAndFractions_SortedByStatIndex()
        {
            ItemBaseDefinition axe = LoadOne(
                "{'id': 'axe', 'class': 'one_hand_axe', 'drop_level': 1, " +
                "'properties': {'local_physical_damage': [40, 60], 'local_attack_speed': 1.5}}");
            int damage = _stats.GetIndex("local_physical_damage");
            int speed = _stats.GetIndex("local_attack_speed");

            Assert.That(axe.Properties, Has.Count.EqualTo(2));
            Assert.That(axe.Properties[0].StatIndex, Is.LessThan(axe.Properties[1].StatIndex));
            Assert.That(axe.TryGetProperty(damage, out StatGrant d), Is.True);
            Assert.That(d.Kind, Is.EqualTo(StatGrantKind.Range));
            Assert.That(d.Value, Is.EqualTo(40f));
            Assert.That(d.Max, Is.EqualTo(60f));
            Assert.That(axe.TryGetProperty(speed, out StatGrant s), Is.True);
            Assert.That(s.Value, Is.EqualTo(1.5f));
        }

        [TestCase("body_armour", "{'nope': 1}", "unknown stat 'nope' in properties")]
        [TestCase("body_armour", "{'maximum_life': 1}", "'maximum_life' can't be a base property")]
        [TestCase("body_armour", "{'local_armour_inc': 10}", "'local_armour_inc' can't be a base property")]
        [TestCase("ring", "{'local_armour': 10}", "'ring' bases can't set 'local_armour'")]
        [TestCase("body_armour", "{'local_armour': -1}", "'local_armour' must be a finite number, 0 or higher")]
        [TestCase("body_armour", "{'local_armour': [1, 2]}", "'local_armour' must be a finite number, 0 or higher")]
        [TestCase("one_hand_axe", "{'local_physical_damage': 50}", "'local_physical_damage' is a range; give [min, max]")]
        [TestCase("one_hand_axe", "{'local_physical_damage': [50]}", "'local_physical_damage' is a range; give [min, max]")]
        [TestCase("one_hand_axe", "{'local_physical_damage': [-1, 5]}", "'local_physical_damage' is a range; give [min, max]")]
        [TestCase("one_hand_axe", "{'local_physical_damage': [60, 40]}", "min 60 is greater than max 40")]
        [TestCase("body_armour", "[200]", "'properties' must be an object")]
        public void BadProperties_Fail(string itemClass, string properties, string expected)
        {
            var ex = LoadFails(F("item_bases/a.json",
                "{'id': 'x', 'class': '" + itemClass + "', 'drop_level': 1, 'properties': " + properties + "}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("item_bases/a.json").And.Contain(expected));
        }

        [Test]
        public void UnknownClass_ReportsOnlyTheClass_NotItsProperties()
        {
            var ex = LoadFails(F("item_bases/a.json", "{'id': 'x', 'class': 'amulet', 'drop_level': 1, 'properties': {'local_armour': 1}}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("unknown item class 'amulet'"));
        }
    }
}