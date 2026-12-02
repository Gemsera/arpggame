using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>Character classes from data/character_classes: reading, grants, errors, and the shipped data.</summary>
    public class CharacterClassLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static DataFile F(string path, string classesJson) => new DataFile(path, J("{'classes': [" + classesJson + "]}"));

        private static readonly StatRegistry Stats = StatDataLoader.Load(new[] { new DataFile("stats/core.json", J("{'stats': [" +
            "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
            "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
            "{'id': 'damage', 'kind': 'range', 'stage': 'offence'}," +
            "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
            "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}" +
            "]}")) });

        private static CharacterClassRegistry Load(params DataFile[] files) => CharacterClassLoader.Load(files, Stats);

        private static DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => Load(files));

        // --- loading ---

        [Test]
        public void LoadsClasses_InOrdinalIdOrder_AcrossFiles()
        {
            CharacterClassRegistry reg = Load(
                F("character_classes/b.json", "{'id': 'witch'}, {'id': 'ranger'}"),
                F("character_classes/a.json", "{'id': 'warrior'}"));

            Assert.That(reg.Count, Is.EqualTo(3));
            Assert.That(reg[0].Id, Is.EqualTo("ranger"));
            Assert.That(reg[1].Id, Is.EqualTo("warrior"));
            Assert.That(reg[2].Id, Is.EqualTo("witch"));
            Assert.That(reg[1].Index, Is.EqualTo(1));
            Assert.That(reg.GetIndex("witch"), Is.EqualTo(2));
            Assert.That(reg.All, Has.Count.EqualTo(3));
            Assert.That(reg.TryGetIndex("scion", out _), Is.False);
            Assert.That(reg.TryGetIndex(null, out _), Is.False);
            Assert.Throws<KeyNotFoundException>(() => reg.GetIndex("scion"));
        }

        [Test]
        public void Grants_AreRead_InEveryShape()
        {
            CharacterClassRegistry reg = Load(F("character_classes/a.json",
                "{'id': 'warrior', 'grants': [" +
                "{'stat': 'strength', 'value': 12}," +
                "{'stat': 'damage', 'min': 1, 'max': 3}," +
                "{'stat': 'life', 'value': 1, 'per': {'stat': 'strength', 'amount': 5}}]}"));

            IReadOnlyList<StatGrant> grants = reg[0].Grants;
            Assert.That(grants, Has.Count.EqualTo(3));
            Assert.That(grants[0].Kind, Is.EqualTo(StatGrantKind.Value));
            Assert.That(grants[0].StatIndex, Is.EqualTo(Stats.GetIndex("strength")));
            Assert.That(grants[0].Value, Is.EqualTo(12f));
            Assert.That(grants[1].Kind, Is.EqualTo(StatGrantKind.Range));
            Assert.That(grants[2].Kind, Is.EqualTo(StatGrantKind.Per));
            Assert.That(grants[2].PerStatIndex, Is.EqualTo(Stats.GetIndex("strength")));
        }

        [TestCase("{'id': 'witch'}")]
        [TestCase("{'id': 'witch', 'grants': null}")]
        [TestCase("{'id': 'witch', 'grants': []}")]
        public void Grants_AreOptional(string entry)
        {
            Assert.That(Load(F("character_classes/a.json", entry))[0].Grants, Is.Empty);
        }

        [Test]
        public void NoFiles_GiveAnEmptyRegistry()
        {
            Assert.That(Load().Count, Is.EqualTo(0));
        }

        // --- errors ---

        [TestCase("{'id': 'witch', 'start': 'node_1'}", "unknown property 'start'")]
        [TestCase("{'grants': []}", "missing 'id'")]
        [TestCase("{'id': 'Witch'}", "invalid character class id 'Witch'")]
        [TestCase("{'id': 'witch', 'grants': {'stat': 'life', 'value': 1}}", "character class 'witch': 'grants' must be an array of grants")]
        [TestCase("{'id': 'witch', 'grants': [{'stat': 'mana', 'value': 1}]}", "unknown stat 'mana'")]
        [TestCase("{'id': 'witch', 'grants': [{'stat': 'local_armour', 'value': 1}]}", "'local_armour' is a local stat; only items can grant it")]
        [TestCase("'witch'", "each character class must be an object")]
        public void BadClass_Fails(string entry, string expected)
        {
            var ex = LoadFails(F("character_classes/a.json", entry));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("character_classes/a.json").And.Contain(expected));
        }

        [Test]
        public void DuplicateClass_AcrossFiles_NamesTheFirst()
        {
            var ex = LoadFails(F("character_classes/b.json", "{'id': 'witch'}"), F("character_classes/a.json", "{'id': 'witch'}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("character_classes/b.json:")
                .And.Contain("duplicate character class 'witch' (first defined in character_classes/a.json:"));
        }

        [TestCase("[]", "root must be an object with a 'classes' array")]
        [TestCase("{'classes': [], 'extra': 1}", "unknown property 'extra'")]
        [TestCase("{'classes': {}}", "'classes' must be an array")]
        public void BadRoot_Fails(string json, string expected)
        {
            var ex = LoadFails(new DataFile("character_classes/a.json", J(json)));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void ReportsEveryErrorFromEveryFile()
        {
            var ex = LoadFails(
                F("character_classes/a.json", "{'id': 'Ranger', 'grants': [{'stat': 'mana', 'value': 1}]}"),
                F("character_classes/b.json", "{'id': 'witch', 'grants': 'lots'}"));

            Assert.That(ex.Message, Does.StartWith("Character class data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(3));
            Assert.That(ex.Errors[0], Does.StartWith("character_classes/a.json").And.Contain("invalid character class id 'Ranger'"));
            Assert.That(ex.Errors[1], Does.StartWith("character_classes/a.json").And.Contain("unknown stat 'mana'"));
            Assert.That(ex.Errors[2], Does.StartWith("character_classes/b.json").And.Contain("'grants' must be an array"));
        }

        [Test]
        public void NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => CharacterClassLoader.Load(null, Stats));
            Assert.Throws<ArgumentNullException>(() => CharacterClassLoader.Load(Array.Empty<DataFile>(), null));
        }

        // --- shipped data ---

        [Test]
        public void RepoData_EveryClassAppliesAndCompiles()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
            var compiler = new StatCompiler(data.Stats);

            Assert.That(data.CharacterClasses.Count, Is.GreaterThan(0));
            foreach (CharacterClassDefinition c in data.CharacterClasses.All)
            {
                var stats = new StatCollection(data.Stats);
                data.ApplyCharacterBase(stats);
                data.ApplyCharacterClass(stats, c.Index);

                Assert.That(compiler.Compile(stats).Get("maximum_life"), Is.GreaterThan(0f), c.Id);
            }
        }
    }
}
