using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Monsters;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Combat
{
    /// <summary>body_radius in monster data and the character base: optional, a finite number above 0.</summary>
    public class BodyRadiusTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        // --- monsters ---

        private static GameData LoadMonsters(string monsters) => TestData.Load(new Dictionary<string, string>
        {
            ["monster_levels"] = "{'columns': ['life', 'damage'], 'levels': [{'level': 1, 'life': 1, 'damage': 1}]}",
            ["monsters"] = "{'monsters': [" + monsters + "]}",
        });

        [Test]
        public void Monster_BodyRadius_Loads_ZeroWhenAbsent()
        {
            GameData data = LoadMonsters("{'id': 'imp', 'body_radius': 0.7}, {'id': 'rat'}");

            Assert.That(data.Monsters[data.Monsters.GetIndex("imp")].BodyRadius, Is.EqualTo(0.7));
            Assert.That(data.Monsters[data.Monsters.GetIndex("rat")].BodyRadius, Is.EqualTo(0.0));
        }

        [TestCase("0")]
        [TestCase("-1")]
        [TestCase("'0.5'")]
        public void Monster_BadBodyRadius_IsReported(string radius)
        {
            var e = Assert.Throws<DataLoadException>(() => LoadMonsters("{'id': 'imp', 'body_radius': " + radius + "}"));

            Assert.That(e!.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain("monster 'imp': 'body_radius' must be a finite number greater than 0"));
        }

        // --- character base ---

        private static readonly StatRegistry Stats = StatDataLoader.Load(new[]
            { new DataFile("stats/core.json", J("{'stats': [{'id': 'maximum_life', 'kind': 'flat', 'stage': 'defences'}]}")) });

        private static CharacterBaseData LoadBase(params string[] files)
        {
            var dataFiles = new List<DataFile>();
            for (int i = 0; i < files.Length; i++)
                dataFiles.Add(new DataFile($"characters/{(char)('a' + i)}.json", J(files[i])));
            return CharacterBaseLoader.Load(dataFiles, Stats);
        }

        [Test]
        public void CharacterBase_LoadsGrantsAndBodyRadius()
        {
            CharacterBaseData data = LoadBase("{'body_radius': 0.45, 'grants': [{'stat': 'maximum_life', 'value': 50}]}");

            Assert.That(data.BodyRadius, Is.EqualTo(0.45));
            Assert.That(data.Grants, Has.Count.EqualTo(1));
        }

        [Test]
        public void CharacterBase_WithoutBodyRadius_IsZero()
        {
            Assert.That(LoadBase("{'grants': []}").BodyRadius, Is.EqualTo(0.0));
            Assert.That(LoadBase().BodyRadius, Is.EqualTo(0.0));
        }

        [TestCase("0")]
        [TestCase("-0.5")]
        [TestCase("'0.5'")]
        [TestCase("[0.5]")]
        public void CharacterBase_BadBodyRadius_IsReported(string radius)
        {
            var e = Assert.Throws<DataLoadException>(() => LoadBase("{'grants': [], 'body_radius': " + radius + "}"));

            Assert.That(e!.Message, Does.StartWith("Character data"));
            Assert.That(e.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain("'body_radius' must be a finite number greater than 0"));
        }

        [Test]
        public void CharacterBase_BodyRadiusInTwoFiles_IsReported()
        {
            var e = Assert.Throws<DataLoadException>(() => LoadBase("{'grants': [], 'body_radius': 0.5}",
                                                                    "{'grants': [], 'body_radius': 0.6}"));

            Assert.That(e!.Errors, Has.Count.EqualTo(1));
            Assert.That(e.Errors[0], Does.Contain("'body_radius' is already set in characters/a.json"));
        }

        [Test]
        public void CharacterBase_UnknownProperty_AndMissingGrants_AreReportedTogether()
        {
            var e = Assert.Throws<DataLoadException>(() => LoadBase("{'height': 2}"));

            Assert.That(e!.Errors, Has.Count.EqualTo(2));
            Assert.That(e.Errors, Has.Some.Contains("unknown property 'height'"));
            Assert.That(e.Errors, Has.Some.Contains("'grants' must be an array"));
        }

        [Test]
        public void RepoData_HasBodyRadii_ForCharactersAndMonsters()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            Assert.That(data.CharacterBodyRadius, Is.GreaterThan(0.0));
            foreach (MonsterDefinition monster in data.Monsters.All)
                Assert.That(data.CombatRules.Bodies.RadiusOr(monster.BodyRadius), Is.GreaterThan(0.0), monster.Id);
        }
    }
}
