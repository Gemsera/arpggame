using System;
using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Core.Items
{
    /// <summary>Character inventory numbers, loaded from data. For now only the grid size.</summary>
    public sealed class InventorySettings
    {
        public int GridWidth { get; }
        public int GridHeight { get; }

        /// <summary>
        /// True when no inventory file was loaded (tests and tools that don't need one).
        /// Item sizes are then not checked against a grid.
        /// </summary>
        public bool IsEmpty { get; }

        internal static readonly InventorySettings Empty = new InventorySettings(0, 0, isEmpty: true);

        internal InventorySettings(int gridWidth, int gridHeight, bool isEmpty = false)
        {
            GridWidth = gridWidth;
            GridHeight = gridHeight;
            IsEmpty = isEmpty;
        }

        /// <summary>Whether an item of this size fits in an empty grid. Always true when <see cref="IsEmpty"/>.</summary>
        public bool Fits(ItemSize size) => IsEmpty || (size.Width <= GridWidth && size.Height <= GridHeight);
    }

    /// <summary>
    /// Loads inventory settings from the one file in the inventory folder:
    /// <code>{ "grid": [12, 5] }</code>
    /// "grid" is [width, height] in cells, each a whole number 1 or higher.
    /// No file gives empty settings; more than one is an error.
    /// </summary>
    public static class InventorySettingsLoader
    {
        private const string Domain = "Inventory";

        private static readonly string[] RootProperties = { "grid" };

        public static InventorySettings Load(IEnumerable<DataFile> files)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));

            var list = new List<DataFile>(files);
            if (list.Count == 0)
                return InventorySettings.Empty;

            var errors = new List<string>();
            if (list.Count > 1)
            {
                list.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
                var paths = new List<string>();
                foreach (DataFile f in list)
                    paths.Add(f.Path);
                errors.Add($"Expected one inventory file, found {list.Count}: {string.Join(", ", paths)}.");
                throw new DataLoadException(Domain, errors);
            }

            InventorySettings settings = ReadFile(list[0], errors);
            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);
            return settings;
        }

        private static InventorySettings ReadFile(DataFile file, List<string> errors)
        {
            string source = file.Path;
            if (!DataJson.TryParse(file.Text, source, errors, out JToken root))
                return null;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(source, root)}: root must be an object.");
                return null;
            }

            foreach (JProperty p in obj.Properties())
            {
                if (Array.IndexOf(RootProperties, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }

            if (!ItemSizeJson.TryRead(obj["grid"], out ItemSize grid))
            {
                errors.Add($"{DataJson.At(source, obj)}: 'grid' must be [width, height], two whole numbers 1 or higher.");
                return null;
            }
            return new InventorySettings(grid.Width, grid.Height);
        }
    }
}
