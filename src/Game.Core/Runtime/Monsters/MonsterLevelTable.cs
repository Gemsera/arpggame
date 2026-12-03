using System;
using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Core.Monsters
{
    /// <summary>
    /// Monster level scaling: named multiplier columns (life, damage...) with one row per level, 1 to
    /// <see cref="MaxLevel"/>. A monster grant names the column it scales by; attack damage and spell base damage
    /// always scale by <see cref="DamageColumn"/>.
    /// </summary>
    /// <remarks>Immutable. Column indices are runtime-only, like every other index.</remarks>
    public sealed class MonsterLevelTable
    {
        /// <summary>The column monster attack damage and spell base damage scale by. Every table has it.</summary>
        public const string DamageColumn = "damage";

        private readonly string[] _columns;
        private readonly Dictionary<string, int> _columnByName;
        private readonly double[][] _rows; // [level - 1][column]

        /// <summary>No table: no columns and no levels. What no file gives.</summary>
        public static MonsterLevelTable Empty { get; } = new MonsterLevelTable(Array.Empty<string>(), Array.Empty<double[]>());

        internal MonsterLevelTable(string[] columns, double[][] rows)
        {
            _columns = columns;
            _rows = rows;
            _columnByName = new Dictionary<string, int>(columns.Length, StringComparer.Ordinal);
            for (int i = 0; i < columns.Length; i++)
                _columnByName.Add(columns[i], i);
            DamageColumnIndex = _columnByName.TryGetValue(DamageColumn, out int damage) ? damage : -1;
        }

        /// <summary>The column names, in the file's order.</summary>
        public IReadOnlyList<string> Columns => _columns;

        /// <summary>The highest level; 0 for an empty table.</summary>
        public int MaxLevel => _rows.Length;

        public bool IsEmpty => _rows.Length == 0;

        /// <summary>The index of <see cref="DamageColumn"/>; -1 for an empty table.</summary>
        public int DamageColumnIndex { get; }

        /// <summary>True for 1 to <see cref="MaxLevel"/>.</summary>
        public bool HasLevel(int level) => level >= 1 && level <= _rows.Length;

        public bool TryGetColumn(string name, out int index)
        {
            if (name == null)
            {
                index = -1;
                return false;
            }
            return _columnByName.TryGetValue(name, out index);
        }

        public int ColumnIndex(string name)
        {
            if (!TryGetColumn(name, out int index))
                throw new KeyNotFoundException($"Unknown monster level column '{name}'.");
            return index;
        }

        /// <summary>The multiplier in one column at one level. Throws for a level or column the table doesn't have.</summary>
        public double Multiplier(int level, int column)
        {
            if (!HasLevel(level))
                throw new ArgumentOutOfRangeException(nameof(level), level, LevelMessage(level));
            if ((uint)column >= (uint)_columns.Length)
                throw new ArgumentOutOfRangeException(nameof(column), column, "Not a monster level column index.");
            return _rows[level - 1][column];
        }

        public double Multiplier(int level, string column) => Multiplier(level, ColumnIndex(column));

        /// <summary>The <see cref="DamageColumn"/> multiplier at a level.</summary>
        public double DamageMultiplier(int level)
        {
            if (!HasLevel(level))
                throw new ArgumentOutOfRangeException(nameof(level), level, LevelMessage(level));
            return _rows[level - 1][DamageColumnIndex];
        }

        private string LevelMessage(int level)
            => _rows.Length == 0
                ? "There's no monster level table, so no monster level exists."
                : $"Monster levels are 1 to {_rows.Length}; {level} isn't one of them.";
    }

    /// <summary>
    /// Loads the monster level table from one file shaped like
    /// <code>
    /// { "columns": ["life", "damage", "accuracy"],
    ///   "levels": [ { "level": 1, "life": 1.0, "damage": 1.0, "accuracy": 1.0 },
    ///               { "level": 2, "life": 1.12, "damage": 1.08, "accuracy": 1.06 } ] }
    /// </code>
    /// Columns are unique ids and must include "damage". Levels are numbered 1, 2, 3... in order; every row has every
    /// column and nothing else, each a finite number greater than 0. No file gives an empty table; more than one is an
    /// error. Reports every error at once.
    /// </summary>
    public static class MonsterLevelTableLoader
    {
        private const string Domain = "Monster level";
        private static readonly string[] RootProperties = { "columns", "levels" };

        public static MonsterLevelTable Load(IEnumerable<DataFile> files)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));

            var list = new List<DataFile>(files);
            if (list.Count == 0)
                return MonsterLevelTable.Empty;

            var errors = new List<string>();
            if (list.Count > 1)
            {
                list.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
                var paths = new List<string>();
                foreach (DataFile f in list)
                    paths.Add(f.Path);
                errors.Add($"Expected one monster level file, found {list.Count}: {string.Join(", ", paths)}.");
                throw new DataLoadException(Domain, errors);
            }

            MonsterLevelTable table = ReadFile(list[0], errors);
            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);
            return table;
        }

        private static MonsterLevelTable ReadFile(DataFile file, List<string> errors)
        {
            string source = file.Path;
            if (!DataJson.TryParse(file.Text, source, errors, out JToken root))
                return null;
            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(source, root)}: root must be an object with 'columns' and 'levels'.");
                return null;
            }
            string at = DataJson.At(source, obj);
            MonsterData.CheckProperties(obj, RootProperties, source, errors);

            string[] columns = ReadColumns(obj, source, at, errors);
            if (columns == null)
                return null; // rows can't be checked without the columns

            if (!(obj["levels"] is JArray levels) || levels.Count == 0)
            {
                errors.Add($"{at}: 'levels' must be a non-empty array of level rows.");
                return null;
            }

            var rows = new double[levels.Count][];
            for (int i = 0; i < levels.Count; i++)
                rows[i] = ReadRow(levels[i], i + 1, columns, source, errors);

            return errors.Count > 0 ? null : new MonsterLevelTable(columns, rows);
        }

        private static string[] ReadColumns(JObject obj, string source, string at, List<string> errors)
        {
            if (!(obj["columns"] is JArray array) || array.Count == 0)
            {
                errors.Add($"{at}: 'columns' must be a non-empty array of column ids.");
                return null;
            }

            int errorsBefore = errors.Count;
            var columns = new List<string>(array.Count);
            foreach (JToken t in array)
            {
                string tAt = DataJson.At(source, t);
                if (t.Type != JTokenType.String)
                    errors.Add($"{tAt}: each column must be a string id.");
                else if (!DataIds.IsValid((string)t))
                    errors.Add($"{tAt}: invalid column id '{(string)t}' (use lowercase letters, digits and '_').");
                else if ((string)t == "level")
                    errors.Add($"{tAt}: 'level' can't be a column; every row already has it.");
                else if (columns.Contains((string)t))
                    errors.Add($"{tAt}: column '{(string)t}' is listed twice.");
                else
                    columns.Add((string)t);
            }
            if (errors.Count == errorsBefore && !columns.Contains(MonsterLevelTable.DamageColumn))
                errors.Add($"{at}: 'columns' must include '{MonsterLevelTable.DamageColumn}' (monster attack and spell damage scale by it).");
            return errors.Count == errorsBefore ? columns.ToArray() : null;
        }

        private static double[] ReadRow(JToken entry, int expected, string[] columns, string source, List<string> errors)
        {
            var values = new double[columns.Length];
            string at = DataJson.At(source, entry);
            if (!(entry is JObject row))
            {
                errors.Add($"{at}: each level must be an object with 'level' and every column.");
                return values;
            }

            foreach (JProperty p in row.Properties())
            {
                if (p.Name != "level" && Array.IndexOf(columns, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}' (not a column).");
            }

            JToken levelToken = row["level"];
            if (!(levelToken is JValue v && v.Value is long level))
                errors.Add($"{at}: level row {expected} is missing 'level' (a whole number).");
            else if (level != expected)
                errors.Add($"{at}: levels must be numbered 1, 2, 3... in order; expected {expected}, got {level}.");

            for (int c = 0; c < columns.Length; c++)
            {
                JToken t = row[columns[c]];
                if (t == null || t.Type == JTokenType.Null)
                    errors.Add($"{at}: level {expected} is missing '{columns[c]}'.");
                else if (!MonsterData.TryGetNumber(t, out double value) || !(value > 0.0))
                    errors.Add($"{at}: level {expected}: '{columns[c]}' must be a finite number greater than 0.");
                else
                    values[c] = value;
            }
            return values;
        }
    }
}
