using System.IO;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>Helpers for tests that read the repository's real data folder.</summary>
    public static class TestData
    {
        /// <summary>Finds the repo's data/ folder by walking up from the test output folder.</summary>
        public static string FindDataRoot()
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