using System;
using System.IO;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class StatDataLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static DataFile F(string path, string json) => new DataFile(path, J(json));

        private static DataLoadException LoadFails(params DataFile[] files)
        {
            return Assert.Throws<DataLoadException>(() => StatDataLoader.Load(files));
        }

        [Test]
        public void LinksTargetsAcrossFiles()
        {
            StatRegistry reg = StatDataLoader.Load(new[]
            {
                F("stats/life.json", "{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]}"),
                F("stats/mods.json", "{'stats': [{'id': 'life_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'life'}]}"),
            });

            Assert.That(reg.Count, Is.EqualTo(2));
            Assert.That(reg[reg.GetIndex("life_inc")].TargetIndex, Is.EqualTo(reg.GetIndex("life")));
        }

        [Test]
        public void Duplicate_FirstDefinedIn_DoesNotDependOnInputOrder()
        {
            DataFile a = F("stats/a.json", "{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]}");
            DataFile b = F("stats/b.json", "{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]}");

            string forward = LoadFails(a, b).Errors[0];
            string reversed = LoadFails(b, a).Errors[0];

            Assert.That(forward, Is.EqualTo(reversed));
            Assert.That(forward, Does.StartWith("stats/b.json").And.Contain("first defined in stats/a.json"));
        }

        [Test]
        public void ReportsErrorsFromEveryFile()
        {
            var ex = LoadFails(
                F("stats/a.json", "{'stats': ["),
                F("stats/b.json", "{'stats': [{'id': 'life', 'kind': 'flatt', 'stage': 'defences'}]}"),
                F("stats/c.json", "{'stats': [{'id': 'mana', 'kind': 'flat'}]}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(3));
            Assert.That(ex.Errors[0], Does.StartWith("stats/a.json").And.Contain("invalid JSON"));
            Assert.That(ex.Errors[1], Does.StartWith("stats/c.json").And.Contain("missing 'stage'"));
            Assert.That(ex.Errors[2], Does.StartWith("stats/b.json").And.Contain("unknown kind"));
        }

        [Test]
        public void BadEntry_DoesNotHideGoodEntriesInSameFile()
        {
            // 'life' sits next to a broken entry; the target in b.json must still resolve.
            var ex = LoadFails(
                F("stats/a.json", "{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}, {'id': 'x', 'kind': 1}]}"),
                F("stats/b.json", "{'stats': [{'id': 'life_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'life'}]}"));

            Assert.That(ex.Errors, Has.None.Contains("unknown target"));
            Assert.That(ex.Errors, Has.Some.Contains("'kind' must be a string"));
        }

        [Test]
        public void NoFiles_GivesEmptyRegistry()
        {
            Assert.That(StatDataLoader.Load(Array.Empty<DataFile>()).Count, Is.EqualTo(0));
        }

        [Test]
        public void Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => StatDataLoader.Load(null));
        }

        [Test]
        public void RepoStatData_Loads()
        {
            // Validates the real data/stats files, so broken data fails the test run.
            string dataRoot = FindDataRoot();
            StatRegistry reg = StatDataLoader.Load(DataFiles.ReadFolder(dataRoot, "stats"));

            Assert.That(reg.Count, Is.GreaterThan(0));
        }

        private static string? FindDataRoot()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "data");
                if (Directory.Exists(Path.Combine(candidate, "stats")))
                    return candidate;
                dir = dir.Parent;
            }
            Assert.Fail("Couldn't find data/stats above " + TestContext.CurrentContext.TestDirectory);
            return null;
        }
    }
}