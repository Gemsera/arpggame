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

        // --- resolving the data folder ---

        [Test]
        public void ResolveRoot_UsesTheDefault_RelativeToTheBase()
        {
            string baseDir = Path.Combine(_root, "src", "Game.Unity");

            string resolved = DataFiles.ResolveRoot(baseDir, Path.Combine("..", "..", "data"));

            Assert.That(resolved, Is.EqualTo(Path.Combine(_root, "data")));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void ResolveRoot_EmptyOverride_UsesTheDefault(string? overridePath)
        {
            Assert.That(DataFiles.ResolveRoot(_root, "data", overridePath), Is.EqualTo(Path.Combine(_root, "data")));
        }

        [Test]
        public void ResolveRoot_RelativeOverride_IsRelativeToTheBase()
        {
            Assert.That(DataFiles.ResolveRoot(_root, "data", " game_data "), Is.EqualTo(Path.Combine(_root, "game_data")));
        }

        [Test]
        public void ResolveRoot_AbsoluteOverride_IsUsedAsIs()
        {
            string elsewhere = Path.Combine(Path.GetTempPath(), "somewhere", "data");

            Assert.That(DataFiles.ResolveRoot(_root, "data", elsewhere), Is.EqualTo(Path.GetFullPath(elsewhere)));
        }

        [Test]
        public void ResolveRoot_DropsATrailingSeparator()
        {
            string withSeparator = Path.Combine(_root, "data") + Path.DirectorySeparatorChar;

            Assert.That(DataFiles.ResolveRoot(_root, "data", withSeparator), Is.EqualTo(Path.Combine(_root, "data")));
        }

        [Test]
        public void ResolveRoot_MissingArguments_Throw()
        {
            Assert.Throws<ArgumentException>(() => DataFiles.ResolveRoot(null!, "data"));
            Assert.Throws<ArgumentException>(() => DataFiles.ResolveRoot("", "data"));
            Assert.Throws<ArgumentException>(() => DataFiles.ResolveRoot(_root, null!));
            Assert.Throws<ArgumentException>(() => DataFiles.ResolveRoot(_root, " "));
        }

        [Test]
        public void LooksLikeDataRoot_NeedsAStatsFolder()
        {
            Assert.That(DataFiles.LooksLikeDataRoot(_root), Is.True); // SetUp writes stats/
            Assert.That(DataFiles.LooksLikeDataRoot(Path.Combine(_root, "items")), Is.False);
            Assert.That(DataFiles.LooksLikeDataRoot(Path.Combine(_root, "missing")), Is.False);
            Assert.That(DataFiles.LooksLikeDataRoot(null!), Is.False);
            Assert.That(DataFiles.LooksLikeDataRoot(""), Is.False);
        }

        [Test]
        public void RepoDataRoot_LooksLikeDataRoot()
        {
            Assert.That(DataFiles.LooksLikeDataRoot(TestData.FindDataRoot()), Is.True);
        }

        [Test]
        public void DataFile_RejectsNulls()
        {
            Assert.Throws<ArgumentNullException>(() => new DataFile(null, "{}"));
            Assert.Throws<ArgumentNullException>(() => new DataFile("a.json", null));
        }
    }
}