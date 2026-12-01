using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    public class ModCategoryLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static DataFile F(string path, string json) => new DataFile(path, J(json));

        private static ModCategoryRegistry Load(params DataFile[] files) => ModCategoryLoader.Load(files);

        private static DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => ModCategoryLoader.Load(files));

        [Test]
        public void LoadsCaps_InOrdinalIdOrder_AcrossFiles()
        {
            ModCategoryRegistry reg = Load(
                F("mod_categories/b.json", "{'categories': {'speed': 2, 'life': 1}}"),
                F("mod_categories/a.json", "{'categories': {'resistance': 3}}"));

            Assert.That(reg.All, Is.EqualTo(new[] { "life", "resistance", "speed" }));
            Assert.That(reg.Cap(reg.GetIndex("resistance")), Is.EqualTo(3));
            Assert.That(reg.Cap(reg.GetIndex("life")), Is.EqualTo(1));
            Assert.That(reg[2], Is.EqualTo("speed"));
        }

        [Test]
        public void Lookup_UnknownId()
        {
            ModCategoryRegistry reg = Load(F("a.json", "{'categories': {'life': 1}}"));

            Assert.That(reg.TryGetIndex("mana", out _), Is.False);
            var ex = Assert.Throws<KeyNotFoundException>(() => reg.GetIndex("mana"));
            Assert.That(ex.Message, Does.Contain("Unknown mod category 'mana'"));
        }

        [Test]
        public void Duplicate_AcrossFiles_ReportsFirstSource()
        {
            var ex = LoadFails(
                F("mod_categories/b.json", "{'categories': {'life': 2}}"),
                F("mod_categories/a.json", "{'categories': {'life': 1}}"));

            Assert.That(ex.Errors[0], Does.StartWith("mod_categories/b.json").And.Contain("first defined in mod_categories/a.json"));
        }

        [Test]
        public void DuplicateKey_InSameObject_IsInvalidJson()
        {
            // Without this check, the second value would silently replace the first.
            var ex = LoadFails(F("mod_categories/a.json", "{'categories': {'life': 1, 'life': 2}}"));
            Assert.That(ex.Errors[0], Does.Contain("invalid JSON"));
        }

        [TestCase("{'categories': {'Life': 1}}", "invalid mod category id 'Life'")]
        [TestCase("{'categories': {'life': 0}}", "cap must be a whole number, 1 or higher")]
        [TestCase("{'categories': {'life': -1}}", "cap must be a whole number, 1 or higher")]
        [TestCase("{'categories': {'life': 1.5}}", "cap must be a whole number, 1 or higher")]
        [TestCase("{'categories': {'life': '2'}}", "cap must be a whole number, 1 or higher")]
        [TestCase("{'categories': ['life']}", "'categories' must be an object")]
        [TestCase("{}", "'categories' must be an object")]
        [TestCase("{'categories': {}, 'caps': {}}", "unknown property 'caps'")]
        [TestCase("[]", "root must be an object")]
        [TestCase("{'categories': {", "invalid JSON")]
        public void BadData_Fails(string json, string expected)
        {
            var ex = LoadFails(F("mod_categories/a.json", json));
            Assert.That(ex.Errors[0], Does.StartWith("mod_categories/a.json").And.Contain(expected));
        }

        [Test]
        public void CollectsAllErrors()
        {
            var ex = LoadFails(F("a.json", "{'categories': {'Life': 1, 'speed': 0, 'ok': 1}}"), F("b.json", "{'categories': {'ok': 2}}"));

            Assert.That(ex.Message, Does.StartWith("Mod category data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(3));
        }

        [Test]
        public void NoFiles_GivesEmptyRegistry()
        {
            Assert.That(Load().Count, Is.EqualTo(0));
        }

        [Test]
        public void Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ModCategoryLoader.Load(null));
        }

        [Test]
        public void DuplicateKey_IsAnErrorInEveryDataFile()
        {
            // DataJson is shared, so stat files get the same protection.
            var ex = Assert.Throws<DataLoadException>(() => StatDataLoader.Load(new[]
            {
                F("stats/a.json", "{'stats': [{'id': 'life', 'kind': 'flat', 'kind': 'more', 'stage': 'defences'}]}"),
            }));
            Assert.That(ex.Errors[0], Does.Contain("invalid JSON"));
        }
    }
}