using System;
using System.Collections.Generic;
using Game.Core.Data;

namespace Game.Core.Stats
{
    /// <summary>
    /// Loads the stat registry from any number of stat files. Reports every error
    /// from every file in one <see cref="DataLoadException"/>.
    /// </summary>
    public static class StatDataLoader
    {
        public static StatRegistry Load(IEnumerable<DataFile> files)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var errors = new List<string>();
            var builder = new StatRegistryBuilder();

            foreach (DataFile file in sorted)
            {
                foreach (StatRecord record in StatJsonReader.Read(file.Text, file.Path, errors))
                    builder.Add(record);
            }

            StatRegistry registry = null;
            try
            {
                registry = builder.Build();
            }
            catch (DataLoadException e)
            {
                errors.AddRange(e.Errors);
            }

            if (errors.Count > 0)
                throw new DataLoadException("Stat", errors);
            return registry;
        }
    }
}