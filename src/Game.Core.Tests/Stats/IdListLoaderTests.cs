using System;
using System.Collections.Generic;
using Game.Core.Data;
using NUnit.Framework;

namespace Game.Core.Tests.Data
{
    /// <summary>
    /// The shared id-list loader, exercised with a non-tag list ("classes").
    /// Tag-specific behaviour stays covered by TagDataLoaderTests.
    /// </summary>
    public class IdListLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static DataFile F(string path, string json) => new DataFile(path, J(json));

        private static string[] Load(params DataFile[] files)
            => IdListLoader.Load(files, "classes", "item class", "Item class");

        private static DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => Load(files));

        [Test]
        public void ReturnsIdsSortedOrdinally_AcrossFiles()
        {
            string[] ids = Load(
                F("item_classes/b.json", "{'classes': ['ring', 'belt']}"),
                F("item_classes/a.json", "{'classes': ['amulet']}"));

            Assert.That(ids, Is.EqualTo(new[] { "amulet", "belt", "ring" }));
        }

        [Test]
        public void Messages_UseTheGivenNames()
        {
            var ex = LoadFails(F("item_classes/a.json", "{'classes': ['Ring', 1, 'belt', 'belt']}"));

            Assert.That(ex.Message, Does.StartWith("Item class data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(3));
            Assert.That(ex.Errors[0], Does.Contain("invalid item class id 'Ring'"));
            Assert.That(ex.Errors[1], Does.Contain("each item class must be a string"));
            Assert.That(ex.Errors[2], Does.Contain("duplicate item class 'belt'"));
        }

        [TestCase("[]", "root must be an object with a 'classes' array")]
        [TestCase("{'tags': []}", "unknown property 'tags'")]
        [TestCase("{}", "'classes' must be an array")]
        public void BadShape_UsesListProperty(string json, string expected)
        {
            var ex = LoadFails(F("item_classes/a.json", json));
            Assert.That(ex.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void MaxCount_IsEnforced()
        {
            var ex = Assert.Throws<DataLoadException>(() => IdListLoader.Load(
                new[] { F("x.json", "{'classes': ['a', 'b', 'c']}") }, "classes", "item class", "Item class", 2));

            Assert.That(ex.Errors[0], Does.Contain("3 classes are defined; the limit is 2"));
        }

        [Test]
        public void Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => IdListLoader.Load(null, "classes", "item class", "Item class"));
        }
    }

    public class IdRegistryTests
    {
        [Test]
        public void Lookup()
        {
            var reg = new IdRegistry("item class", new[] { "amulet", "ring" });

            Assert.That(reg.Count, Is.EqualTo(2));
            Assert.That(reg.GetIndex("ring"), Is.EqualTo(1));
            Assert.That(reg[0], Is.EqualTo("amulet"));
            Assert.That(reg.All, Is.EqualTo(new[] { "amulet", "ring" }));
            Assert.That(reg.TryGetIndex("belt", out _), Is.False);
            Assert.That(reg.TryGetIndex(null, out _), Is.False);
        }

        [Test]
        public void UnknownId_MessageUsesNoun()
        {
            var reg = new IdRegistry("item class", new[] { "ring" });

            var ex = Assert.Throws<KeyNotFoundException>(() => reg.GetIndex("belt"));
            Assert.That(ex.Message, Does.Contain("Unknown item class 'belt'"));
        }

        [TestCase("ring", "amulet")]
        [TestCase("ring", "ring")]
        public void UnsortedOrDuplicateIds_Throw(string first, string second)
        {
            Assert.Throws<ArgumentException>(() => new IdRegistry("item class", new[] { first, second }));
        }

        [Test]
        public void Nulls_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new IdRegistry(null, new string[0]));
            Assert.Throws<ArgumentNullException>(() => new IdRegistry("x", null));
        }
    }
}