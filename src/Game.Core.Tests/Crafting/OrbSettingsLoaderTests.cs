using System;
using Game.Core.Crafting;
using Game.Core.Data;
using NUnit.Framework;

namespace Game.Core.Tests.Crafting
{
    public class OrbSettingsLoaderTests
    {
        private static DataFile F(string json, string path = "crafting/orbs.json") => new DataFile(path, json.Replace('\'', '"'));

        private static DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => OrbSettingsLoader.Load(files));

        [Test]
        public void LoadsTemperOdds()
        {
            OrbSettings settings = OrbSettingsLoader.Load(new[] { F("{'temper': {'success': 50, 'fail': 35, 'drop': 15}}") });

            Assert.That(settings.IsEmpty, Is.False);
            Assert.That(settings.Temper.Success, Is.EqualTo(50));
            Assert.That(settings.Temper.Fail, Is.EqualTo(35));
            Assert.That(settings.Temper.Drop, Is.EqualTo(15));
        }

        [Test]
        public void ZeroWeights_AreAllowed_IfOneIsAboveZero()
        {
            OrbSettings settings = OrbSettingsLoader.Load(new[] { F("{'temper': {'success': 1, 'fail': 0, 'drop': 0}}") });
            Assert.That(settings.Temper.Fail, Is.EqualTo(0));
        }

        [Test]
        public void NoFile_GivesEmptySettings()
        {
            Assert.That(OrbSettingsLoader.Load(Array.Empty<DataFile>()).IsEmpty, Is.True);
        }

        [Test]
        public void MoreThanOneFile_Fails()
        {
            const string json = "{'temper': {'success': 1, 'fail': 1, 'drop': 1}}";
            var ex = LoadFails(F(json, "crafting/b.json"), F(json, "crafting/a.json"));

            Assert.That(ex.Message, Does.StartWith("Orb settings data"));
            Assert.That(ex.Errors[0], Does.Contain("found 2: crafting/a.json, crafting/b.json"));
        }

        [TestCase("{'temper': {'success': 0, 'fail': 0, 'drop': 0}}", "at least one weight above 0")]
        [TestCase("{'temper': {'success': 1, 'fail': 1}}", "temper 'drop' must be a whole number")]
        [TestCase("{'temper': {'success': -1, 'fail': 1, 'drop': 1}}", "temper 'success' must be a whole number")]
        [TestCase("{'temper': {'success': 1.5, 'fail': 1, 'drop': 1}}", "temper 'success' must be a whole number")]
        [TestCase("{'temper': {'success': 1, 'fail': 1, 'drop': 1, 'crit': 1}}", "unknown property 'crit'")]
        [TestCase("{'temper': {'success': 1, 'fail': 1, 'drop': 1}, 'reroll': {}}", "unknown property 'reroll'")]
        [TestCase("{}", "'temper' must be an object")]
        [TestCase("{'temper': 5}", "'temper' must be an object")]
        [TestCase("[]", "root must be an object")]
        [TestCase("{", "invalid JSON")]
        public void BadData_Fails(string json, string expected)
        {
            var ex = LoadFails(F(json));
            Assert.That(ex.Errors[0], Does.StartWith("crafting/orbs.json").And.Contain(expected));
        }

        [Test]
        public void Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => OrbSettingsLoader.Load(null));
        }
    }
}