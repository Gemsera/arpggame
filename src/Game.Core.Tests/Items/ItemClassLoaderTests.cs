using System;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    public class ItemClassLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static DataFile F(string path, string classesJson) => new DataFile(path, J("{'classes': [" + classesJson + "]}"));

        private static InventorySettings Grid(int width, int height)
            => InventorySettingsLoader.Load(new[] { new DataFile("inventory/core.json", J("{'grid': [" + width + ", " + height + "]}")) });

        private static InventorySettings NoGrid => InventorySettingsLoader.Load(Array.Empty<DataFile>());

        private static readonly StatRegistry Stats = StatDataLoader.Load(new[] { new DataFile("stats.json", J("{'stats': [" +
            "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
            "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}," +
            "{'id': 'local_armour_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'local_armour', 'local': true}," +
            "{'id': 'local_evasion_rating', 'kind': 'flat', 'stage': 'defences', 'local': true}," +
            "{'id': 'local_physical_damage', 'kind': 'range', 'stage': 'offence', 'local': true}" +
            "]}")) });

        private static ItemClassRegistry Load(params DataFile[] files) => ItemClassLoader.Load(files, Grid(12, 5), Stats);

        private static DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => Load(files));

        [Test]
        public void LoadsClasses_InOrdinalIdOrder_AcrossFiles()
        {
            ItemClassRegistry reg = Load(
                F("item_classes/b.json", "{'id': 'ring', 'size': [1, 1]}, {'id': 'body_armour', 'size': [2, 3]}"),
                F("item_classes/a.json", "{'id': 'belt', 'size': [2, 1]}"));

            Assert.That(reg.Count, Is.EqualTo(3));
            Assert.That(reg[0].Id, Is.EqualTo("belt"));
            Assert.That(reg[1].Id, Is.EqualTo("body_armour"));
            Assert.That(reg[2].Id, Is.EqualTo("ring"));
            Assert.That(reg[1].Index, Is.EqualTo(1));
            Assert.That(reg.GetIndex("ring"), Is.EqualTo(2));
            Assert.That(reg.All, Has.Count.EqualTo(3));
        }

        [Test]
        public void Size_IsWidthThenHeight()
        {
            ItemClassRegistry reg = Load(F("item_classes/a.json", "{'id': 'belt', 'size': [2, 1]}"));

            ItemSize size = reg[reg.GetIndex("belt")].DefaultSize;
            Assert.That(size.Width, Is.EqualTo(2));
            Assert.That(size.Height, Is.EqualTo(1));
        }

        [Test]
        public void SizeFillingTheWholeGrid_Fits()
        {
            Assert.DoesNotThrow(() => Load(F("item_classes/a.json", "{'id': 'huge', 'size': [12, 5]}")));
        }

        [TestCase("[13, 1]", "size 13x1 doesn't fit the 12x5 inventory")]
        [TestCase("[2, 6]", "size 2x6 doesn't fit the 12x5 inventory")]
        public void SizeOutsideTheGrid_Fails(string size, string expected)
        {
            var ex = LoadFails(F("item_classes/a.json", "{'id': 'banner', 'size': " + size + "}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("item class 'banner'").And.Contain(expected));
        }

        [Test]
        public void NoInventory_SkipsTheGridCheck()
        {
            ItemClassRegistry reg = ItemClassLoader.Load(new[] { F("item_classes/a.json", "{'id': 'banner', 'size': [2, 6]}") }, NoGrid, Stats);

            Assert.That(reg[0].DefaultSize, Is.EqualTo(new ItemSize(2, 6)));
        }

        [TestCase("{'id': 'ring'}", "'size' must be [width, height]")]
        [TestCase("{'id': 'ring', 'size': [1]}", "'size' must be [width, height]")]
        [TestCase("{'id': 'ring', 'size': [1, 1, 1]}", "'size' must be [width, height]")]
        [TestCase("{'id': 'ring', 'size': [0, 1]}", "'size' must be [width, height]")]
        [TestCase("{'id': 'ring', 'size': [1, 1.5]}", "'size' must be [width, height]")]
        [TestCase("{'id': 'ring', 'size': '1x1'}", "'size' must be [width, height]")]
        [TestCase("{'size': [1, 1]}", "missing 'id'")]
        [TestCase("{'id': 'Ring', 'size': [1, 1]}", "invalid item class id 'Ring'")]
        [TestCase("{'id': 'ring', 'size': [1, 1], 'slot': 'ring'}", "unknown property 'slot'")]
        [TestCase("'ring'", "each item class must be an object")]
        public void BadEntry_Fails(string entry, string expected)
        {
            var ex = LoadFails(F("item_classes/a.json", entry));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("item_classes/a.json").And.Contain(expected));
        }

        [TestCase("[]", "root must be an object with a 'classes' array")]
        [TestCase("{'classes': {}}", "'classes' must be an array")]
        [TestCase("{'classes': [], 'extra': 1}", "unknown property 'extra'")]
        public void BadRoot_Fails(string json, string expected)
        {
            var ex = LoadFails(new DataFile("item_classes/a.json", J(json)));

            Assert.That(ex.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void Duplicate_FirstDefinedIn_DoesNotDependOnInputOrder()
        {
            DataFile a = F("item_classes/a.json", "{'id': 'ring', 'size': [1, 1]}");
            DataFile b = F("item_classes/b.json", "{'id': 'ring', 'size': [1, 1]}");

            string forward = LoadFails(a, b).Errors[0];
            string reversed = LoadFails(b, a).Errors[0];

            Assert.That(forward, Is.EqualTo(reversed));
            Assert.That(forward, Does.StartWith("item_classes/b.json").And.Contain("first defined in item_classes/a.json"));
        }

        [Test]
        public void ReportsErrorsFromEveryFile()
        {
            var ex = LoadFails(
                F("item_classes/a.json", "{'id': 'ring', 'size': [0, 1]}"),
                new DataFile("item_classes/b.json", "{"),
                F("item_classes/c.json", "{'id': 'belt', 'size': [20, 1]}"));

            Assert.That(ex.Message, Does.StartWith("Item class data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(3));
            Assert.That(ex.Errors[0], Does.StartWith("item_classes/a.json"));
            Assert.That(ex.Errors[1], Does.StartWith("item_classes/b.json").And.Contain("invalid JSON"));
            Assert.That(ex.Errors[2], Does.StartWith("item_classes/c.json"));
        }

        [Test]
        public void UnknownId_Throws()
        {
            ItemClassRegistry reg = Load(F("item_classes/a.json", "{'id': 'ring', 'size': [1, 1]}"));

            Assert.That(reg.TryGetIndex("belt", out _), Is.False);
            Assert.That(reg.TryGetIndex(null, out _), Is.False);
            Assert.That(() => reg.GetIndex("belt"), Throws.InstanceOf<System.Collections.Generic.KeyNotFoundException>());
        }

        [Test]
        public void Nulls_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => ItemClassLoader.Load(null, NoGrid, Stats));
            Assert.Throws<ArgumentNullException>(() => ItemClassLoader.Load(Array.Empty<DataFile>(), null, Stats));
            Assert.Throws<ArgumentNullException>(() => ItemClassLoader.Load(Array.Empty<DataFile>(), NoGrid, null));
        }

        // --- property stats (which local stats the class's bases may set) ---

        [Test]
        public void PropertyStats_DefaultToNone()
        {
            ItemClassDefinition ring = Load(F("item_classes/a.json", "{'id': 'ring', 'size': [1, 1]}"))[0];

            Assert.That(ring.PropertyStats, Is.Empty);
            Assert.That(ring.AllowsProperty(Stats.GetIndex("local_armour")), Is.False);
        }

        [Test]
        public void PropertyStats_AreRead_InStatIndexOrder()
        {
            ItemClassDefinition c = Load(F("item_classes/a.json",
                "{'id': 'body_armour', 'size': [2, 3], 'properties': ['local_evasion_rating', 'local_armour']}"))[0];
            int armour = Stats.GetIndex("local_armour");
            int evasion = Stats.GetIndex("local_evasion_rating");

            Assert.That(c.PropertyStats, Is.EqualTo(new[] { Math.Min(armour, evasion), Math.Max(armour, evasion) }));
            Assert.That(c.AllowsProperty(armour), Is.True);
            Assert.That(c.AllowsProperty(evasion), Is.True);
            Assert.That(c.AllowsProperty(Stats.GetIndex("local_physical_damage")), Is.False);
        }

        [Test]
        public void RangeLocalStat_CanBeAProperty()
        {
            ItemClassDefinition c = Load(F("item_classes/a.json",
                "{'id': 'bow', 'size': [2, 4], 'properties': ['local_physical_damage']}"))[0];

            Assert.That(c.AllowsProperty(Stats.GetIndex("local_physical_damage")), Is.True);
        }

        [TestCase("['nope']", "unknown stat 'nope' in properties")]
        [TestCase("['armour']", "'armour' can't be a base property")]
        [TestCase("['local_armour_inc']", "'local_armour_inc' can't be a base property")]
        [TestCase("['local_armour', 'local_armour']", "'local_armour' is listed twice")]
        [TestCase("'local_armour'", "'properties' must be an array of stat ids")]
        [TestCase("[1]", "'properties' must be an array of stat ids")]
        public void BadPropertyStats_Fail(string properties, string expected)
        {
            var ex = LoadFails(F("item_classes/a.json", "{'id': 'body_armour', 'size': [2, 3], 'properties': " + properties + "}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("item class 'body_armour'").And.Contain(expected));
        }
    }

    public class ItemSizeTests
    {
        [Test]
        public void Equality_AndText()
        {
            Assert.That(new ItemSize(2, 3), Is.EqualTo(new ItemSize(2, 3)));
            Assert.That(new ItemSize(2, 3) == new ItemSize(2, 3), Is.True);
            Assert.That(new ItemSize(2, 3) != new ItemSize(3, 2), Is.True);
            Assert.That(new ItemSize(2, 3).ToString(), Is.EqualTo("2x3"));
        }

        [TestCase(0, 1)]
        [TestCase(1, 0)]
        [TestCase(-1, 1)]
        public void NonPositive_Throws(int width, int height)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ItemSize(width, height));
        }
    }
}
