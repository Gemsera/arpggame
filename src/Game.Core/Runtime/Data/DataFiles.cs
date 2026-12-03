using System;
using System.Collections.Generic;
using System.IO;

namespace Game.Core.Data
{
    /// <summary>
    /// Reads data files from disk. For tests, tools, the server and desktop builds;
    /// platforms that can't read the data folder directly supply DataFiles another way.
    /// </summary>
    public static class DataFiles
    {
        /// <summary>
        /// Reads every file matching the pattern under dataRoot/folder, subfolders
        /// included, sorted by path. Paths are relative to dataRoot with '/' separators.
        /// </summary>
        public static IReadOnlyList<DataFile> ReadFolder(string dataRoot, string folder, string searchPattern = "*.json")
        {
            string directory = Path.Combine(dataRoot, folder);
            var files = new List<DataFile>();

            foreach (string fullPath in Directory.GetFiles(directory, searchPattern, SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(dataRoot, fullPath).Replace('\\', '/');
                files.Add(new DataFile(relative, File.ReadAllText(fullPath)));
            }

            files.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
            return files;
        }

        /// <summary>
        /// Works out the data folder: <paramref name="overridePath"/> if it isn't empty, otherwise
        /// <paramref name="defaultPath"/>. Either may be absolute or relative to
        /// <paramref name="baseDirectory"/>. Returns a full path, without a trailing separator.
        /// </summary>
        public static string ResolveRoot(string baseDirectory, string defaultPath, string overridePath = null)
        {
            if (string.IsNullOrWhiteSpace(baseDirectory))
                throw new ArgumentException("A base directory is needed.", nameof(baseDirectory));
            if (string.IsNullOrWhiteSpace(defaultPath))
                throw new ArgumentException("A default data path is needed.", nameof(defaultPath));

            string chosen = string.IsNullOrWhiteSpace(overridePath) ? defaultPath : overridePath.Trim();
            string full = Path.GetFullPath(Path.Combine(baseDirectory, chosen)); // Combine keeps an absolute 'chosen'
            return TrimTrailingSeparators(full);
        }

        /// <summary>
        /// Drops trailing separators but keeps a root ("C:\", "/") intact.
        /// (Path.TrimEndingDirectorySeparator isn't in .NET Standard 2.1.)
        /// </summary>
        private static string TrimTrailingSeparators(string path)
        {
            int rootLength = Path.GetPathRoot(path)?.Length ?? 0;
            int end = path.Length;
            while (end > rootLength &&
                   (path[end - 1] == Path.DirectorySeparatorChar || path[end - 1] == Path.AltDirectorySeparatorChar))
                end--;
            return path.Substring(0, end);
        }

        /// <summary>
        /// True if the folder exists and has a stats folder: a cheap check that a path points at the
        /// data root, so a wrong path gives one clear message instead of a missing-folder error per domain.
        /// </summary>
        public static bool LooksLikeDataRoot(string path)
            => !string.IsNullOrWhiteSpace(path) && Directory.Exists(Path.Combine(path, GameDataLoader.StatsFolder));
    }
}