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
    }
}