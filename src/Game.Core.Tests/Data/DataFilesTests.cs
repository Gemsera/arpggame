using System;
using System.IO;
using System.Linq;
using Game.Core.Data;
using NUnit.Framework;

namespace Game.Core.Tests.Data
{
    public class DataFilesTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "game-core-tests-" + Guid.NewGuid().ToString("N"));
            Write("stats/b.json", "{\"b\": 1}");
            Write("stats/sub/a.json", "{\"a\": 1}");
            Write("stats/notes.txt", "not data");
            Write("items/x.json", "{}");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        private void Write(string relative, string text)
        {
            string path = Path.Combine(_root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        [Test]
        public void ReadsMatchingFiles_IncludingSubfolders_SortedByPath()
        {
            var files = DataFiles.ReadFolder(_root, "stats");

            Assert.That(files.Select(f => f.Path), Is.EqualTo(new[] { "stats/b.json", "stats/sub/a.json" }));
            Assert.That(files[0].Text, Is.EqualTo("{\"b\": 1}"));
        }

        [Test]
        public void SearchPattern_IsApplied()
        {
            var files = DataFiles.ReadFolder(_root, "stats", "*.txt");

            Assert.That(files.Select(f => f.Path), Is.EqualTo(new[] { "stats/notes.txt" }));
        }

        [Test]
        public void MissingFolder_Throws()
        {
            Assert.Throws<DirectoryNotFoundException>(() => DataFiles.ReadFolder(_root, "monsters"));
        }

        [Test]
        public void DataFile_RejectsNulls()
        {
            Assert.Throws<ArgumentNullException>(() => new DataFile(null, "{}"));
            Assert.Throws<ArgumentNullException>(() => new DataFile("a.json", null));
        }
    }
}