using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class StatRequiresTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private TagRegistry _tags;

        [SetUp]
        public void SetUp()
        {
            _tags = TagDataLoader.Load(new[]
            {
                new DataFile("tags/core.json", J("{'tags': ['attack', 'projectile', 'spell']}")),
            });
        }

        private static StatRecord R(string id, string kind = "flat", string target = null, params string[] requires)
            => new StatRecord(id, kind, "offence", target, requires, "test.json");

        private StatRegistry Build(params StatRecord[] records)
        {
            var builder = new StatRegistryBuilder(_tags);
            foreach (StatRecord r in records)
                builder.Add(r);
            return builder.Build();
        }

        private DataLoadException BuildFails(params StatRecord[] records)
        {
            return Assert.Throws<DataLoadException>(() => Build(records));
        }

        // --- builder ---

        [Test]
        public void Requires_ResolvesToTagSet()
        {
            StatRegistry reg = Build(
                R("damage"),
                R("projectile_spell_damage_inc", "increased", "damage", "projectile", "spell"));

            StatDefinition def = reg[reg.GetIndex("projectile_spell_damage_inc")];
            Assert.That(def.Requires, Is.EqualTo(_tags.ToSet("projectile", "spell")));
        }

        [Test]
        public void NoRequires_IsEmpty()
        {
            StatRegistry reg = Build(R("damage"));
            Assert.That(reg[0].Requires.IsEmpty, Is.True);
        }

        [Test]
        public void FiveArgumentRecord_HasNoRequires()
        {
            var record = new StatRecord("damage", "flat", "offence", null, "test.json");
            Assert.That(record.Requires, Is.Empty);
        }

        [Test]
        public void Flag_CanRequireTags()
        {
            StatRegistry reg = Build(R("projectiles_fork", "flag", null, "projectile"));
            Assert.That(reg[0].Requires, Is.EqualTo(_tags.ToSet("projectile")));
        }

        [Test]
        public void UnknownTag_Fails()
        {
            var ex = BuildFails(R("damage", "flat", null, "projectil"));
            Assert.That(ex.Errors[0], Does.Contain("unknown tag 'projectil'"));
        }

        [Test]
        public void DuplicateTag_Fails()
        {
            var ex = BuildFails(R("damage", "flat", null, "spell", "spell"));
            Assert.That(ex.Errors[0], Does.Contain("listed twice"));
        }

        [Test]
        public void BuilderWithoutTags_RejectsRequires()
        {
            var builder = new StatRegistryBuilder();
            builder.Add(R("damage", "flat", null, "spell"));

            var ex = Assert.Throws<DataLoadException>(() => builder.Build());
            Assert.That(ex.Errors[0], Does.Contain("unknown tag 'spell'"));
        }

        [Test]
        public void TagErrors_CollectedWithOtherErrors()
        {
            var ex = BuildFails(R("damage", "flatt", null, "nope"), R("BAD"));
            Assert.That(ex.Errors, Has.Count.EqualTo(3));
        }

        [Test]
        public void NullTags_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new StatRegistryBuilder(null));
        }

        // --- reader ---

        private static IReadOnlyList<StatRecord> Read(string json) => StatJsonReader.Read(J(json), "stats.json");

        [Test]
        public void Reader_ReadsRequires()
        {
            var records = Read("{'stats': [{'id': 'd', 'kind': 'flat', 'stage': 'offence', 'requires': ['spell', 'projectile']}]}");
            Assert.That(records[0].Requires, Is.EqualTo(new[] { "spell", "projectile" }));
        }

        [TestCase("")]
        [TestCase(", 'requires': null")]
        [TestCase(", 'requires': []")]
        public void Reader_AbsentNullOrEmptyRequires_IsEmpty(string requires)
        {
            var records = Read("{'stats': [{'id': 'd', 'kind': 'flat', 'stage': 'offence'" + requires + "}]}");
            Assert.That(records[0].Requires, Is.Empty);
        }

        [TestCase("'spell'")]
        [TestCase("['spell', 1]")]
        [TestCase("{}")]
        public void Reader_BadRequires_Fails(string requires)
        {
            var ex = Assert.Throws<DataLoadException>(() =>
                Read("{'stats': [{'id': 'd', 'kind': 'flat', 'stage': 'offence', 'requires': " + requires + "}]}"));
            Assert.That(ex.Errors[0], Does.Contain("'requires' must be an array of strings"));
        }

        // --- loader ---

        [Test]
        public void Loader_ResolvesRequiresAgainstTags()
        {
            StatRegistry reg = StatDataLoader.Load(new[]
            {
                new DataFile("stats/a.json", J("{'stats': [{'id': 'fork', 'kind': 'flag', 'stage': 'offence', 'requires': ['projectile']}]}")),
            }, _tags);

            Assert.That(reg[reg.GetIndex("fork")].Requires, Is.EqualTo(_tags.ToSet("projectile")));
        }

        [Test]
        public void Loader_UnknownTag_PointsAtFileAndLine()
        {
            var ex = Assert.Throws<DataLoadException>(() => StatDataLoader.Load(new[]
            {
                new DataFile("stats/a.json", J("{'stats': [\n{'id': 'fork', 'kind': 'flag', 'stage': 'offence', 'requires': ['proj']}]}")),
            }, _tags));

            Assert.That(ex.Errors[0], Does.StartWith("stats/a.json:2").And.Contain("unknown tag 'proj'"));
        }

        [Test]
        public void Loader_NullTags_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => StatDataLoader.Load(Array.Empty<DataFile>(), null));
        }
    }
}