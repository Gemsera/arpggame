using System;
using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Core.Crafting
{
    /// <summary>Relative weights of a temper's outcomes.</summary>
    public readonly struct TemperOdds
    {
        public int Success { get; }
        public int Fail { get; }
        public int Drop { get; }

        public TemperOdds(int success, int fail, int drop)
        {
            Success = success;
            Fail = fail;
            Drop = drop;
        }
    }

    /// <summary>Tuning numbers for action orbs, loaded from data.</summary>
    public sealed class OrbSettings
    {
        public TemperOdds Temper { get; }

        /// <summary>True when no orb settings file was loaded; temper is then refused.</summary>
        public bool IsEmpty { get; }

        internal static readonly OrbSettings Empty = new OrbSettings(default, isEmpty: true);

        internal OrbSettings(TemperOdds temper, bool isEmpty = false)
        {
            Temper = temper;
            IsEmpty = isEmpty;
        }
    }

    /// <summary>
    /// Loads orb settings from the one file in the crafting folder:
    /// <code>{ "temper": { "success": 50, "fail": 35, "drop": 15 } }</code>
    /// Odds are whole-number weights (0 or higher, at least one above 0).
    /// No file gives empty settings; more than one is an error.
    /// </summary>
    public static class OrbSettingsLoader
    {
        private const string Domain = "Orb settings";

        private static readonly string[] RootProperties = { "temper" };
        private static readonly string[] TemperProperties = { "success", "fail", "drop" };

        public static OrbSettings Load(IEnumerable<DataFile> files)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));

            var list = new List<DataFile>(files);
            if (list.Count == 0)
                return OrbSettings.Empty;

            var errors = new List<string>();
            if (list.Count > 1)
            {
                list.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
                var paths = new List<string>();
                foreach (DataFile f in list)
                    paths.Add(f.Path);
                errors.Add($"Expected one orb settings file, found {list.Count}: {string.Join(", ", paths)}.");
                throw new DataLoadException(Domain, errors);
            }

            OrbSettings settings = ReadFile(list[0], errors);
            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);
            return settings;
        }

        private static OrbSettings ReadFile(DataFile file, List<string> errors)
        {
            string source = file.Path;
            if (!DataJson.TryParse(file.Text, source, errors, out JToken root))
                return null;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(source, root)}: root must be an object.");
                return null;
            }
            CheckProperties(obj, source, RootProperties, errors);

            if (!(obj["temper"] is JObject temper))
            {
                errors.Add($"{DataJson.At(source, obj)}: 'temper' must be an object with 'success', 'fail' and 'drop'.");
                return null;
            }
            CheckProperties(temper, source, TemperProperties, errors);

            string at = DataJson.At(source, temper);
            int success = ReadWeight(temper, "success", at, errors);
            int fail = ReadWeight(temper, "fail", at, errors);
            int drop = ReadWeight(temper, "drop", at, errors);
            if (errors.Count == 0 && success + (long)fail + drop == 0)
                errors.Add($"{at}: 'temper' needs at least one weight above 0.");

            return new OrbSettings(new TemperOdds(success, fail, drop));
        }

        private static int ReadWeight(JObject obj, string name, string at, List<string> errors)
        {
            JToken t = obj[name];
            if (t == null || t.Type != JTokenType.Integer || (long)t < 0 || (long)t > int.MaxValue)
            {
                errors.Add($"{at}: temper '{name}' must be a whole number, 0 or higher.");
                return 0;
            }
            return (int)(long)t;
        }

        private static void CheckProperties(JObject obj, string source, string[] allowed, List<string> errors)
        {
            foreach (JProperty p in obj.Properties())
            {
                if (Array.IndexOf(allowed, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }
        }
    }
}