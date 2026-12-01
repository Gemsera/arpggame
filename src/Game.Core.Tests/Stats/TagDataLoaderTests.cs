using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class TagDataLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static DataFile F(string path, string json) => new DataFile(path, J(json));

        private static TagRegistry Load(params DataFile[] files) => TagDataLoader.Load(files);

        private static DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => TagDataLoader.Load(files));

        private static DataFile ManyTags(int count)
        {
            IEnumerable<string> ids = Enumerable.Range(0, count).Select(i => $"'t{i:D3}'");
            return F("tags/many.json", "{'tags': [" + string.Join(", ", ids) + "]}");
        }

        [Test]
        public void Indices_FollowOrdinalIdOrder()
        {
            TagRegistry reg = Load(F("tags/a.json", "{'tags': ['spell', 'attack', 'projectile']}"));

            Assert.That(reg.Count, Is.EqualTo(3));
            Assert.That(reg.GetIndex("attack"), Is.EqualTo(0));
            Assert.That(reg.GetIndex("projectile"), Is.EqualTo(1));
            Assert.That(reg.GetIndex("spell"), Is.EqualTo(2));
            Assert.That(reg[2], Is.EqualTo("spell"));
        }

        [Test]
        public void MergesFiles()
        {
            TagRegistry reg = Load(
                F("tags/skills.json", "{'tags': ['spell']}"),
                F("tags/weapons.json", "{'tags': ['axe']}"));

            Assert.That(reg.All, Is.EqualTo(new[] { "axe", "spell" }));
        }

        [Test]
        public void Lookup_UnknownId()
        {
            TagRegistry reg = Load(F("tags/a.json", "{'tags': ['spell']}"));

            Assert.That(reg.TryGetIndex("attack", out _), Is.False);
            Assert.That(reg.TryGetIndex(null, out _), Is.False);
            Assert.Throws<KeyNotFoundException>(() => reg.GetIndex("attack"));
        }

        [Test]
        public void ToSet_AndDescribe()
        {
            TagRegistry reg = Load(F("tags/a.json", "{'tags': ['spell', 'attack', 'projectile']}"));

            TagSet set = reg.ToSet("spell", "projectile");

            Assert.That(set.Contains(reg.GetIndex("spell")), Is.True);
            Assert.That(set.Contains(reg.GetIndex("attack")), Is.False);
            Assert.That(reg.Describe(set), Is.EqualTo("projectile, spell"));
            Assert.That(reg.ToSet(), Is.EqualTo(TagSet.Empty));
            Assert.Throws<KeyNotFoundException>(() => reg.ToSet("fire"));
        }

        [Test]
        public void Duplicate_ReportsFirstSource_RegardlessOfInputOrder()
        {
            DataFile a = F("tags/a.json", "{'tags': ['spell']}");
            DataFile b = F("tags/b.json", "{'tags': ['spell']}");

            string forward = LoadFails(a, b).Errors[0];
            string reversed = LoadFails(b, a).Errors[0];

            Assert.That(forward, Is.EqualTo(reversed));
            Assert.That(forward, Does.StartWith("tags/b.json").And.Contain("first defined in tags/a.json"));
        }

        [Test]
        public void Duplicate_InSameFile()
        {
            var ex = LoadFails(F("tags/a.json", "{'tags': ['spell', 'spell']}"));
            Assert.That(ex.Errors[0], Does.Contain("duplicate tag 'spell'"));
        }

        [TestCase("Spell")]
        [TestCase("two-hand")]
        [TestCase("")]
        public void InvalidId_Fails(string id)
        {
            var ex = LoadFails(F("tags/a.json", "{'tags': ['" + id + "']}"));
            Assert.That(ex.Errors[0], Does.Contain("invalid tag id"));
        }

        [Test]
        public void NonString_Fails()
        {
            var ex = LoadFails(F("tags/a.json", "{'tags': [1]}"));
            Assert.That(ex.Errors[0], Does.Contain("must be a string"));
        }

        [TestCase("[]", "root must be an object")]
        [TestCase("{}", "'tags' must be an array")]
        [TestCase("{'tags': 'spell'}", "'tags' must be an array")]
        [TestCase("{'tags': [], 'tag': []}", "unknown property 'tag'")]
        [TestCase("{'tags': [", "invalid JSON")]
        public void BadShape_Fails(string json, string expected)
        {
            var ex = LoadFails(F("tags/a.json", json));
            Assert.That(ex.Errors[0], Does.StartWith("tags/a.json").And.Contain(expected));
        }

        [Test]
        public void Comments_AreAllowed()
        {
            TagRegistry reg = Load(F("tags/a.json", "{'tags': [\n// skill types\n'spell']}"));
            Assert.That(reg.Count, Is.EqualTo(1));
        }

        [Test]
        public void ErrorSource_IncludesLine()
        {
            var ex = LoadFails(F("tags/a.json", "{'tags': [\n'spell',\n'Bad']}"));
            Assert.That(ex.Errors[0], Does.StartWith("tags/a.json:3"));
        }

        [Test]
        public void ReportsErrorsFromEveryFile()
        {
            var ex = LoadFails(
                F("tags/a.json", "{'tags': ["),
                F("tags/b.json", "{'tags': ['Bad']}"),
                F("tags/c.json", "{'tags': [2]}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(3));
        }

        [Test]
        public void ExactlyCapacity_Loads()
        {
            Assert.That(Load(ManyTags(TagSet.Capacity)).Count, Is.EqualTo(TagSet.Capacity));
        }

        [Test]
        public void OverCapacity_Fails()
        {
            var ex = LoadFails(ManyTags(TagSet.Capacity + 1));
            Assert.That(ex.Errors[0], Does.Contain("the limit is 128"));
        }

        [Test]
        public void NoFiles_GivesEmptyRegistry()
        {
            Assert.That(TagDataLoader.Load(Array.Empty<DataFile>()).Count, Is.EqualTo(0));
        }

        [Test]
        public void Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => TagDataLoader.Load(null));
        }

        [Test]
        public void RepoTagData_Loads()
        {
            string dataRoot = FindDataRoot();
            TagRegistry reg = TagDataLoader.Load(DataFiles.ReadFolder(dataRoot, "tags"));

            Assert.That(reg.Count, Is.GreaterThan(0));
        }

        private static string FindDataRoot()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "data");
                if (Directory.Exists(Path.Combine(candidate, "tags")))
                    return candidate;
                dir = dir.Parent;
            }
            Assert.Fail("Couldn't find data/tags above " + TestContext.CurrentContext.TestDirectory);
            return null;
        }
    }
}