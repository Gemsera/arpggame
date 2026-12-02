using System;
using Game.Core.Data;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    public class InventorySettingsLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static DataFile F(string json) => new DataFile("inventory/core.json", J(json));

        private static InventorySettings Load(params DataFile[] files) => InventorySettingsLoader.Load(files);

        private static DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => Load(files));

        [Test]
        public void ReadsGrid_WidthThenHeight()
        {
            InventorySettings s = Load(F("{'grid': [12, 5]}"));

            Assert.That(s.IsEmpty, Is.False);
            Assert.That(s.GridWidth, Is.EqualTo(12));
            Assert.That(s.GridHeight, Is.EqualTo(5));
        }

        [Test]
        public void NoFile_GivesEmptySettings_ThatFitAnything()
        {
            InventorySettings s = Load();

            Assert.That(s.IsEmpty, Is.True);
            Assert.That(s.Fits(new ItemSize(100, 100)), Is.True);
        }

        [Test]
        public void Fits_ChecksEachSide()
        {
            InventorySettings s = Load(F("{'grid': [12, 5]}"));

            Assert.That(s.Fits(new ItemSize(12, 5)), Is.True);
            Assert.That(s.Fits(new ItemSize(1, 1)), Is.True);
            Assert.That(s.Fits(new ItemSize(13, 1)), Is.False);
            Assert.That(s.Fits(new ItemSize(1, 6)), Is.False);
        }

        [TestCase("{}", "'grid' must be [width, height]")]
        [TestCase("{'grid': [12]}", "'grid' must be [width, height]")]
        [TestCase("{'grid': [12, 0]}", "'grid' must be [width, height]")]
        [TestCase("{'grid': [12, 5.5]}", "'grid' must be [width, height]")]
        [TestCase("{'grid': '12x5'}", "'grid' must be [width, height]")]
        [TestCase("[]", "root must be an object")]
        [TestCase("{", "invalid JSON")]
        public void BadFile_Fails(string json, string expected)
        {
            var ex = LoadFails(F(json));

            Assert.That(ex.Message, Does.StartWith("Inventory data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("inventory/core.json").And.Contain(expected));
        }

        [Test]
        public void UnknownProperty_Fails()
        {
            var ex = LoadFails(F("{'grid': [12, 5], 'stash': [24, 24]}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("unknown property 'stash'"));
        }

        [Test]
        public void MoreThanOneFile_Fails()
        {
            var ex = LoadFails(
                new DataFile("inventory/b.json", J("{'grid': [12, 5]}")),
                new DataFile("inventory/a.json", J("{'grid': [12, 5]}")));

            Assert.That(ex.Errors[0], Does.Contain("Expected one inventory file, found 2: inventory/a.json, inventory/b.json"));
        }

        [Test]
        public void Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => InventorySettingsLoader.Load(null));
        }
    }
}
