using System;
using System.Collections.Generic;
using System.IO;
using Game.Core.Data;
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

        /// <summary>
        /// Loads GameData from in-memory folders: folder name → one JSON file's text, written with
        /// single quotes for readability. Folders not listed are empty, so adding a data domain
        /// doesn't break tests that don't use it; the one exception is the inventory, filled in with
        /// <see cref="DefaultInventory"/> when item bases are listed without it.
        /// </summary>
        /// <summary>The inventory settings fixtures with items get when they list none.</summary>
        public const string DefaultInventory = "{'grid': [12, 5]}";

        public static GameData Load(IReadOnlyDictionary<string, string> folders)
        {
            if (folders == null)
                throw new ArgumentNullException(nameof(folders));

            // A data set with item bases needs inventory settings (GameDataLoader checks it). Fixtures that load items
            // but say nothing about the inventory get the repo's 12 × 5 grid, so they don't each have to list it.
            if (folders.ContainsKey(GameDataLoader.ItemBasesFolder) && !folders.ContainsKey(GameDataLoader.InventoryFolder))
            {
                var withInventory = new Dictionary<string, string>(folders) { [GameDataLoader.InventoryFolder] = DefaultInventory };
                folders = withInventory;
            }

            return GameDataLoader.Load(folder =>
                folders.TryGetValue(folder, out string json)
                    ? new[] { new DataFile(folder + "/core.json", json.Replace('\'', '"')) }
                    : Array.Empty<DataFile>());
        }
    }
}